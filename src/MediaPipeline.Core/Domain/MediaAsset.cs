namespace MediaPipeline.Core.Domain;

/// <summary>
/// Aggregate root representing a product image flowing through the async media pipeline.
/// Enforces valid state transitions: Pending -> Processing -> Completed | DeadLettered.
/// </summary>
public sealed class MediaAsset
{
    private readonly List<MediaVariant> _variants = [];
    private readonly List<string> _processingLogs = [];

    public Guid Id { get; init; }
    public string OriginalFileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string Sha256Hash { get; init; } = string.Empty;
    public string OriginalStoragePath { get; init; } = string.Empty;
    public string CorrelationId { get; private set; } = string.Empty;
    public MediaStatus Status { get; private set; } = MediaStatus.Pending;
    public string? ErrorMessage { get; private set; }
    public int RetryCount { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<MediaVariant> Variants => _variants.AsReadOnly();
    public IReadOnlyList<string> ProcessingLogs => _processingLogs.AsReadOnly();

    private MediaAsset() { }

    public static MediaAsset Create(
        string originalFileName,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        string originalStoragePath,
        string correlationId,
        DateTimeOffset? now = null,
        Guid? id = null)
    {
        var timestamp = now ?? DateTimeOffset.UtcNow;
        var asset = new MediaAsset
        {
            Id = id ?? Guid.NewGuid(),
            OriginalFileName = originalFileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            Sha256Hash = sha256Hash,
            OriginalStoragePath = originalStoragePath,
            CorrelationId = correlationId,
            Status = MediaStatus.Pending,
            CreatedAt = timestamp,
            UpdatedAt = timestamp
        };
        asset.AppendLog($"[Pending] Asset created ({sizeBytes} bytes, sha256={sha256Hash[..12]}...)");
        return asset;
    }

    public void MarkProcessing(DateTimeOffset? now = null)
    {
        if (Status != MediaStatus.Pending)
        {
            throw new InvalidOperationException(
                $"Cannot transition from {Status} to {MediaStatus.Processing}.");
        }

        Status = MediaStatus.Processing;
        ErrorMessage = null;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        AppendLog("[Processing] Async worker started variant generation.");
    }

    public void MarkCompleted(IEnumerable<MediaVariant> variants, DateTimeOffset? now = null)
    {
        if (Status != MediaStatus.Processing)
        {
            throw new InvalidOperationException(
                $"Cannot transition from {Status} to {MediaStatus.Completed}.");
        }

        _variants.Clear();
        _variants.AddRange(variants);
        Status = MediaStatus.Completed;
        ErrorMessage = null;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        AppendLog($"[Completed] Generated {_variants.Count} variants (thumbnail, catalog, storefront).");
    }

    public void MarkDeadLettered(string reason, DateTimeOffset? now = null)
    {
        if (Status is not (MediaStatus.Pending or MediaStatus.Processing))
        {
            throw new InvalidOperationException(
                $"Cannot transition from {Status} to {MediaStatus.DeadLettered}.");
        }

        Status = MediaStatus.DeadLettered;
        ErrorMessage = reason;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        AppendLog($"[DeadLettered] Routed to dead-letter queue: {reason}");
    }

    public void RequestReprocess(string newCorrelationId, DateTimeOffset? now = null)
    {
        if (Status == MediaStatus.Processing)
        {
            throw new InvalidOperationException("Cannot reprocess while asset is actively processing.");
        }

        RetryCount++;
        CorrelationId = newCorrelationId;
        Status = MediaStatus.Pending;
        ErrorMessage = null;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        AppendLog($"[Pending] Reprocess requested (attempt #{RetryCount}, correlation={newCorrelationId}).");
    }

    private void AppendLog(string message)
    {
        _processingLogs.Add($"{DateTimeOffset.UtcNow:O} {message}");
    }
}
