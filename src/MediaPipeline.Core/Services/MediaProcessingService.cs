using System.Diagnostics;
using System.Text.Json;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Diagnostics;
using MediaPipeline.Core.Domain;
using Microsoft.Extensions.Logging;

namespace MediaPipeline.Core.Services;

/// <summary>
/// Core async processing orchestrator shared by the local BackgroundService worker
/// and the Azure Functions Service Bus trigger.
/// </summary>
public sealed class MediaProcessingService
{
    private readonly IMediaRepository _repository;
    private readonly IMediaStorage _storage;
    private readonly IMediaQueue _queue;
    private readonly IMediaVariantGenerator _variantGenerator;
    private readonly MediaValidationService _validator;
    private readonly ILogger<MediaProcessingService> _logger;

    public MediaProcessingService(
        IMediaRepository repository,
        IMediaStorage storage,
        IMediaQueue queue,
        IMediaVariantGenerator variantGenerator,
        MediaValidationService validator,
        ILogger<MediaProcessingService> logger)
    {
        _repository = repository;
        _storage = storage;
        _queue = queue;
        _variantGenerator = variantGenerator;
        _validator = validator;
        _logger = logger;
    }

    public async Task ProcessMessageAsync(MediaProcessingMessage message, CancellationToken ct = default)
    {
        using var activity = MediaPipelineTelemetry.ActivitySource.StartActivity(
            "ProcessMediaAsset",
            ActivityKind.Consumer);

        activity?.SetTag("media.asset_id", message.AssetId);
        activity?.SetTag("media.correlation_id", message.CorrelationId);
        activity?.SetTag("media.attempt", message.Attempt);

        var sw = Stopwatch.StartNew();

        if (message.AssetId == Guid.Empty || message.SimulateCorruptPayload)
        {
            var reason = message.SimulateCorruptPayload
                ? "Simulated corrupt/malformed message payload."
                : "Invalid message: AssetId cannot be empty.";
            await RouteToDeadLetterAsync(message, reason, ct);
            return;
        }

        var asset = await _repository.GetByIdAsync(message.AssetId, ct);
        if (asset is null)
        {
            await RouteToDeadLetterAsync(message, $"MediaAsset '{message.AssetId}' not found in repository.", ct);
            return;
        }

        try
        {
            if (asset.Status == MediaStatus.Pending)
            {
                asset.MarkProcessing();
                await _repository.UpsertAsync(asset, ct);
            }
            else if (asset.Status != MediaStatus.Processing)
            {
                _logger.LogInformation(
                    "Skipping MediaAsset {AssetId} because status is {Status} (CorrelationId: {CorrelationId}).",
                    asset.Id, asset.Status, message.CorrelationId);
                return;
            }

            await using var originalStream = await _storage.OpenReadAsync(asset.OriginalStoragePath, ct);
            if (originalStream is null)
            {
                await RouteToDeadLetterAsync(
                    message,
                    $"Original blob '{asset.OriginalStoragePath}' not found in storage.",
                    ct,
                    asset);
                return;
            }

            using var ms = new MemoryStream();
            await originalStream.CopyToAsync(ms, ct);
            var originalBytes = ms.ToArray();

            var validation = _validator.ValidateUpload(asset.OriginalFileName, asset.ContentType, originalBytes);
            if (!validation.IsValid)
            {
                await RouteToDeadLetterAsync(
                    message,
                    validation.ErrorMessage ?? "Payload failed validation during async processing.",
                    ct,
                    asset);
                return;
            }

            var generated = await _variantGenerator.GenerateVariantsAsync(
                originalBytes,
                asset.ContentType,
                asset.OriginalFileName,
                ct);

            var variants = new List<MediaVariant>(generated.Count);
            foreach (var item in generated)
            {
                var variantFileName = $"{item.VariantType.ToString().ToLowerInvariant()}.{item.FileExtension}";
                await using var variantStream = new MemoryStream(item.Bytes);
                var storagePath = await _storage.SaveVariantAsync(asset.Id, variantFileName, variantStream, ct);

                variants.Add(new MediaVariant(
                    item.VariantType,
                    item.Width,
                    item.Height,
                    item.ContentType,
                    item.Bytes.LongLength,
                    storagePath,
                    DateTimeOffset.UtcNow));

                MediaPipelineTelemetry.VariantsGenerated.Add(1,
                    new KeyValuePair<string, object?>("variant", item.VariantType.ToString()));
            }

            asset.MarkCompleted(variants);
            await _repository.UpsertAsync(asset, ct);

            sw.Stop();
            MediaPipelineTelemetry.ProcessingDurationMs.Record(sw.Elapsed.TotalMilliseconds);

            _logger.LogInformation(
                "Processed MediaAsset {AssetId} into {VariantCount} variants in {ElapsedMs:F1}ms (CorrelationId: {CorrelationId}).",
                asset.Id, variants.Count, sw.Elapsed.TotalMilliseconds, message.CorrelationId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unhandled error processing MediaAsset {AssetId}.", asset.Id);
            await RouteToDeadLetterAsync(message, $"Unhandled processing error: {ex.Message}", ct, asset);
        }
    }

    public async Task RouteToDeadLetterAsync(
        MediaProcessingMessage message,
        string reason,
        CancellationToken ct = default,
        MediaAsset? asset = null)
    {
        asset ??= message.AssetId != Guid.Empty
            ? await _repository.GetByIdAsync(message.AssetId, ct)
            : null;

        if (asset is not null && asset.Status is MediaStatus.Pending or MediaStatus.Processing)
        {
            asset.MarkDeadLettered(reason);
            await _repository.UpsertAsync(asset, ct);
        }

        var entry = new DeadLetterEntry(
            Guid.NewGuid(),
            message.AssetId == Guid.Empty ? null : message.AssetId,
            message.CorrelationId,
            reason,
            JsonSerializer.Serialize(message),
            message.Attempt,
            DateTimeOffset.UtcNow);

        await _repository.AddDeadLetterAsync(entry, ct);
        await _queue.EnqueueDeadLetterAsync(entry, ct);

        MediaPipelineTelemetry.DeadLetteredMessages.Add(1);

        _logger.LogWarning(
            "Dead-lettered message for AssetId {AssetId} (CorrelationId: {CorrelationId}): {Reason}",
            message.AssetId, message.CorrelationId, reason);
    }
}
