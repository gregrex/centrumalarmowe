using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

public sealed class TelemetryRetentionService(
    ITelemetryStore store,
    TelemetryRetentionOptions options,
    TimeProvider clock) : ITelemetryRetentionService
{
    public bool IsEnabled => options.IsEnabled;

    public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        if (!options.IsEnabled)
            return Task.FromResult(0);

        var cutoff = clock.GetUtcNow().AddDays(-options.RetentionDays);
        return store.DeleteBeforeAsync(cutoff, cancellationToken);
    }
}
