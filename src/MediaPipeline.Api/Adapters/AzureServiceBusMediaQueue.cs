using System.Text.Json;
using Azure.Messaging.ServiceBus;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Domain;

namespace MediaPipeline.Api.Adapters;

/// <summary>
/// Azure Service Bus adapter implementing IMediaQueue for decoupled async processing.
/// </summary>
public sealed class AzureServiceBusMediaQueue : IMediaQueue, IAsyncDisposable
{
    private readonly ServiceBusSender _sender;

    public AzureServiceBusMediaQueue(ServiceBusClient client, string queueName)
    {
        _sender = client.CreateSender(queueName);
    }

    public async Task EnqueueAsync(MediaProcessingMessage message, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(message);
        var sbMessage = new ServiceBusMessage(payload)
        {
            ContentType = "application/json",
            CorrelationId = message.CorrelationId,
            MessageId = $"{message.AssetId:N}-{message.Attempt}"
        };

        await _sender.SendMessageAsync(sbMessage, ct);
    }

    public Task EnqueueDeadLetterAsync(DeadLetterEntry entry, CancellationToken ct = default)
    {
        // In Azure mode, Service Bus manages the native $deadletterqueue sub-queue automatically
        // when the Azure Function dead-letters a message.
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => _sender.DisposeAsync();
}
