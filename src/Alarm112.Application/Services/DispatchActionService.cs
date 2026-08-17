using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Implementuje logikę akcji dyspozytora: assign / reroute / reinforce / hold.
/// Cooldowny i idempotency cache są przechowywane w <see cref="IDistributedCacheService"/>
/// (Redis w produkcji, InMemory w dev/testach).
/// </summary>
public sealed class DispatchActionService : IDispatchActionService
{
    private const int AssignCooldownSeconds = 0;
    private const int RerouteCooldownSeconds = 10;
    private const int ReinforceCooldownSeconds = 15;
    private const int HoldCooldownSeconds = 20;

    private static readonly TimeSpan IdempotencyTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxCooldownTtl = TimeSpan.FromSeconds(HoldCooldownSeconds + 5);

    private readonly ISessionStore _store;
    private readonly IDistributedCacheService _cache;
    private readonly ILogger<DispatchActionService> _logger;

    public DispatchActionService(ISessionStore store, IDistributedCacheService cache, ILogger<DispatchActionService> logger)
    {
        _store = store;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Wykonuje akcję dyspozytora (assign/reroute/reinforce/hold) dla podanej sesji.
    /// Sprawdza idempotentność przez <paramref name="action"/>.CorrelationId,
    /// waliduje stan sesji i nakłada cooldown na jednostkę.
    /// </summary>
    /// <param name="sessionId">Identyfikator aktywnej sesji.</param>
    /// <param name="action">DTO akcji dyspozytorskiej z typem, jednostką i incydentem.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Wynik akcji: czy zaakceptowana, kod rezultatu, delta punktów, czas cooldownu.</returns>
    public async Task<DispatchActionResultDto> ExecuteAsync(
        string sessionId,
        DispatchActionDto action,
        CancellationToken cancellationToken)
    {
        // Business rule: action replay protection is scoped to a single session.
        // The same CorrelationId may appear in another session and must not be treated as duplicate.
        var idempotencyKey = $"dispatch:idem:{sessionId}:{action.CorrelationId}";
        var cached = await _cache.GetAsync<DispatchActionResultDto>(idempotencyKey, cancellationToken);
        if (cached is not null)
        {
            _logger.LogDebug("DispatchAction duplicate: {CorrelationId}", action.CorrelationId);
            return cached with { Duplicate = true };
        }

        var session = _store.TryGet(sessionId);
        if (session is null)
        {
            var notFound = new DispatchActionResultDto(
                Accepted: false,
                ResultCode: "session_not_found",
                OutcomeMessage: "Sesja nie istnieje.",
                CooldownSeconds: 0,
                ScoreDelta: 0,
                IsBot: action.IsBot,
                Duplicate: false);
            return notFound;
        }

        // Business rule: unit cooldown is isolated per session to avoid cross-session bleed.
        var cooldownKey = $"dispatch:cooldown:{sessionId}:{action.UnitId}";
        var cooldownUntilStr = await _cache.GetAsync<CooldownEntry>(cooldownKey, cancellationToken);
        if (cooldownUntilStr is not null && cooldownUntilStr.ExpiresAt > DateTimeOffset.UtcNow)
        {
            var remaining = (int)(cooldownUntilStr.ExpiresAt - DateTimeOffset.UtcNow).TotalSeconds;
            var cooldownResult = new DispatchActionResultDto(
                Accepted: false,
                ResultCode: "cooldown_active",
                OutcomeMessage: $"Jednostka {action.UnitId} niedostępna przez {remaining}s.",
                CooldownSeconds: remaining,
                ScoreDelta: 0,
                IsBot: action.IsBot,
                Duplicate: false);
            return cooldownResult;
        }

        var (resultCode, outcomeMessage, cooldownSec, scoreDelta) = action.ActionType switch
        {
            "assign"    => ExecuteAssign(action),
            "reroute"   => ExecuteReroute(action),
            "reinforce" => ExecuteReinforce(action),
            "hold"      => ExecuteHold(action),
            _           => ("invalid_action", "Nieznana akcja.", 0, 0)
        };

        if (cooldownSec > 0)
        {
            var expiresAt = DateTimeOffset.UtcNow.AddSeconds(cooldownSec);
            await _cache.SetAsync(cooldownKey, new CooldownEntry(expiresAt), MaxCooldownTtl, cancellationToken);
        }

        // Mutate session snapshot so live HUD endpoints reflect the action immediately
        if (resultCode == "ok")
            MutateSessionSnapshot(session, action);

        var result = new DispatchActionResultDto(
            Accepted: resultCode == "ok",
            ResultCode: resultCode,
            OutcomeMessage: outcomeMessage,
            CooldownSeconds: cooldownSec,
            ScoreDelta: scoreDelta,
            IsBot: action.IsBot,
            Duplicate: false);

        await _cache.SetAsync(idempotencyKey, result, IdempotencyTtl, cancellationToken);

        _logger.LogInformation(
            "DispatchAction {ActionType} session={SessionId} unit={UnitId} incident={IncidentId} result={ResultCode} bot={IsBot}",
            action.ActionType, sessionId, action.UnitId, action.IncidentId, resultCode, action.IsBot);

        return result;
    }

    private static (string code, string message, int cooldown, int score) ExecuteAssign(DispatchActionDto action)
    {
        if (string.IsNullOrWhiteSpace(action.IncidentId))
            return ("invalid_state", "Brak identyfikatora incydentu.", 0, 0);

        return ("ok",
            $"Jednostka {action.UnitId} przypisana do {action.IncidentId}.",
            AssignCooldownSeconds,
            score: 10);
    }

    private static (string code, string message, int cooldown, int score) ExecuteReroute(DispatchActionDto action)
    {
        if (string.IsNullOrWhiteSpace(action.IncidentId))
            return ("invalid_state", "Brak nowego celu trasy.", 0, 0);

        return ("ok",
            $"Trasa jednostki {action.UnitId} zmieniona → {action.IncidentId}.",
            RerouteCooldownSeconds,
            score: 5);
    }

    private static (string code, string message, int cooldown, int score) ExecuteReinforce(DispatchActionDto action)
    {
        if (string.IsNullOrWhiteSpace(action.IncidentId))
            return ("invalid_state", "Brak identyfikatora incydentu.", 0, 0);

        return ("ok",
            $"Jednostka {action.UnitId} wzmocniła akcję w {action.IncidentId}.",
            ReinforceCooldownSeconds,
            score: 8);
    }

    private static (string code, string message, int cooldown, int score) ExecuteHold(DispatchActionDto action) =>
        ("ok",
            $"Jednostka {action.UnitId} wstrzymana — oczekuje na rozkaz.",
            HoldCooldownSeconds,
            score: -2);

    /// <summary>Pomocniczy model przechowujący czas wygaśnięcia cooldownu w cache.</summary>
    private sealed record CooldownEntry(DateTimeOffset ExpiresAt);

    /// <summary>
    /// Aktualizuje snapshot sesji w store tak, aby live HUD widział zmianę statusu
    /// jednostki i incydentu bezpośrednio po zaakceptowanej akcji dyspozytora.
    /// </summary>
    private void MutateSessionSnapshot(SessionSnapshotDto session, DispatchActionDto action)
    {
        var updatedUnits = session.Units
            .Select(u =>
            {
                if (!string.Equals(u.UnitId, action.UnitId, StringComparison.OrdinalIgnoreCase))
                    return u;
                var newStatus = action.ActionType switch
                {
                    "assign"    => "on_route",
                    "reroute"   => "on_route",
                    "reinforce" => "on_route",
                    "hold"      => "available",
                    _           => u.Status
                };
                return u with { Status = newStatus };
            })
            .ToList();

        var updatedIncidents = session.Incidents
            .Select(inc =>
            {
                if (string.IsNullOrWhiteSpace(action.IncidentId) ||
                    !string.Equals(inc.IncidentId, action.IncidentId, StringComparison.OrdinalIgnoreCase))
                    return inc;
                var newStatus = action.ActionType switch
                {
                    "assign"    => "dispatched",
                    "reroute"   => "dispatched",
                    "reinforce" => "reinforced",
                    "hold"      => "pending",
                    _           => inc.Status
                };
                return inc with { Status = newStatus };
            })
            .ToList();

        var mutated = session with
        {
            Units     = updatedUnits,
            Incidents = updatedIncidents
        };
        _store.Save(mutated);
    }
}
