using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Ładuje profil bota z data/config/bot_profiles.json i wykonuje tick dla każdej roli
/// bez gracza ludzkiego w podanej sesji. Każda rola (CallBot, DispatchBot, OpsBot, CrisisBot)
/// ma własną strategię decyzyjną zgodną z jej odpowiedzialnościami w coop.
/// </summary>
public sealed class BotDirector : IBotDirector
{
    private readonly ISessionStore _store;
    private readonly ISessionService _sessionService;
    private readonly IContentBundleLoader _loader;
    private readonly IBotActionLog _log;
    private readonly IDistributedCacheService _cache;
    private readonly ILogger<BotDirector> _logger;
    private BotProfileConfig[]? _profiles;

    public BotDirector(
        ISessionStore store,
        ISessionService sessionService,
        IContentBundleLoader loader,
        IBotActionLog log,
        IDistributedCacheService cache,
        ILogger<BotDirector> logger)
    {
        _store = store;
        _sessionService = sessionService;
        _loader = loader;
        _log = log;
        _cache = cache;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task ExecuteBotTickAsync(string sessionId, CancellationToken cancellationToken)
    {
        var profiles = await GetProfilesAsync(cancellationToken);
        if (profiles.Length == 0) return;

        var snapshot = _store.TryGet(sessionId);
        if (snapshot is null || !CanActInSessionState(snapshot.State)) return;

        var botRoles = snapshot.Roles.Where(r => !r.HasHuman && r.HasBot).ToList();
        if (botRoles.Count == 0) return;

        var profile = profiles[StableBotProfileSelector.GetIndex(sessionId, profiles.Length)];

        foreach (var role in botRoles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            snapshot = _store.TryGet(sessionId);
            if (snapshot is null || !CanActInSessionState(snapshot.State)) return;
            var currentRole = snapshot.Roles.FirstOrDefault(
                current => string.Equals(current.Role, role.Role, StringComparison.OrdinalIgnoreCase));
            if (currentRole is null || currentRole.HasHuman || !currentRole.HasBot)
                continue;

            // Okno ochronne po reconnect: 10s — bot nie ingeruje
            var protectionKey = $"bot:protected:{sessionId}:{role.Role}";
            if (await _cache.GetAsync<string>(protectionKey, cancellationToken) is not null)
                continue;

            // Pacing roli (docs/ai/BOT_TUNING.md, reg.5 w docs/ai/03): cooldownMs profilu trzyma
            // rolę z dala od kolejnej akcji, dopóki nie minie jej okno. Klucz jest per sesja i per
            // rola, więc cooldown jednego bota nie blokuje pozostałych ani innych sesji.
            var cooldownKey = $"bot:cooldown:{sessionId}:{role.Role}";
            if (await _cache.GetAsync<string>(cooldownKey, cancellationToken) is not null)
                continue;

            var stabilizing = IsStabilizationMode(snapshot);
            if (CreateBotAction(sessionId, role.Role, profile, snapshot, stabilizing) is not { } action)
                continue;

            var result = await _sessionService.ApplyBotActionAsync(sessionId, action, cancellationToken);
            if (!result.Success)
            {
                _logger.LogDebug("Bot action {ActionType} was rejected for session {SessionId}: {Message}",
                    action.ActionType, sessionId, result.Message);
                continue;
            }

            var reason = ExtractReason(action);
            await _log.AppendAsync(new BotActionLogEntry(
                sessionId, role.Role, action.ActionType, reason, DateTimeOffset.UtcNow), cancellationToken);

            await ApplyRoleCooldownAsync(cooldownKey, profile.CooldownMs, cancellationToken);
        }
    }

    private static bool CanActInSessionState(string? state) =>
        string.Equals(state, "Active", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(state, "Recovery", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Pacing po udanej akcji (docs/ai/BOT_TUNING.md): cooldownMs profilu wyznacza najkrótszy odstęp
    /// między akcjami tej samej roli w tej samej sesji. Zero albo wartość ujemna wyłącza pacing,
    /// a wartości spoza zakresu walidacji admina (100-60000 ms) sprowadzamy do tego zakresu, żeby
    /// uszkodzony plik konfiguracyjny nie zapętlił bota i nie zamroził roli na wiele minut.
    /// Cooldown ustawiamy tylko po przyjętej akcji — odrzucona akcja nie karze roli czekaniem.
    /// </summary>
    private async Task ApplyRoleCooldownAsync(
        string cooldownKey, int cooldownMs, CancellationToken cancellationToken)
    {
        if (cooldownMs <= 0)
            return;

        var window = TimeSpan.FromMilliseconds(Math.Clamp(cooldownMs, 100, 60_000));
        await _cache.SetAsync(cooldownKey, "waiting", window, cancellationToken);
    }

    /// <summary>
    /// Tryb stabilizacji (docs/ai/06 reg.5, docs/gameplay/07 reg.4): gdy bez gracza jest
    /// co najmniej połowa ról, dyrektor trzyma sesję w stabilizacji zamiast karać ją eskalacją.
    /// Dolny próg dwóch ról bez gracza zostawia zwykły takeover przy pojedynczym rozłączeniu.
    /// </summary>
    private static bool IsStabilizationMode(SessionSnapshotDto snapshot)
    {
        var totalRoles = snapshot.Roles.Count;
        if (totalRoles == 0)
            return false;

        var offlineRoles = snapshot.Roles.Count(r => !r.HasHuman);
        return offlineRoles >= 2 && offlineRoles * 2 >= totalRoles;
    }

    /// <summary>
    /// Pasma riskTolerance (docs/ai/BOT_TUNING.md): wartość poniżej 0.3 wymaga wysokiej pewności,
    /// 0.3-0.7 zostawia próg stylu profilu, a powyżej 0.7 eskaluje przy małej ilości danych.
    /// Wartość spoza zakresu (brak w profilu) traktujemy jak standardowe pasmo.
    /// </summary>
    private static RiskBand ResolveRiskBand(double riskTolerance) => riskTolerance switch
    {
        > 0d and < 0.3d  => RiskBand.Cautious,
        > 0.7d and <= 1d => RiskBand.Aggressive,
        _                => RiskBand.Standard
    };

    /// <summary>
    /// CrisisBot: ostrożne pasmo podnosi próg procedur do 3, agresywne schodzi do 1.
    /// </summary>
    private static int BandAdjustedCrisisThreshold(BotProfileConfig profile, int styleThreshold, bool stabilizing)
    {
        var threshold = ResolveRiskBand(profile.RiskTolerance) switch
        {
            RiskBand.Cautious   => Math.Max(styleThreshold, 3),
            RiskBand.Aggressive => 1,
            _                   => styleThreshold
        };

        return threshold + (stabilizing ? 1 : 0);
    }

    /// <summary>
    /// OpsBot: ile incydentów krytycznych wywołuje koordynację priorytetów w danym paśmie.
    /// </summary>
    private static int OpsCriticalThreshold(BotProfileConfig profile) => ResolveRiskBand(profile.RiskTolerance) switch
    {
        RiskBand.Cautious   => 3,
        RiskBand.Aggressive => 1,
        _                   => 2
    };

    private enum RiskBand
    {
        Standard,
        Cautious,
        Aggressive
    }
    private async Task<BotProfileConfig[]> GetProfilesAsync(CancellationToken cancellationToken)
    {
        if (_profiles is not null) return _profiles;
        var raw = await _loader.LoadConfigAsync<BotProfilesJson>("bot_profiles.json", cancellationToken);
        _profiles = raw?.Profiles ?? [];
        return _profiles;
    }

    /// <summary>
    /// Kieruje logikę decyzyjną do odpowiedniej strategii roli.
    /// Każda rola ma inne obowiązki w coop — bot musi je odzwierciedlać.
    /// </summary>
    private static SessionActionDto? CreateBotAction(
        string sessionId,
        string role,
        BotProfileConfig profile,
        SessionSnapshotDto snapshot,
        bool stabilizing) => role switch
    {
        "CallOperator"          => CreateCallBotAction(sessionId, role, profile, snapshot),
        "Dispatcher"            => CreateDispatchBotAction(sessionId, role, profile, snapshot),
        "OperationsCoordinator" => CreateOpsBotAction(sessionId, role, profile, snapshot),
        "CrisisOfficer"         => CreateCrisisBotAction(sessionId, role, profile, snapshot, stabilizing),
        _                       => CreateCallBotAction(sessionId, role, profile, snapshot)
    };

    // ── CallBot: klasyfikuje i eskaluje zgłoszenia ────────────────────────────

    /// <summary>
    /// CallBot przyjmuje oczekujące incydenty i eskaluje je do Dyspozytora.
    /// W stylu agresywnym eskaluje natychmiast; konserwatywnym — tylko krytyczne.
    /// </summary>
    private static SessionActionDto? CreateCallBotAction(
        string sessionId, string role, BotProfileConfig profile, SessionSnapshotDto snapshot)
    {
        var pending = snapshot.Incidents
            .Where(i => string.Equals(i.Status, "pending", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (pending.Count == 0) return null;

        // Conservative bot: escalate only critical; others: escalate all
        var toEscalate = profile.Style == "conservative"
            ? pending.FirstOrDefault(i => string.Equals(i.Severity, "critical", StringComparison.OrdinalIgnoreCase))
              ?? pending.FirstOrDefault()
            : pending.OrderByDescending(i => SeverityRank(i.Severity)).FirstOrDefault();

        if (toEscalate is null) return null;

        return BuildAction(sessionId, role, "escalate",
            new { incidentId = toEscalate.IncidentId, category = toEscalate.Category, botProfileId = profile.Id });
    }

    // ── DispatchBot: przypisuje najlepszą jednostkę do incydentu ─────────────

    /// <summary>
    /// DispatchBot dobiera jednostkę do incydentu z uwzględnieniem kategorii zdarzenia.
    /// Preferuje jednostki tej samej kategorii (Fire→FireTruck, Medical→Ambulance, etc.).
    /// Gdy brak wolnych jednostek — eskaluje incydent.
    /// Gdy brak oczekujących incydentów a są już dyspozycje — kończy akcję (resolve).
    /// </summary>
    private static SessionActionDto? CreateDispatchBotAction(
        string sessionId, string role, BotProfileConfig profile, SessionSnapshotDto snapshot)
    {
        var pendingIncident = snapshot.Incidents
            .Where(i => string.Equals(i.Status, "pending", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(i.Status, "escalated", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i => SeverityRank(i.Severity))
            .FirstOrDefault();

        var availableUnits = snapshot.Units
            .Where(u => string.Equals(u.Status, "available", StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Jeśli jest oczekujący incydent ale brak wolnych jednostek — eskaluj
        if (pendingIncident is not null && availableUnits.Count == 0)
        {
            return BuildAction(sessionId, role, "escalate",
                new { incidentId = pendingIncident.IncidentId, botProfileId = profile.Id, reason = "no_units_available" });
        }

        // Gdy jest oczekujący incydent i dostępna jednostka — dyspozycja
        if (pendingIncident is not null && availableUnits.Count > 0)
        {
            var bestUnit = availableUnits
                .FirstOrDefault(u => MatchesCategory(u.UnitType, pendingIncident.Category))
                ?? availableUnits.First();

            return BuildAction(sessionId, role, "dispatch",
                new { incidentId = pendingIncident.IncidentId, unitId = bestUnit.UnitId, botProfileId = profile.Id });
        }

        // Gdy brak oczekujących — próba zamknięcia obsłużonego incydentu (resolve)
        var dispatchedIncident = snapshot.Incidents
            .FirstOrDefault(i => string.Equals(i.Status, "dispatched", StringComparison.OrdinalIgnoreCase));
        var dispatchedUnit = snapshot.Units
            .FirstOrDefault(u => string.Equals(u.Status, "dispatched", StringComparison.OrdinalIgnoreCase));

        if (dispatchedIncident is not null && dispatchedUnit is not null)
        {
            return BuildAction(sessionId, role, "resolve",
                new { incidentId = dispatchedIncident.IncidentId, unitId = dispatchedUnit.UnitId, botProfileId = profile.Id });
        }

        return null;
    }

    // ── OpsBot: koordynuje eskalowane incydenty ───────────────────────────────

    /// <summary>
    /// OpsBot monitoruje incydenty eskalowane i rozsyłane, pilnuje łańcuchów konsekwencji
    /// i pinguje inne role gdy zasoby są wyczerpane lub incydent trwa zbyt długo.
    /// </summary>
    private static SessionActionDto? CreateOpsBotAction(
        string sessionId, string role, BotProfileConfig profile, SessionSnapshotDto snapshot)
    {
        // Jeśli wiele krytycznych incydentów jednocześnie — koordynuj priorytety
        var criticalCount = snapshot.Incidents.Count(i =>
            string.Equals(i.Severity, "critical", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(i.Status, "resolved", StringComparison.OrdinalIgnoreCase));

        // Próg liczby incydentów krytycznych zależy od pasma riskTolerance profilu.
        if (criticalCount >= OpsCriticalThreshold(profile))
        {
            var topCritical = snapshot.Incidents
                .Where(i => string.Equals(i.Severity, "critical", StringComparison.OrdinalIgnoreCase))
                .First();
            return BuildAction(sessionId, role, "coordinate",
                new { incidentId = topCritical.IncidentId, criticalCount, botProfileId = profile.Id, signal = "multi_critical" });
        }

        // Koordynuj zdarzenia eskalowane
        var escalated = snapshot.Incidents
            .FirstOrDefault(i => string.Equals(i.Status, "escalated", StringComparison.OrdinalIgnoreCase));
        if (escalated is not null)
        {
            return BuildAction(sessionId, role, "coordinate",
                new { incidentId = escalated.IncidentId, botProfileId = profile.Id, signal = "escalation_ack" });
        }

        // Jeśli brak wolnych jednostek, sygnał o wyczerpaniu zasobów
        var availableCount = snapshot.Units.Count(u =>
            string.Equals(u.Status, "available", StringComparison.OrdinalIgnoreCase));
        if (availableCount == 0 && snapshot.Incidents.Any(i =>
            string.Equals(i.Status, "pending", StringComparison.OrdinalIgnoreCase)))
        {
            return BuildAction(sessionId, role, "coordinate",
                new { botProfileId = profile.Id, signal = "resource_exhausted" });
        }

        return null;
    }

    // ── CrisisBot: aktywuje procedury kryzysowe ───────────────────────────────

    /// <summary>
    /// CrisisBot aktywuje procedury specjalne przy masowych zdarzeniach lub blackout.
    /// Agresywny bot aktywuje procedury przy niższym progu; konserwatywny czeka na pewność.
    /// </summary>
    private static SessionActionDto? CreateCrisisBotAction(
        string sessionId, string role, BotProfileConfig profile, SessionSnapshotDto snapshot, bool stabilizing)
    {
        var criticalIncidents = snapshot.Incidents
            .Where(i => string.Equals(i.Severity, "critical", StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Próg aktywacji procedur kryzysowych zależy od stylu profilu i pasma riskTolerance.
        // W trybie stabilizacji próg rośnie o 1 — dyrektor nie dokłada eskalacji osłabionej sesji.
        var styleThreshold = profile.Style switch
        {
            "aggressive"   => 1,
            "balanced"     => 2,
            "conservative" => 3,
            _              => 2
        };
        var threshold = BandAdjustedCrisisThreshold(profile, styleThreshold, stabilizing);

        if (criticalIncidents.Count >= threshold)
        {
            var dominant = criticalIncidents
                .GroupBy(i => i.Category)
                .OrderByDescending(g => g.Count())
                .First();

            var procedureType = dominant.Key?.ToLowerInvariant() switch
            {
                "fire"    => "mass_fire_protocol",
                "medical" => "mass_casualty_protocol",
                "rescue"  => "search_rescue_protocol",
                _         => "general_crisis_protocol"
            };

            return BuildAction(sessionId, role, "crisis_activate",
                new { procedureType, criticalCount = criticalIncidents.Count, botProfileId = profile.Id });
        }

        // Monitoruj role obsadzone przez boty — jeśli 3+ ról to boty, podnieś alarm.
        // W trybie stabilizacji nie eskalujemy: crisis_activate podbiłby presję na osłabioną
        // sesję, więc dyrektor zapisuje koordynacyjny marker stabilizacji (audit trail).
        var botRoleCount = snapshot.Roles.Count(r => !r.HasHuman && r.HasBot);
        if (botRoleCount >= 3)
        {
            if (stabilizing)
            {
                return BuildAction(sessionId, role, "coordinate",
                    new
                    {
                        signal = "stabilization_hold",
                        botRoleCount,
                        offlineRoleCount = snapshot.Roles.Count(r => !r.HasHuman),
                        botProfileId = profile.Id
                    });
            }

            return BuildAction(sessionId, role, "crisis_activate",
                new { procedureType = "high_bot_backfill_alert", botRoleCount, botProfileId = profile.Id });
        }

        return null;
    }

    // ── Pomocniki ─────────────────────────────────────────────────────────────

    private static bool MatchesCategory(string unitType, string incidentCategory) =>
        (incidentCategory?.ToLowerInvariant(), unitType?.ToLowerInvariant()) switch
        {
            ("fire", "firetruck")   => true,
            ("medical", "ambulance") => true,
            ("police", "police")    => true,
            ("rescue", "rescueteam") => true,
            _ => false
        };

    private static int SeverityRank(string severity) => severity?.ToLowerInvariant() switch
    {
        "critical" => 4,
        "high"     => 3,
        "medium"   => 2,
        "low"      => 1,
        _          => 0
    };

    private static SessionActionDto BuildAction(string sessionId, string role, string actionType, object payload) =>
        new()
        {
            SessionId    = sessionId,
            ActorId      = $"bot:{role}",
            Role         = role,
            ActionType   = actionType,
            PayloadJson  = JsonSerializer.Serialize(payload),
            CorrelationId = Guid.NewGuid().ToString("N")
        };

    /// <summary>Wyciąga ludzki opis powodu akcji z JSONa payloadu.</summary>
    private string ExtractReason(SessionActionDto action)
    {
        try
        {
            var doc = JsonDocument.Parse(action.PayloadJson ?? "{}");
            if (doc.RootElement.TryGetProperty("signal", out var sig))
                return sig.GetString() ?? action.ActionType;
            if (doc.RootElement.TryGetProperty("reason", out var rsn))
                return rsn.GetString() ?? action.ActionType;
            if (doc.RootElement.TryGetProperty("procedureType", out var pt))
                return pt.GetString() ?? action.ActionType;
            if (doc.RootElement.TryGetProperty("incidentId", out var inc))
                return $"{action.ActionType}:{inc.GetString()}";
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "BotDirector: failed to parse bot payload for {ActionType} / {Role}", action.ActionType, action.Role);
        }
        return action.ActionType;
    }

    private sealed record BotProfilesJson(BotProfileConfig[] Profiles);
    private sealed record BotProfileConfig(string Id, string Style, int CooldownMs, double RiskTolerance);
}
