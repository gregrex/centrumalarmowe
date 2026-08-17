using Alarm112.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Background service usuwający stare sesje z <see cref="ISessionStore"/>.
/// Uruchamiany co <see cref="CleanupInterval"/> (domyślnie 5 minut).
/// Progi usuwania:
///   - sesje Active starsze niż <see cref="ActiveSessionMaxAge"/> (60 min) → usunięte
///   - sesje Archived/Summary/inne starsze niż <see cref="ClosedSessionMaxAge"/> (24h) → usunięte
/// </summary>
public sealed class SessionCleanupHostedService : BackgroundService
{
    private static readonly TimeSpan CleanupInterval     = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ActiveSessionMaxAge = TimeSpan.FromMinutes(60);
    private static readonly TimeSpan ClosedSessionMaxAge = TimeSpan.FromHours(24);

    private readonly ISessionStore _store;
    private readonly ILogger<SessionCleanupHostedService> _logger;

    public SessionCleanupHostedService(ISessionStore store, ILogger<SessionCleanupHostedService> logger)
    {
        _store  = store;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SessionCleanupHostedService started (interval={Interval})", CleanupInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(CleanupInterval, stoppingToken).ConfigureAwait(false);

            try
            {
                RunCleanup();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "SessionCleanupHostedService: unexpected error during cleanup");
            }
        }
    }

    private void RunCleanup()
    {
        var now       = DateTimeOffset.UtcNow;
        var ids       = _store.GetActiveSessionIds();
        int removed   = 0;

        foreach (var id in ids)
        {
            var snapshot = _store.TryGet(id);
            if (snapshot is null) continue;

            var age    = now - snapshot.CreatedAt;
            var isOpen = string.Equals(snapshot.State, "Active",    StringComparison.OrdinalIgnoreCase)
                      || string.Equals(snapshot.State, "Lobby",     StringComparison.OrdinalIgnoreCase)
                      || string.Equals(snapshot.State, "Countdown", StringComparison.OrdinalIgnoreCase);

            var maxAge  = isOpen ? ActiveSessionMaxAge : ClosedSessionMaxAge;

            if (age > maxAge)
            {
                if (_store.Remove(id))
                {
                    removed++;
                    _logger.LogInformation(
                        "Session {SessionId} (state={State}, age={AgeMin}min) removed by GC",
                        id, snapshot.State, (int)age.TotalMinutes);
                }
            }
        }

        if (removed > 0)
            _logger.LogInformation("SessionCleanupHostedService: removed {Count} expired sessions", removed);
    }
}
