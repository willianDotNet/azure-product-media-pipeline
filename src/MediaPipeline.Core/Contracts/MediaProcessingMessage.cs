namespace MediaPipeline.Core.Contracts;

/// <summary>
/// Message published to Azure Service Bus (or local channel) to decouple upload from variant generation.
/// </summary>
public sealed record MediaProcessingMessage(
    Guid AssetId,
    string Sha256Hash,
    string ContentType,
    string OriginalStoragePath,
    string CorrelationId,
    int Attempt,
    DateTimeOffset EnqueuedAt,
    bool SimulateCorruptPayload = false);
