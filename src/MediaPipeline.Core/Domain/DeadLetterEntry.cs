namespace MediaPipeline.Core.Domain;

/// <summary>
/// Records an invalid, corrupt, or unprocessable message routed to the dead-letter queue.
/// </summary>
public sealed record DeadLetterEntry(
    Guid Id,
    Guid? AssetId,
    string CorrelationId,
    string Reason,
    string RawPayload,
    int Attempt,
    DateTimeOffset DeadLetteredAt);
