using Alarm112.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Background service that fires bot ticks every 5 seconds for all active sessions.
/// </summary>
/// <remarks>
/// W środowisku multi-node używa <see cref="IDistributedLockService"/> do leader election —
/// tylko jeden węzeł przetwarza ticki botów w danym przedziale czasu.
/// Jeśli Redis jest niedostępny (InMemory lock), każdy węzeł przetwarza swoje ticki niezależnie.
/// </remarks>
public sealed class BotTickHostedService : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(5);
    // Lock TTL krótszy niż interval — umożliwia failover gdy węzeł lider umrze
    private static readonly TimeSpan LeaderLockTtl = TimeSpan.FromSeconds(4);
    private const string LeaderLockKey = "bottick:leader";

    private readonly ISessionStore _store;
    private readonly IBotDirector _botDirector;
    private readonly IDistributedLockService _lockService;
    private readonly ILogger<BotTickHostedService> _logger;

    public BotTickHostedService(
        ISessionStore store,
        IBotDirector botDirector,
        IDistributedLockService lockService,
        ILogger<BotTickHostedService> logger)
    {
        _store = store;
        _botDirector = botDirector;
        _lockService = lockService;
        _logger = logger;
    }

    /// <summary>
    /// Główna pętla serwisu. Uruchamia ticki botów co <see cref="TickInterval"/> sekund
    /// dla każdej aktywnej sesji zwróconej przez <see cref="ISessionStore.GetActiveSessionIds"/>.
    /// Błąd pojedynczej sesji nie zatrzymuje pętli — jest logowany i pomijany.
    /// W środowisku multi-node tylko węzeł posiadający leader lock przetwarza ticki.
    /// </summary>
    /// <param name="stoppingToken">Token sygnalizujący żądanie zatrzymania serwisu.</param>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TickInterval, stoppingToken);

            // Leader election: try to acquire the lock for this tick window.
            // If another node holds the lock, skip this tick — it will handle it.
            var leaderLock = await _lockService.TryAcquireAsync(LeaderLockKey, LeaderLockTtl, stoppingToken);
            if (leaderLock is null)
            {
                _logger.LogDebug("BotTick: not leader, skipping tick");
                continue;
            }

            await using (leaderLock)
            {
                foreach (var sessionId in _store.GetActiveSessionIds())
                {
                    try
                    {
                        await _botDirector.ExecuteBotTickAsync(sessionId, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        // Log but continue — one session failure must not crash the bot tick loop
                        _logger.LogError(ex, "BotTick failed for session {SessionId}", sessionId);
                    }
                }
            }
        }
    }
}
