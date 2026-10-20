using Alarm112.Application.Interfaces;

namespace Alarm112.Api.Services;

internal sealed class TelemetryRetentionHostedService(
    ITelemetryRetentionService retention,
    TimeProvider clock,
    ILogger<TelemetryRetentionHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!retention.IsEnabled)
        {
            logger.LogInformation("Telemetry persistence and retention cleanup are disabled because no retention period is configured.");
            return;
        }

        await SweepAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await SweepAsync(stoppingToken);
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        try
        {
            var removed = await retention.PurgeExpiredAsync(cancellationToken);
            logger.LogInformation("Telemetry retention sweep removed {RemovedCount} expired events.", removed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Telemetry retention sweep failed; it will retry on the next scheduled run.");
        }
    }
}
