using MediaPipeline.Core.Abstractions;

namespace MediaPipeline.Api.Adapters;

/// <summary>
/// Local filesystem adapter implementing IMediaStorage for zero-Azure local development.
/// </summary>
public sealed class LocalFileMediaStorage : IMediaStorage
{
    private readonly string _rootPath;

    public LocalFileMediaStorage(string rootPath)
    {
        _rootPath = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveOriginalAsync(Guid assetId, string fileName, Stream content, CancellationToken ct = default)
    {
        var safeName = Path.GetFileName(fileName);
        var relativePath = Path.Combine("originals", assetId.ToString("N"), safeName);
        return await WriteFileAsync(relativePath, content, ct);
    }

    public async Task<string> SaveVariantAsync(Guid assetId, string variantFileName, Stream content, CancellationToken ct = default)
    {
        var safeName = Path.GetFileName(variantFileName);
        var relativePath = Path.Combine("variants", assetId.ToString("N"), safeName);
        return await WriteFileAsync(relativePath, content, ct);
    }

    public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var fullPath = ResolveSafePath(storagePath);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> ExistsAsync(string storagePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var fullPath = ResolveSafePath(storagePath);
        return Task.FromResult(File.Exists(fullPath));
    }

    private async Task<string> WriteFileAsync(string relativePath, Stream content, CancellationToken ct)
    {
        var fullPath = ResolveSafePath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fs, ct);

        return relativePath.Replace('\\', '/');
    }

    private string ResolveSafePath(string relativePath)
    {
        var normalized = relativePath.TrimStart('/', '\\');
        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, normalized));
        if (!fullPath.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Invalid storage path traversal detected.");
        }
        return fullPath;
    }
}
