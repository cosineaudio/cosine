using Cosine.Core.Entities;

namespace Cosine.Core.Interfaces;

public interface IPlayHistoryService
{
    Task RecordPlayAsync(Guid userId, Guid trackId, CancellationToken ct = default);

    /// <summary>
    /// Records a play with optional client metadata. Kept as a second member so existing
    /// callers and test fakes that only implement the original signature keep working.
    /// </summary>
    Task RecordPlayAsync(Guid userId, Guid trackId, string? source, CancellationToken ct = default)
        => RecordPlayAsync(userId, trackId, ct);
    Task<IReadOnlyList<Track>> GetRecentPlaysAsync(Guid userId, int limit = 50, CancellationToken ct = default);
    Task<IReadOnlyList<(Track Track, int Count)>> GetMostPlayedAsync(Guid userId, int limit = 50, CancellationToken ct = default);
    Task<int> CleanupAsync(TimeSpan retention, CancellationToken ct = default);
}
