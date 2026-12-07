using System.Diagnostics;
using MediaPipeline.Api.Options;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Diagnostics;
using MediaPipeline.Core.Domain;
using MediaPipeline.Core.Services;
using Microsoft.Extensions.Options;

namespace MediaPipeline.Api.Endpoints;

public static class MediaEndpoints
{
    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api");

        group.MapGet("/system/info", (IOptions<MediaPipelineOptions> options) =>
        {
            var opts = options.Value;
            return Results.Ok(new
            {
                mode = opts.Mode,
                service = MediaPipelineTelemetry.ServiceName,
                queue = opts.Mode.Equals("Azure", StringComparison.OrdinalIgnoreCase)
                    ? opts.ServiceBusQueueName
                    : "in-memory-channel",
                storage = opts.Mode.Equals("Azure", StringComparison.OrdinalIgnoreCase)
                    ? opts.BlobContainerName
                    : opts.LocalStoragePath
            });
        });

        group.MapPost("/media/upload", async (
            HttpRequest request,
            IMediaRepository repository,
            IMediaStorage storage,
            IMediaQueue queue,
            MediaValidationService validator,
            CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
            {
                return Results.BadRequest(new { error = "Expected multipart/form-data request." });
            }

            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null)
            {
                return Results.BadRequest(new { error = "No file provided in form field 'file'." });
            }

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            var bytes = ms.ToArray();

            var contentType = string.IsNullOrWhiteSpace(file.ContentType)
                ? "application/octet-stream"
                : file.ContentType;

            var validation = validator.ValidateUpload(file.FileName, contentType, bytes);
            if (!validation.IsValid)
            {
                return Results.BadRequest(new { error = validation.ErrorMessage });
            }

            var correlationId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
            MediaPipelineTelemetry.UploadsReceived.Add(1);

            var sha256 = Sha256ContentHasher.ComputeHex(bytes);
            var existing = await repository.GetByHashAsync(sha256, ct);
            if (existing is not null)
            {
                MediaPipelineTelemetry.UploadsDeduplicated.Add(1);
                return Results.Ok(new
                {
                    deduplicated = true,
                    asset = MapAssetDto(existing)
                });
            }

            var assetId = Guid.NewGuid();
            await using var uploadStream = new MemoryStream(bytes);
            var storagePath = await storage.SaveOriginalAsync(assetId, file.FileName, uploadStream, ct);

            var asset = MediaAsset.Create(
                file.FileName,
                contentType,
                bytes.LongLength,
                sha256,
                storagePath,
                correlationId,
                id: assetId);

            await repository.UpsertAsync(asset, ct);

            var message = new MediaProcessingMessage(
                asset.Id,
                asset.Sha256Hash,
                asset.ContentType,
                asset.OriginalStoragePath,
                correlationId,
                Attempt: 1,
                EnqueuedAt: DateTimeOffset.UtcNow);

            await queue.EnqueueAsync(message, ct);

            return Results.Accepted($"/api/media/{asset.Id}", new
            {
                deduplicated = false,
                asset = MapAssetDto(asset)
            });
        })
        .DisableAntiforgery();

        group.MapGet("/media", async (IMediaRepository repository, CancellationToken ct) =>
        {
            var assets = await repository.ListAsync(ct);
            return Results.Ok(assets.Select(MapAssetDto));
        });

        group.MapGet("/media/{id:guid}", async (Guid id, IMediaRepository repository, CancellationToken ct) =>
        {
            var asset = await repository.GetByIdAsync(id, ct);
            return asset is null ? Results.NotFound() : Results.Ok(MapAssetDto(asset));
        });

        group.MapGet("/media/{id:guid}/variants/{variantType}", async (
            Guid id,
            string variantType,
            IMediaRepository repository,
            IMediaStorage storage,
            CancellationToken ct) =>
        {
            var asset = await repository.GetByIdAsync(id, ct);
            if (asset is null)
            {
                return Results.NotFound();
            }

            if (variantType.Equals("original", StringComparison.OrdinalIgnoreCase))
            {
                var origStream = await storage.OpenReadAsync(asset.OriginalStoragePath, ct);
                return origStream is null
                    ? Results.NotFound()
                    : Results.File(origStream, asset.ContentType, asset.OriginalFileName);
            }

            if (!Enum.TryParse<MediaVariantType>(variantType, ignoreCase: true, out var parsedType))
            {
                return Results.BadRequest(new { error = $"Unknown variant '{variantType}'." });
            }

            var variant = asset.Variants.FirstOrDefault(v => v.Type == parsedType);
            if (variant is null)
            {
                return Results.NotFound(new { error = $"Variant '{variantType}' not yet generated." });
            }

            var stream = await storage.OpenReadAsync(variant.StoragePath, ct);
            return stream is null
                ? Results.NotFound()
                : Results.File(stream, variant.ContentType);
        });

        group.MapPost("/media/{id:guid}/reprocess", async (
            Guid id,
            IMediaRepository repository,
            IMediaQueue queue,
            CancellationToken ct) =>
        {
            var asset = await repository.GetByIdAsync(id, ct);
            if (asset is null)
            {
                return Results.NotFound();
            }

            if (asset.Status == MediaStatus.Processing)
            {
                return Results.Conflict(new { error = "Asset is currently processing." });
            }

            var correlationId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
            asset.RequestReprocess(correlationId);
            await repository.UpsertAsync(asset, ct);

            await queue.EnqueueAsync(new MediaProcessingMessage(
                asset.Id,
                asset.Sha256Hash,
                asset.ContentType,
                asset.OriginalStoragePath,
                correlationId,
                Attempt: asset.RetryCount + 1,
                EnqueuedAt: DateTimeOffset.UtcNow), ct);

            return Results.Accepted($"/api/media/{asset.Id}", MapAssetDto(asset));
        });

        group.MapPost("/media/simulate-invalid", async (
            IMediaQueue queue,
            CancellationToken ct) =>
        {
            var correlationId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
            var corruptMessage = new MediaProcessingMessage(
                Guid.NewGuid(),
                "0000000000000000000000000000000000000000000000000000000000000000",
                "image/png",
                "originals/missing/corrupt.png",
                correlationId,
                Attempt: 1,
                EnqueuedAt: DateTimeOffset.UtcNow,
                SimulateCorruptPayload: true);

            await queue.EnqueueAsync(corruptMessage, ct);

            return Results.Accepted("/api/dead-letters", new
            {
                correlationId,
                message = "Simulated corrupt message enqueued for dead-letter demonstration."
            });
        });

        group.MapGet("/dead-letters", async (IMediaRepository repository, CancellationToken ct) =>
        {
            var entries = await repository.ListDeadLettersAsync(ct);
            return Results.Ok(entries);
        });

        return app;
    }

    private static object MapAssetDto(MediaAsset asset) => new
    {
        id = asset.Id,
        originalFileName = asset.OriginalFileName,
        contentType = asset.ContentType,
        sizeBytes = asset.SizeBytes,
        sha256Hash = asset.Sha256Hash,
        correlationId = asset.CorrelationId,
        status = asset.Status.ToString(),
        errorMessage = asset.ErrorMessage,
        retryCount = asset.RetryCount,
        createdAt = asset.CreatedAt,
        updatedAt = asset.UpdatedAt,
        processingLogs = asset.ProcessingLogs,
        variants = asset.Variants.Select(v => new
        {
            type = v.Type.ToString(),
            width = v.Width,
            height = v.Height,
            contentType = v.ContentType,
            sizeBytes = v.SizeBytes,
            generatedAt = v.GeneratedAt,
            url = $"/api/media/{asset.Id}/variants/{v.Type.ToString().ToLowerInvariant()}"
        })
    };
}
