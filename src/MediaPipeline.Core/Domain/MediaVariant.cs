namespace MediaPipeline.Core.Domain;

/// <summary>
/// Represents a generated resolution variant of a product media asset.
/// </summary>
public sealed record MediaVariant(
    MediaVariantType Type,
    int Width,
    int Height,
    string ContentType,
    long SizeBytes,
    string StoragePath,
    DateTimeOffset GeneratedAt);
