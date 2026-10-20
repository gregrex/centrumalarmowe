using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

public interface ITelemetryStore
{
    Task AppendAsync(TelemetryEventRecord record, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TelemetryEventRecord>> GetSinceAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int limit,
        CancellationToken cancellationToken = default);

    Task<int> DeleteBeforeAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default);
}
