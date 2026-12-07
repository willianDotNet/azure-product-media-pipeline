using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace MediaPipeline.Core.Diagnostics;

/// <summary>
/// Central OpenTelemetry instrumentation source for end-to-end tracing and metrics
/// across the API, message queue, and Azure Functions worker.
/// </summary>
public static class MediaPipelineTelemetry
{
    public const string ServiceName = "MediaPipeline";
    public const string ActivitySourceName = "MediaPipeline.Pipeline";
    public const string MeterName = "MediaPipeline.Metrics";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName, "1.0.0");
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Counter<long> UploadsReceived =
        Meter.CreateCounter<long>("media.uploads.received", unit: "{file}", description: "Total media uploads received");

    public static readonly Counter<long> UploadsDeduplicated =
        Meter.CreateCounter<long>("media.uploads.deduplicated", unit: "{file}", description: "Total uploads deduplicated by SHA-256");

    public static readonly Counter<long> VariantsGenerated =
        Meter.CreateCounter<long>("media.variants.generated", unit: "{variant}", description: "Total resolution variants generated");

    public static readonly Counter<long> DeadLetteredMessages =
        Meter.CreateCounter<long>("media.messages.deadlettered", unit: "{message}", description: "Total messages sent to dead-letter");

    public static readonly Histogram<double> ProcessingDurationMs =
        Meter.CreateHistogram<double>("media.processing.duration", unit: "ms", description: "Duration of async media processing");
}
