using Alarm112.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Background service that fires bot ticks every 2 seconds for all active sessions.
/// </summary>
/// <remarks>
/// W środowisku multi-node używa <see cref="IDistributedLockService"/> do leader election —
/// tylko jeden węzeł przetwarza ticki botów w danym przedziale czasu.
/// Jeśli Redis jest niedostępny (InMemory lock), każdy węzeł przetwarza swoje ticki niezależnie.
/// </remarks>
public sealed class BotTickHostedService : BackgroundService
{
    // Okno rzadsze niż round tick (3 s) i niższe od najkrótszego cooldownMs profilu (1100 ms),
    // dzięki czemu pacing z data/config/bot_profiles.json ma realny wpływ na reakcje ról.
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(2);
    // Lock TTL krótszy niż interval — umożliwia failover gdy węzeł lider umrze
    private static readonly TimeSpan LeaderLockTtl = TimeSpan.FromSeconds(1.5);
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
            IAsyncDisposable? leaderLock;
            try
            {
                leaderLock = await _lockService.TryAcquireAsync(LeaderLockKey, LeaderLockTtl, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "BotTick: leader lock unavailable; skipping this tick");
                continue;
            }
            if (leaderLock is null)
            {
                _logger.LogDebug("BotTick: not leader, skipping tick");
                continue;
            }

            await using (leaderLock)
            {
                IReadOnlyList<string> sessionIds;
                try
                {
                    sessionIds = _store.GetActiveSessionIds();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "BotTick: session store unavailable; skipping this tick");
                    continue;
                }

                foreach (var sessionId in sessionIds)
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
