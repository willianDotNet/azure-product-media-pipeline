using System.Text;
using MediaPipeline.Api.Adapters;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Domain;
using MediaPipeline.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaPipeline.Tests;

public sealed class MediaProcessingWorkerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"media-pipeline-test-{Guid.NewGuid():N}");

    [Fact]
    public async Task ProcessMessageAsync_TransitionsToCompleted_AndGeneratesAllThreeVariants()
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
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"400\" viewBox=\"0 0 400 400\"><rect width=\"400\" height=\"400\" fill=\"#2563eb\"/></svg>");
        var assetId = Guid.NewGuid();
        var path = await storage.SaveOriginalAsync(assetId, "sneaker.svg", new MemoryStream(svgBytes));

        var asset = MediaAsset.Create(
            "sneaker.svg",
            "image/svg+xml",
            svgBytes.Length,
            Sha256ContentHasher.ComputeHex(svgBytes),
            path,
            "corr-worker-1",
            id: assetId);

        await repo.UpsertAsync(asset);

        var message = new MediaProcessingMessage(
            asset.Id,
            asset.Sha256Hash,
            asset.ContentType,
            asset.OriginalStoragePath,
            "corr-worker-1",
            Attempt: 1,
            EnqueuedAt: DateTimeOffset.UtcNow);

        await service.ProcessMessageAsync(message);

        var updated = await repo.GetByIdAsync(asset.Id);
        Assert.NotNull(updated);
        Assert.Equal(MediaStatus.Completed, updated.Status);
        Assert.Equal(3, updated.Variants.Count);
        Assert.Contains(updated.Variants, v => v.Type == MediaVariantType.Thumbnail && v.Width == 200 && v.Height == 200);
        Assert.Contains(updated.Variants, v => v.Type == MediaVariantType.Catalog && v.Width == 800 && v.Height == 800);
        Assert.Contains(updated.Variants, v => v.Type == MediaVariantType.Storefront && v.Width == 1600 && v.Height == 1600);

        foreach (var variant in updated.Variants)
        {
            Assert.True(await storage.ExistsAsync(variant.StoragePath));
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
