namespace MediaPipeline.Core.Abstractions;

public interface IMediaStorage
{
    Task<string> SaveOriginalAsync(Guid assetId, string fileName, Stream content, CancellationToken ct = default);
    Task<string> SaveVariantAsync(Guid assetId, string variantFileName, Stream content, CancellationToken ct = default);
    Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct = default);
    Task<bool> ExistsAsync(string storagePath, CancellationToken ct = default);
}
