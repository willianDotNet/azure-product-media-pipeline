using System.Text;
using MediaPipeline.Api.Adapters;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Domain;
using MediaPipeline.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaPipeline.Tests;

public sealed class DeadLetterAndReprocessTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"media-pipeline-dlq-{Guid.NewGuid():N}");

    [Fact]
    public async Task ProcessMessageAsync_RoutesCorruptMessageToDeadLetter()
    {
        var repo = new InMemoryMediaRepository();
        var storage = new LocalFileMediaStorage(_tempDir);
        var queue = new InMemoryMediaQueue();
        var service = new MediaProcessingService(
            repo,
            storage,
            queue,
            new SvgAndRasterVariantGenerator(),
            new MediaValidationService(),
            NullLogger<MediaProcessingService>.Instance);

        var corruptMessage = new MediaProcessingMessage(
            Guid.NewGuid(),
            "abc",
            "image/png",
            "originals/missing/corrupt.png",
            "corr-dlq-1",
            Attempt: 1,
            EnqueuedAt: DateTimeOffset.UtcNow,
            SimulateCorruptPayload: true);

        await service.ProcessMessageAsync(corruptMessage);

        var deadLetters = await repo.ListDeadLettersAsync();
        Assert.Single(deadLetters);
        Assert.Equal("corr-dlq-1", deadLetters[0].CorrelationId);
        Assert.Contains("corrupt", deadLetters[0].Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Reprocess_ResetsCompletedOrDeadLetteredAssetToPending_AndRebuildsVariants()
    {
        var repo = new InMemoryMediaRepository();
        var storage = new LocalFileMediaStorage(_tempDir);
        var queue = new InMemoryMediaQueue();
        var service = new MediaProcessingService(
            repo,
            storage,
            queue,
            new SvgAndRasterVariantGenerator(),
            new MediaValidationService(),
            NullLogger<MediaProcessingService>.Instance);

        var svgBytes = Encoding.UTF8.GetBytes(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"200\"><circle cx=\"100\" cy=\"100\" r=\"80\"/></svg>");
        var assetId = Guid.NewGuid();
        var path = await storage.SaveOriginalAsync(assetId, "headset.svg", new MemoryStream(svgBytes));

        var asset = MediaAsset.Create(
            "headset.svg",
            "image/svg+xml",
            svgBytes.Length,
            Sha256ContentHasher.ComputeHex(svgBytes),
            path,
            "corr-init",
            id: assetId);

        // Simulate an initial failure that dead-lettered the asset
        asset.MarkDeadLettered("Transient storage timeout");
        await repo.UpsertAsync(asset);
        Assert.Equal(MediaStatus.DeadLettered, asset.Status);

        // Request reprocess
        asset.RequestReprocess("corr-retry-1");
        await repo.UpsertAsync(asset);
        Assert.Equal(MediaStatus.Pending, asset.Status);
        Assert.Equal(1, asset.RetryCount);

        await service.ProcessMessageAsync(new MediaProcessingMessage(
            asset.Id,
            asset.Sha256Hash,
            asset.ContentType,
            asset.OriginalStoragePath,
            "corr-retry-1",
            Attempt: 2,
            EnqueuedAt: DateTimeOffset.UtcNow));

        var reprocessed = await repo.GetByIdAsync(asset.Id);
        Assert.NotNull(reprocessed);
        Assert.Equal(MediaStatus.Completed, reprocessed.Status);
        Assert.Equal(1, reprocessed.RetryCount);
        Assert.Equal(3, reprocessed.Variants.Count);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
