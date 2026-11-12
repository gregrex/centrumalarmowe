using Alarm112.Api.Hubs;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace Alarm112.Api.Services;

/// <summary>
/// Okresowo rozglosza autorytatywny stan rundy (RoundStateDto) do grup SignalR aktywnych sesji.
/// Uzupeinia cykl PULL (GET /round-state) o push serwerowy: co 3 s (RoundTickSeconds) wysyla
/// round.state do kazdej sesji w stanie Active. Blad pojedynczej sesji nie zatrzymuje petli.
/// </summary>
public sealed class RoundStateBroadcastHostedService(
    IRoundRuntimeService roundRuntime,
    ISessionStore store,
    IHubContext<SessionHub> hub,
    ILogger<RoundStateBroadcastHostedService> logger,
    IDistributedLockService? lockService = null) : BackgroundService
{
    private const int RoundTickSeconds = 3;
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(RoundTickSeconds);
    // Leader lock TTL krotszy niz interval rozgloszania - umozliwia przejecie gdy lider padnie.
    private static readonly TimeSpan LeaderLockTtl = TimeSpan.FromSeconds(2);
    private const string LeaderLockKey = "roundstate:leader";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TickInterval, stoppingToken);
                await BroadcastRoundStatesAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown - nic wiecej nie robimy.
        }
    }

    /// <summary>Wysyla round.state do kazdej aktywnej sesji przez grupe SignalR o id sesji.</summary>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Liczba faktycznie rozeslanych stanow rundy.</returns>
    public Task<int> BroadcastRoundStatesAsync(CancellationToken cancellationToken)
        => WithLeaderLockAsync(
            token => BroadcastAsync(
                (sessionId, state, sendToken) => hub.Clients.Group(sessionId).SendAsync("round.state", state, sendToken),
                token),
            cancellationToken);

    /// <summary>
    /// Odpala podana prace tylko gdy ten wezel jest liderem rozgloszania (leader election).
    /// Single-node (lockService null) pracuje zawsze; gdy inny wezel trzyma lock, tick jest pomijany;
    /// blad infrastruktury locka nie zatrzymuje petli tla, jest logowany.
    /// </summary>
    /// <param name="workAsync">Praca uruchamiana wylacznie przez lidera.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Wynik pracy lub 0 gdy wezel nie jest liderem badz lock jest niedostepny.</returns>
    public async Task<int> WithLeaderLockAsync(
        Func<CancellationToken, Task<int>> workAsync,
        CancellationToken cancellationToken)
    {
        if (lockService is null)
            return await workAsync(cancellationToken);

        IAsyncDisposable? leaderLock;
        try
        {
            leaderLock = await lockService.TryAcquireAsync(LeaderLockKey, LeaderLockTtl, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "RoundState push: leader lock unavailable; skipping this tick");
            return 0;
        }
        if (leaderLock is null)
        {
            logger.LogDebug("RoundState push: not leader, skipping this tick");
            return 0;
        }

        await using (leaderLock)
            return await workAsync(cancellationToken);
    }

    /// <summary>
    /// Przechodzi po aktywnych sesjach i rozglosza ich stan przez podany kana wysylki.
    /// Oddzielone od wysylki SignalR, aby logic filtrowania i izolacji bledow byla testowalna.
    /// </summary>
    /// <param name="sendAsync">Kanat dostarczenia stanu (np. grupa SignalR).</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Liczba faktycznie rozeslanych stanow rundy.</returns>
    public async Task<int> BroadcastAsync(
        Func<string, RoundStateDto, CancellationToken, Task> sendAsync,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<string> sessionIds;
        try
        {
            sessionIds = store.GetActiveSessionIds();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "RoundState push: session store unavailable; skipping this tick");
            return 0;
        }

        var broadcastCount = 0;
        foreach (var sessionId in sessionIds)
        {
            try
            {
                var snapshot = store.TryGet(sessionId);
                if (snapshot is null || !string.Equals(snapshot.State, "Active", StringComparison.Ordinal))
                    continue;

                var state = await roundRuntime.GetRoundStateAsync(sessionId, cancellationToken);
                await sendAsync(sessionId, state, cancellationToken);
                broadcastCount++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // Log but continue - jeden blad sesji nie moze zatrzymac petli rozgloszania.
                logger.LogError(exception, "RoundState push failed for session {SessionId}", sessionId);
            }
        }

        return broadcastCount;
    }
}
