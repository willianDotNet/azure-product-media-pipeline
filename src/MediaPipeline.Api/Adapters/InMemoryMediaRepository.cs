using System.Collections.Concurrent;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Domain;

namespace MediaPipeline.Api.Adapters;

/// <summary>
/// Thread-safe in-memory repository for MediaAsset metadata, SHA-256 deduplication index, and dead-letters.
/// </summary>
public sealed class InMemoryMediaRepository : IMediaRepository
{
    private readonly ConcurrentDictionary<Guid, MediaAsset> _assets = new();
    private readonly ConcurrentDictionary<string, Guid> _hashIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<DeadLetterEntry> _deadLetters = new();

    public Task<MediaAsset?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _assets.TryGetValue(id, out var asset);
        return Task.FromResult(asset);
    }

    public Task<MediaAsset?> GetByHashAsync(string sha256Hash, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (_hashIndex.TryGetValue(sha256Hash, out var id) && _assets.TryGetValue(id, out var asset))
        {
            return Task.FromResult<MediaAsset?>(asset);
        }
        return Task.FromResult<MediaAsset?>(null);
    }

    public Task<IReadOnlyList<MediaAsset>> ListAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<MediaAsset> list = _assets.Values
            .OrderByDescending(a => a.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }

    public Task UpsertAsync(MediaAsset asset, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _assets[asset.Id] = asset;
        _hashIndex[asset.Sha256Hash] = asset.Id;
        return Task.CompletedTask;
    }

    public Task AddDeadLetterAsync(DeadLetterEntry entry, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _deadLetters.Enqueue(entry);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DeadLetterEntry>> ListDeadLettersAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<DeadLetterEntry> entries = _deadLetters
            .OrderByDescending(e => e.DeadLetteredAt)
            .ToList();
        return Task.FromResult(entries);
    }
}
