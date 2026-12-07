using MediaPipeline.Core.Domain;

namespace MediaPipeline.Core.Abstractions;

public interface IMediaRepository
{
    Task<MediaAsset?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<MediaAsset?> GetByHashAsync(string sha256Hash, CancellationToken ct = default);
    Task<IReadOnlyList<MediaAsset>> ListAsync(CancellationToken ct = default);
    Task UpsertAsync(MediaAsset asset, CancellationToken ct = default);

    Task AddDeadLetterAsync(DeadLetterEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<DeadLetterEntry>> ListDeadLettersAsync(CancellationToken ct = default);
}
