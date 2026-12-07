using Azure.Storage.Blobs;
using MediaPipeline.Core.Abstractions;

namespace MediaPipeline.Api.Adapters;

/// <summary>
/// Azure Blob Storage (or Azurite) adapter implementing IMediaStorage.
/// </summary>
public sealed class AzureBlobMediaStorage : IMediaStorage
{
    private readonly BlobContainerClient _containerClient;

    public AzureBlobMediaStorage(BlobServiceClient blobServiceClient, string containerName)
    {
        _containerClient = blobServiceClient.GetBlobContainerClient(containerName);
    }

    public async Task<string> SaveOriginalAsync(Guid assetId, string fileName, Stream content, CancellationToken ct = default)
    {
        var safeName = Path.GetFileName(fileName);
        var blobPath = $"originals/{assetId:N}/{safeName}";
        await UploadAsync(blobPath, content, ct);
        return blobPath;
    }

    public async Task<string> SaveVariantAsync(Guid assetId, string variantFileName, Stream content, CancellationToken ct = default)
    {
        var safeName = Path.GetFileName(variantFileName);
        var blobPath = $"variants/{assetId:N}/{safeName}";
        await UploadAsync(blobPath, content, ct);
        return blobPath;
    }

    public async Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct = default)
    {
        var blobClient = _containerClient.GetBlobClient(storagePath);
        if (!await blobClient.ExistsAsync(ct))
        {
            return null;
        }

        var response = await blobClient.DownloadStreamingAsync(cancellationToken: ct);
        return response.Value.Content;
    }

    public async Task<bool> ExistsAsync(string storagePath, CancellationToken ct = default)
    {
        var blobClient = _containerClient.GetBlobClient(storagePath);
        var response = await blobClient.ExistsAsync(ct);
        return response.Value;
    }

    private async Task UploadAsync(string blobPath, Stream content, CancellationToken ct)
    {
        await _containerClient.CreateIfNotExistsAsync(cancellationToken: ct);
        var blobClient = _containerClient.GetBlobClient(blobPath);
        await blobClient.UploadAsync(content, overwrite: true, cancellationToken: ct);
    }
}
