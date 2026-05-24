using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Implementuje logikę akcji dyspozytora: assign / reroute / reinforce / hold.
/// Cooldowny i deduplication są przechowywane in-memory (per-process).
/// </summary>
public sealed class DispatchActionService : IDispatchActionService
{
    private const int AssignCooldownSeconds = 0;
    private const int RerouteCooldownSeconds = 10;
    private const int ReinforceCooldownSeconds = 15;
    private const int HoldCooldownSeconds = 20;

    private readonly ISessionStore _store;
    private readonly ILogger<DispatchActionService> _logger;

    // CorrelationId → result  (idempotency)
    private readonly ConcurrentDictionary<string, DispatchActionResultDto> _processed = new(StringComparer.Ordinal);

    // unitId → cooldown-until (UTC)
    private readonly ConcurrentDictionary<string, DateTimeOffset> _unitCooldowns = new(StringComparer.Ordinal);

    public DispatchActionService(ISessionStore store, ILogger<DispatchActionService> logger)
    {
        _store = store;
        _logger = logger;
    }

    public Task<DispatchActionResultDto> ExecuteAsync(
        string sessionId,
        DispatchActionDto action,
        CancellationToken cancellationToken)
    {
        // Idempotency check
        if (_processed.TryGetValue(action.CorrelationId, out var cached))
        {
            _logger.LogDebug("DispatchAction duplicate: {CorrelationId}", action.CorrelationId);
            return Task.FromResult(cached with { Duplicate = true });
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
            return Task.FromResult(notFound);
        }

        // Cooldown check
        if (_unitCooldowns.TryGetValue(action.UnitId, out var cooldownUntil) && cooldownUntil > DateTimeOffset.UtcNow)
        {
            var remaining = (int)(cooldownUntil - DateTimeOffset.UtcNow).TotalSeconds;
            var cooldownResult = new DispatchActionResultDto(
                Accepted: false,
                ResultCode: "cooldown_active",
                OutcomeMessage: $"Jednostka {action.UnitId} niedostępna przez {remaining}s.",
                CooldownSeconds: remaining,
                ScoreDelta: 0,
                IsBot: action.IsBot,
                Duplicate: false);
            return Task.FromResult(cooldownResult);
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
            _unitCooldowns[action.UnitId] = DateTimeOffset.UtcNow.AddSeconds(cooldownSec);

        var result = new DispatchActionResultDto(
            Accepted: resultCode == "ok",
            ResultCode: resultCode,
            OutcomeMessage: outcomeMessage,
            CooldownSeconds: cooldownSec,
            ScoreDelta: scoreDelta,
            IsBot: action.IsBot,
            Duplicate: false);

        _processed[action.CorrelationId] = result;

        _logger.LogInformation(
            "DispatchAction {ActionType} session={SessionId} unit={UnitId} incident={IncidentId} result={ResultCode} bot={IsBot}",
            action.ActionType, sessionId, action.UnitId, action.IncidentId, resultCode, action.IsBot);

        return Task.FromResult(result);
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
}
