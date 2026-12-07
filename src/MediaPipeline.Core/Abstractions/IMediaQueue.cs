using MediaPipeline.Core.Contracts;
using MediaPipeline.Core.Domain;

namespace MediaPipeline.Core.Abstractions;

public interface IMediaQueue
{
    Task EnqueueAsync(MediaProcessingMessage message, CancellationToken ct = default);
    Task EnqueueDeadLetterAsync(DeadLetterEntry entry, CancellationToken ct = default);
}
