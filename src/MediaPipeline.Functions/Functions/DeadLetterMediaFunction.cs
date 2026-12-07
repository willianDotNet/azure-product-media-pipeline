using Azure.Messaging.ServiceBus;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Domain;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace MediaPipeline.Functions.Functions;

/// <summary>
/// Consumes Service Bus $deadletterqueue messages to persist audit records and emit telemetry.
/// </summary>
public sealed class DeadLetterMediaFunction
{
    private readonly IMediaRepository _repository;
    private readonly ILogger<DeadLetterMediaFunction> _logger;

    public DeadLetterMediaFunction(
        IMediaRepository repository,
        ILogger<DeadLetterMediaFunction> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    [Function(nameof(DeadLetterMediaFunction))]
    public async Task Run(
        [ServiceBusTrigger("media-processing-queue/$deadletterqueue", Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions,
        CancellationToken ct)
    {
        var reason = message.DeadLetterReason ?? "UnknownDeadLetterReason";
        var description = message.DeadLetterErrorDescription ?? string.Empty;

        _logger.LogError(
            "Dead-lettered Service Bus message {MessageId} (CorrelationId: {CorrelationId}): {Reason} - {Description}",
            message.MessageId, message.CorrelationId, reason, description);

        var entry = new DeadLetterEntry(
            Guid.NewGuid(),
            Guid.TryParse(message.MessageId.Split('-').FirstOrDefault(), out var assetId) ? assetId : null,
            message.CorrelationId ?? message.MessageId,
            $"{reason}: {description}".Trim(' ', ':'),
            message.Body.ToString(),
            message.DeliveryCount,
            DateTimeOffset.UtcNow);

        await _repository.AddDeadLetterAsync(entry, ct);
        await messageActions.CompleteMessageAsync(message, ct);
    }
}
