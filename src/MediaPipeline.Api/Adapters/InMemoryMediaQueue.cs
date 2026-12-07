using System.Threading.Channels;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Domain;

namespace MediaPipeline.Api.Adapters;

/// <summary>
/// In-memory System.Threading.Channels queue simulating Azure Service Bus locally.
/// </summary>
public sealed class InMemoryMediaQueue : IMediaQueue
{
    private readonly Channel<MediaProcessingMessage> _channel = Channel.CreateUnbounded<MediaProcessingMessage>();
    private readonly Channel<DeadLetterEntry> _deadLetterChannel = Channel.CreateUnbounded<DeadLetterEntry>();

    public ChannelReader<MediaProcessingMessage> Reader => _channel.Reader;
    public ChannelReader<DeadLetterEntry> DeadLetterReader => _deadLetterChannel.Reader;

    public async Task EnqueueAsync(MediaProcessingMessage message, CancellationToken ct = default)
    {
        await _channel.Writer.WriteAsync(message, ct);
    }

    public async Task EnqueueDeadLetterAsync(DeadLetterEntry entry, CancellationToken ct = default)
    {
        await _deadLetterChannel.Writer.WriteAsync(entry, ct);
    }
}
