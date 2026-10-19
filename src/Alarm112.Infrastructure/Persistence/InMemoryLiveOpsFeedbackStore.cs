using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Persistence;

public sealed class InMemoryLiveOpsFeedbackStore : ILiveOpsFeedbackStore
{
    private readonly ConcurrentDictionary<long, LiveOpsFeedbackRecord> _records = new();
    private long _nextId;

    public Task<LiveOpsFeedbackRecord> CreateAsync(LiveOpsFeedbackRecord record, CancellationToken cancellationToken = default)
    {
        var created = record with { Id = Interlocked.Increment(ref _nextId) };
        _records[created.Id] = created;
        return Task.FromResult(created);
    }

    public Task<IReadOnlyList<LiveOpsFeedbackRecord>> ListAsync(
        string? buildId, string? status, int limit, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<LiveOpsFeedbackRecord> result = _records.Values
            .Where(item => string.IsNullOrWhiteSpace(buildId) || item.BuildId.Equals(buildId, StringComparison.OrdinalIgnoreCase))
            .Where(item => string.IsNullOrWhiteSpace(status) || item.Status.Equals(status, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.UpdatedAtUtc)
            .Take(Math.Clamp(limit, 1, 500))
            .ToArray();
        return Task.FromResult(result);
    }

    public Task<LiveOpsFeedbackRecord?> UpdateAsync(
        long id, LiveOpsFeedbackRecord update, CancellationToken cancellationToken = default)
    {
        if (!_records.TryGetValue(id, out var current))
            return Task.FromResult<LiveOpsFeedbackRecord?>(null);
        var updated = update with { Id = current.Id };
        _records[id] = updated;
        return Task.FromResult<LiveOpsFeedbackRecord?>(updated);
    }
}
