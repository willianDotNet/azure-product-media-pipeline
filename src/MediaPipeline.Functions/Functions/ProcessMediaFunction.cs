using System.Text.Json;
using Azure.Messaging.ServiceBus;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace MediaPipeline.Functions.Functions;

/// <summary>
/// Azure Functions Isolated Worker trigger consuming media-processing-queue from Azure Service Bus.
/// Generates thumbnail, catalog, and storefront variants and dead-letters invalid/corrupt payloads.
/// </summary>
public sealed class ProcessMediaFunction
{
    private readonly MediaProcessingService _processingService;
    private readonly ILogger<ProcessMediaFunction> _logger;

    public ProcessMediaFunction(
        MediaProcessingService processingService,
        ILogger<ProcessMediaFunction> logger)
    {
        _processingService = processingService;
        _logger = logger;
    }

    [Function(nameof(ProcessMediaFunction))]
    public async Task Run(
        [ServiceBusTrigger("media-processing-queue", Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions,
        CancellationToken ct)
    {
        var body = message.Body.ToString();
        MediaProcessingMessage? payload;

        try
        {
            payload = JsonSerializer.Deserialize<MediaProcessingMessage>(body);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Malformed JSON in Service Bus message {MessageId}. Dead-lettering.", message.MessageId);
            await messageActions.DeadLetterMessageAsync(
                message,
                deadLetterReason: "MalformedPayload",
                deadLetterErrorDescription: ex.Message,
                cancellationToken: ct);
            return;
        }

        if (payload is null || payload.SimulateCorruptPayload || payload.AssetId == Guid.Empty)
        {
            var reason = payload?.SimulateCorruptPayload == true
                ? "SimulatedCorruptPayload"
                : "InvalidMessageContract";

            _logger.LogWarning("Invalid message {MessageId} ({Reason}). Dead-lettering.", message.MessageId, reason);
            await messageActions.DeadLetterMessageAsync(
                message,
                deadLetterReason: reason,
                deadLetterErrorDescription: "Message failed contract validation.",
                cancellationToken: ct);
            return;
        }

        await _processingService.ProcessMessageAsync(payload, ct);
        await messageActions.CompleteMessageAsync(message, ct);
    }
}
