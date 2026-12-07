using System.Text;
using MediaPipeline.Api.Adapters;
using MediaPipeline.Core.Domain;
using MediaPipeline.Core.Services;

namespace MediaPipeline.Tests;

public sealed class Sha256DeduplicationTests
{
    [Fact]
    public void ComputeHex_ProducesDeterministic64CharLowercaseHash()
    {
        var bytes = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>");
        var hash1 = Sha256ContentHasher.ComputeHex(bytes);
        var hash2 = Sha256ContentHasher.ComputeHex(bytes);

        Assert.Equal(64, hash1.Length);
        Assert.Equal(hash1, hash2);
        Assert.Equal(hash1.ToLowerInvariant(), hash1);
    }

    [Fact]
    public async Task Repository_ReturnsExistingAsset_WhenSha256Matches()
    {
        var repo = new InMemoryMediaRepository();
        var bytes = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\"></svg>");
        var hash = Sha256ContentHasher.ComputeHex(bytes);

        var asset = MediaAsset.Create(
            "product-sneaker.svg",
            "image/svg+xml",
            bytes.Length,
            hash,
            "originals/1/product-sneaker.svg",
            "corr-1");

        await repo.UpsertAsync(asset);

        var deduplicated = await repo.GetByHashAsync(hash);
        Assert.NotNull(deduplicated);
        Assert.Equal(asset.Id, deduplicated.Id);
        Assert.Equal(hash, deduplicated.Sha256Hash);
    }
}
