namespace Alarm112.Api.Services;

/// <summary>
/// Raz na okres zrzuca jeden wpisy loga ze snapshotem licznika uzycia sciezek API.
/// Wytluczenie: 0 lub wartosc ujemna wylacza raportowanie.
/// </summary>
public sealed class ApiVersionUsageReportHostedService : BackgroundService
{
    private readonly ApiVersionUsageTracker _tracker;
    private readonly ILogger<ApiVersionUsageReportHostedService> _logger;
    private readonly TimeSpan _interval;

    public ApiVersionUsageReportHostedService(
        ApiVersionUsageTracker tracker,
        IConfiguration configuration,
        ILogger<ApiVersionUsageReportHostedService> logger)
    {
        _tracker = tracker;
        _logger = logger;
        var minutes = configuration.GetValue("ApiVersioning:UsageReportIntervalMinutes", 15);
        _interval = minutes <= 0 ? TimeSpan.Zero : TimeSpan.FromMinutes(minutes);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_interval <= TimeSpan.Zero)
        {
            _logger.LogInformation("Raportowanie uzycia sciezek API wylaczone (ApiVersioning:UsageReportIntervalMinutes <= 0).");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var snapshot = _tracker.Snapshot();
            if (snapshot.Count == 0)
                continue;

            _logger.LogInformation(
                "Uzycie sciezek API: {Usage}. Kanoniczny kanal to /api/v1/&lt;zasob&gt;; alias i sciezki bez wersji wygasaja w terminie Sunset.",
                string.Join(", ", snapshot.Select(entry => $"{entry.Key}={entry.Value}")));
        }
    }
}