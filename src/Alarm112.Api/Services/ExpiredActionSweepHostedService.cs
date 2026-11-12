using System.Collections.Concurrent;
using Alarm112.Api.Hubs;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace Alarm112.Api.Services;

/// <summary>
/// Okresowo wymiata wygasle shared actions i rozglosza jawny komunikat expired do grup SignalR aktywnych sesji.
/// Uzupelnia cykl PULL o push serwerowy: co 3 s (SweepTickSeconds) pobiera kolejke (co liczy i zapisuje
/// expired) oraz wysyla session.shared-action.expired dla kazdej pozycji w stanie expired, jednorazowo (dedup per sesja).
/// Blad pojedynczej sesji nie zatrzymuje petli. Bez leader locka (single-node) dziala zawsze; gdy inny wezel
/// trzyma lock, tick jest pomijany.
/// </summary>
public sealed class ExpiredActionSweepHostedService(
    ISharedActionCoordinator coordinator,
    ISessionStore store,
    IHubContext<SessionHub> hub,
    ILogger<ExpiredActionSweepHostedService> logger,
    IDistributedLockService? lockService = null) : BackgroundService
{
    private const int SweepTickSeconds = 3;
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(SweepTickSeconds);
    // Leader lock TTL krotszy niz interval wymiatania - umozliwia przejecie gdy lider padnie.
    private static readonly TimeSpan LeaderLockTtl = TimeSpan.FromSeconds(2);
    private const string LeaderLockKey = "sharedactionexpired:leader";

    // Zestaw ogloszonych expired id per sesja: zapobiega powtarzaniu tego samego komunikatu w kolejnych tickach.
    private readonly ConcurrentDictionary<string, HashSet<string>> _announced = new(StringComparer.Ordinal);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TickInterval, stoppingToken);
                await AnnounceExpiredAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown - nic wiecej nie robimy.
        }
    }

    /// <summary>Wysyla session.shared-action.expired do kazdej aktywnej sesji przez grupe SignalR o id sesji.</summary>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Liczba faktycznie rozeslanych komunikatow expired.</returns>
    public Task<int> AnnounceExpiredAsync(CancellationToken cancellationToken)
        => AnnounceExpiredAsync(
            (sessionId, item, token) =>
            {
                var envelope = new RealtimeEnvelopeDto(
                    Guid.NewGuid().ToString("N"), sessionId, "session.shared-action.expired",
                    DateTimeOffset.UtcNow, "system", item.SharedActionId, "1.0",
                    new { sessionId, sharedActionId = item.SharedActionId, resultCode = item.ResultCode });
                return hub.Clients.Group(sessionId).SendAsync("session.envelope", envelope, token);
            },
            cancellationToken);

    /// <summary>Wymiata i oglosza expired tylko gdy ten wezel jest liderem (leader election).</summary>
    /// <param name="sendAsync">Kanat dostarczenia pozycji expired (np. grupa SignalR).</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Liczba rozeslanych komunikatow expired lub 0 gdy wezel nie jest liderem.</returns>
    public Task<int> AnnounceExpiredAsync(
        Func<string, SharedActionQueueItemDto, CancellationToken, Task> sendAsync,
        CancellationToken cancellationToken)
        => WithLeaderLockAsync(token => AnnounceAsync(sendAsync, token), cancellationToken);

    /// <summary>
    /// Odpala podana prace tylko gdy ten wezel jest liderem wymiatania. Single-node (lockService null) pracuje zawsze;
    /// gdy inny wezel trzyma lock, tick jest pomijany; blad infrastruktury locka nie zatrzymuje petli tla.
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
            logger.LogError(exception, "SharedAction expired: leader lock unavailable; skipping this tick");
            return 0;
        }
        if (leaderLock is null)
        {
            logger.LogDebug("SharedAction expired: not leader, skipping this tick");
            return 0;
        }

        await using (leaderLock)
            return await workAsync(cancellationToken);
    }

    /// <summary>
    /// Przechodzi po aktywnych sesjach, pobiera kolejke (co wymiata i zapisuje expired) i oglosza
    /// pozycje w stanie expired, ktorych jeszcze nie rozeslano. Oddzielone od kanalu SignalR, aby
    /// logika wymiatania, dedupu i izolacji bledow byla testowalna.
    /// </summary>
    /// <param name="sendAsync">Kanat dostarczenia pozycji expired.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Liczba faktycznie rozeslanych komunikatow expired.</returns>
    public async Task<int> AnnounceAsync(
        Func<string, SharedActionQueueItemDto, CancellationToken, Task> sendAsync,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<string> sessionIds;
        try
        {
            sessionIds = store.GetActiveSessionIds();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "SharedAction expired: session store unavailable; skipping this tick");
            return 0;
        }

        var activeSet = new HashSet<string>(sessionIds, StringComparer.Ordinal);
        var sentCount = 0;
        foreach (var sessionId in sessionIds)
        {
            try
            {
                var snapshot = store.TryGet(sessionId);
                if (snapshot is null || !string.Equals(snapshot.State, "Active", StringComparison.Ordinal))
                    continue;

                var queue = await coordinator.GetQueueAsync(sessionId, cancellationToken);
                var announced = _announced.GetOrAdd(sessionId, _ => new HashSet<string>(StringComparer.Ordinal));
                foreach (var item in queue.Items)
                {
                    if (!string.Equals(item.State, SharedActionCoordinator.StateExpired, StringComparison.Ordinal))
                        continue;
                    if (!announced.Add(item.SharedActionId))
                        continue;
                    await sendAsync(sessionId, item, cancellationToken);
                    sentCount++;
                }

                // Przytnij dedup do pozycji wciaz obecnych w kolejce (reszta zostala wyczyszczona po retencji).
                var present = new HashSet<string>(queue.Items.Select(item => item.SharedActionId), StringComparer.Ordinal);
                announced.RemoveWhere(id => !present.Contains(id));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // Log but continue - jeden blad sesji nie moze zatrzymac petli wymiatania.
                logger.LogError(exception, "SharedAction expired sweep failed for session {SessionId}", sessionId);
            }
        }

        // Usun wpisy dedup dla sesji, ktore zniknely ze sklepu (zapobiega wyciekowi pamieci).
        foreach (var sessionId in _announced.Keys)
        {
            if (!activeSet.Contains(sessionId))
                _announced.TryRemove(sessionId, out _);
        }

        return sentCount;
    }
}