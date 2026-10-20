namespace Alarm112.Application.Interfaces;

public interface ITelemetryRetentionService
{
    bool IsEnabled { get; }

    Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default);
}
