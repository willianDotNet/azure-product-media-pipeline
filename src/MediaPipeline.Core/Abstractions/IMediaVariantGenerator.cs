using MediaPipeline.Core.Domain;

namespace MediaPipeline.Core.Abstractions;

public sealed record GeneratedVariantContent(
    MediaVariantType VariantType,
    int Width,
    int Height,
    string ContentType,
    string FileExtension,
    byte[] Bytes);

public interface IMediaVariantGenerator
{
    Task<IReadOnlyList<GeneratedVariantContent>> GenerateVariantsAsync(
        byte[] originalBytes,
        string contentType,
        string originalFileName,
        CancellationToken ct = default);
}
