using System.Collections.Concurrent;
using Azure.Storage.Blobs;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Diagnostics;
using MediaPipeline.Core.Domain;
using MediaPipeline.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices((context, services) =>
    {
        var blobConn = context.Configuration["BlobConnectionString"] ?? "UseDevelopmentStorage=true";
        var containerName = context.Configuration["BlobContainerName"] ?? "product-media";

        services.AddSingleton(_ => new BlobServiceClient(blobConn));
        services.AddSingleton<IMediaStorage>(sp =>
            new WorkerBlobMediaStorage(sp.GetRequiredService<BlobServiceClient>(), containerName));
        services.AddSingleton<IMediaRepository, WorkerInMemoryMediaRepository>();
        services.AddSingleton<IMediaQueue, NoOpWorkerMediaQueue>();
        services.AddSingleton<MediaValidationService>();
        services.AddSingleton<IMediaVariantGenerator, SvgAndRasterVariantGenerator>();
        services.AddSingleton<MediaProcessingService>();

        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService($"{MediaPipelineTelemetry.ServiceName}.Functions"))
            .WithTracing(t => t
                .AddSource(MediaPipelineTelemetry.ActivitySourceName)
                .AddConsoleExporter());
    })
    .Build();

await host.RunAsync();

internal sealed class WorkerBlobMediaStorage(BlobServiceClient client, string containerName) : IMediaStorage
{
    private readonly BlobContainerClient _container = client.GetBlobContainerClient(containerName);

    public async Task<string> SaveOriginalAsync(Guid assetId, string fileName, Stream content, CancellationToken ct = default)
    {
        var path = $"originals/{assetId:N}/{Path.GetFileName(fileName)}";
        await _container.CreateIfNotExistsAsync(cancellationToken: ct);
        await _container.GetBlobClient(path).UploadAsync(content, overwrite: true, cancellationToken: ct);
        return path;
    }

    public async Task<string> SaveVariantAsync(Guid assetId, string variantFileName, Stream content, CancellationToken ct = default)
    {
        var path = $"variants/{assetId:N}/{Path.GetFileName(variantFileName)}";
        await _container.CreateIfNotExistsAsync(cancellationToken: ct);
        await _container.GetBlobClient(path).UploadAsync(content, overwrite: true, cancellationToken: ct);
        return path;
    }

    public async Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct = default)
    {
        var blob = _container.GetBlobClient(storagePath);
        if (!await blob.ExistsAsync(ct)) return null;
        var res = await blob.DownloadStreamingAsync(cancellationToken: ct);
        return res.Value.Content;
    }

    public async Task<bool> ExistsAsync(string storagePath, CancellationToken ct = default)
    {
        var res = await _container.GetBlobClient(storagePath).ExistsAsync(ct);
        return res.Value;
    }
}

internal sealed class WorkerInMemoryMediaRepository : IMediaRepository
{
    private readonly ConcurrentDictionary<Guid, MediaAsset> _assets = new();
    private readonly ConcurrentQueue<DeadLetterEntry> _deadLetters = new();

    public Task<MediaAsset?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(_assets.GetValueOrDefault(id));

    public Task<MediaAsset?> GetByHashAsync(string sha256Hash, CancellationToken ct = default)
        => Task.FromResult(_assets.Values.FirstOrDefault(a => a.Sha256Hash.Equals(sha256Hash, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<MediaAsset>> ListAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<MediaAsset>>(_assets.Values.ToList());

    public Task UpsertAsync(MediaAsset asset, CancellationToken ct = default)
    {
        _assets[asset.Id] = asset;
        return Task.CompletedTask;
    }

    public Task AddDeadLetterAsync(DeadLetterEntry entry, CancellationToken ct = default)
    {
        _deadLetters.Enqueue(entry);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DeadLetterEntry>> ListDeadLettersAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<DeadLetterEntry>>(_deadLetters.ToList());
}

internal sealed class NoOpWorkerMediaQueue : IMediaQueue
{
    public Task EnqueueAsync(MediaProcessingMessage message, CancellationToken ct = default) => Task.CompletedTask;
    public Task EnqueueDeadLetterAsync(DeadLetterEntry entry, CancellationToken ct = default) => Task.CompletedTask;
}
