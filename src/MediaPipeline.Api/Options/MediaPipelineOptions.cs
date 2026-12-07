namespace MediaPipeline.Api.Options;

public sealed class MediaPipelineOptions
{
    public const string SectionName = "MediaPipeline";

    /// <summary>
    /// Execution mode: "Local" (filesystem + in-memory channel) or "Azure" (Blob Storage + Service Bus).
    /// </summary>
    public string Mode { get; set; } = "Local";

    public string LocalStoragePath { get; set; } = "data/media-storage";
    public int SimulatedProcessingDelayMs { get; set; } = 750;

    public string? BlobConnectionString { get; set; }
    public string BlobContainerName { get; set; } = "product-media";

    public string? ServiceBusConnectionString { get; set; }
    public string ServiceBusQueueName { get; set; } = "media-processing-queue";

    public string? ApplicationInsightsConnectionString { get; set; }
}
