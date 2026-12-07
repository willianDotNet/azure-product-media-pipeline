using System.Security.Cryptography;

namespace MediaPipeline.Core.Services;

/// <summary>
/// Computes deterministic SHA-256 digests for content-based deduplication.
/// </summary>
public static class Sha256ContentHasher
{
    public static string ComputeHex(byte[] content)
    {
        var hash = SHA256.HashData(content);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
