using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Persistence;

public sealed class InMemoryTelemetryStore : ITelemetryStore
{
    private readonly object _gate = new();
    private readonly List<TelemetryEventRecord> _events = [];

    public Task AppendAsync(TelemetryEventRecord record, CancellationToken cancellationToken = default)
    {
        lock (_gate) _events.Add(record);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TelemetryEventRecord>> GetSinceAsync(
        DateTimeOffset fromUtc, DateTimeOffset toUtc, int limit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IReadOnlyList<TelemetryEventRecord> result = _events
                .Where(item => item.CreatedAtUtc >= fromUtc && item.CreatedAtUtc <= toUtc)
                .OrderByDescending(item => item.CreatedAtUtc)
                .Take(Math.Clamp(limit, 1, 5000))
                .ToArray();
            return Task.FromResult(result);
        }
    }

    public Task<int> DeleteBeforeAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
            return Task.FromResult(_events.RemoveAll(item => item.CreatedAtUtc < cutoffUtc));
    }
}
