using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Serwis tablicy operacyjnej: aktywne incydenty, filtry mapy, podgląd tras, akcje współdzielone.
/// Metody sesji-specyficzne ciągną dane z <see cref="ISessionStore"/>.
/// </summary>
public sealed class OperationsBoardService : IOperationsBoardService
{
    private readonly ISessionStore _store;
    private readonly IDistributedCacheService _cache;
    private readonly ISharedActionCoordinator _sharedActions;
    private readonly IIncidentCategoryCatalog? _categories;

    public OperationsBoardService(
        ISessionStore store,
        IDistributedCacheService cache,
        ISharedActionCoordinator sharedActions,
        IIncidentCategoryCatalog? categories = null)
    {
        _store = store;
        _cache = cache;
        _sharedActions = sharedActions;
        _categories = categories;
    }

    public Task<ActiveIncidentBoardDto> GetActiveIncidentsAsync(string sessionId, CancellationToken cancellationToken)
    {
        var items = new[]
        {
            new ActiveIncidentDto("inc.medical.001", "incident.medical.chest-pain", "incident.medical.chest-pain.title", "high", "zone.central", "active", "role.dispatcher", "unit.ambulance.01", 180, 7, false, new [] { "medical", "high-priority" }),
            new ActiveIncidentDto("inc.fire.002", "incident.fire.apartment", "incident.fire.apartment.title", "critical", "zone.residential.north", "active", "role.coordinator", "unit.fire.01", 240, 9, true, new [] { "fire", "shared-action" }),
            new ActiveIncidentDto("inc.medical.004", "incident.medical.unconscious", "incident.medical.unconscious.title", "critical", "zone.industrial.east", "active", "role.dispatcher", "unit.ambulance.02", 300, 10, true, new [] { "medical", "industrial", "shared-action" })
        };

        return Task.FromResult(new ActiveIncidentBoardDto(sessionId, items.Length, items.Count(x => x.Severity == "critical"), items));
    }

    public Task<IReadOnlyCollection<MapFilterDto>> GetMapFiltersAsync(CancellationToken cancellationToken)
    {
        IReadOnlyCollection<MapFilterDto> filters = new[]
        {
            new MapFilterDto("filter.severity.critical", "filter.severity.critical", "severity", true, new[] { "critical" }),
            new MapFilterDto("filter.service.medical", "filter.service.medical", "service", true, new[] { "medical" }),
            new MapFilterDto("filter.service.fire", "filter.service.fire", "service", true, new[] { "fire" }),
            new MapFilterDto("filter.state.shared-required", "filter.state.shared-required", "state", false, new[] { "shared-action" })
        };

        return Task.FromResult(filters);
    }

    public Task<RoutePreviewDto> PreviewRouteAsync(string sessionId, RoutePreviewRequestDto request, CancellationToken cancellationToken)
    {
        var warningCodes = request.UnitId.Contains("fire", StringComparison.OrdinalIgnoreCase)
            ? new[] { "route.warning.traffic" }
            : Array.Empty<string>();

        var route = new RoutePreviewDto(
            Guid.NewGuid().ToString("N"),
            request.IncidentId,
            request.UnitId,
            warningCodes.Length > 0 ? 240 : 180,
            warningCodes.Length > 0 ? 4.8 : 3.2,
            new[] { "station.medical.1", "zone.central", "zone.residential.north" },
            warningCodes,
            warningCodes.Length > 0 ? "route.line.warning" : "route.line.normal");

        return Task.FromResult(route);
    }

    public Task<SharedActionAckDto> ResolveSharedActionAsync(string sessionId, SharedActionDto action, CancellationToken cancellationToken)
    {
        return _sharedActions.SubmitAsync(sessionId, action, cancellationToken);
    }

    public Task<SharedActionQueueDto> GetSharedActionQueueAsync(string sessionId, CancellationToken cancellationToken)
    {
        return _sharedActions.GetQueueAsync(sessionId, cancellationToken);
    }

    // ── V26: Operator intake state ────────────────────────────────────────────

    public async Task<OperatorIntakeStateDto> GetOperatorIntakeStateAsync(string? missionId, CancellationToken cancellationToken)
    {
        var resolved = string.IsNullOrWhiteSpace(missionId) ? "mission.01.showcase" : missionId;
        var rules = await ResolveCategoryRulesAsync(cancellationToken);

        var intakeRows = new[]
        {
            new OperatorIntakeCardDto(
                "inc.medical.001", "incident.medical.chest-pain.title",
                "medical", "active", "high",
                EscalationCountdownSeconds: 120,
                RequiresSharedAction: false, AssignedUnitId: "unit.ambulance.01"),

            new OperatorIntakeCardDto(
                "inc.fire.002", "incident.fire.apartment.title",
                "fire", "escalated", "critical",
                EscalationCountdownSeconds: 30,
                RequiresSharedAction: true, AssignedUnitId: "unit.fire.01"),

            new OperatorIntakeCardDto(
                "inc.police.003", "incident.police.disturbance.title",
                "police", "active", "medium",
                EscalationCountdownSeconds: null,
                RequiresSharedAction: false, AssignedUnitId: null),

            new OperatorIntakeCardDto(
                "inc.medical.004", "incident.medical.unconscious.title",
                "medical", "fail", "critical",
                EscalationCountdownSeconds: null,
                RequiresSharedAction: false, AssignedUnitId: null),
        };

        IReadOnlyList<OperatorIntakeCardDto> cards = intakeRows
            .Select(row =>
            {
                var entry = rules.Resolve(row.Category);
                return row with { Category = entry.Key, CategoryLabel = entry.Label };
            })
            .ToList();

        var overallState = cards.Any(c => c.CardState == "escalated") ? "escalated"
            : cards.Any(c => c.CardState == "fail") ? "fail"
            : cards.Any(c => c.CardState == "active") ? "active"
            : "empty";

        var dto = new OperatorIntakeStateDto(
            SessionId: "session.showcase.01",
            MissionId: resolved,
            OverallState: overallState,
            EmptyCount: cards.Count(c => c.CardState == "empty"),
            ActiveCount: cards.Count(c => c.CardState == "active"),
            EscalatedCount: cards.Count(c => c.CardState == "escalated"),
            FailCount: cards.Count(c => c.CardState == "fail"),
            MaxVisibleCards: 3,   // mobile portrait limit
            Cards: cards,
            CategoryOptions: IncidentCategoryPolicy.OptionsFor(rules, cards));

        return dto;
    }

    // ── V26: Dispatcher unit cooldowns ────────────────────────────────────────

    public Task<DispatcherUnitCooldownsDto> GetDispatcherUnitCooldownsAsync(string? missionId, CancellationToken cancellationToken)
    {
        var resolved = string.IsNullOrWhiteSpace(missionId) ? "mission.01.showcase" : missionId;

        IReadOnlyList<DispatcherUnitStatusDto> units = new[]
        {
            new DispatcherUnitStatusDto(
                "unit.ambulance.01", "Ambulans 01", "ambulance",
                Status: "on_route",
                CooldownRemainingSeconds: 0,
                EtaSeconds: 85,
                AssignedIncidentId: "inc.medical.001",
                BadgeWarningCode: null),

            new DispatcherUnitStatusDto(
                "unit.ambulance.02", "Ambulans 02", "ambulance",
                Status: "cooldown",
                CooldownRemainingSeconds: 45,
                EtaSeconds: null,
                AssignedIncidentId: null,
                BadgeWarningCode: "unit_fatigued"),

            new DispatcherUnitStatusDto(
                "unit.fire.01", "Wóz Strażacki 01", "fire",
                Status: "at_scene",
                CooldownRemainingSeconds: 0,
                EtaSeconds: 0,
                AssignedIncidentId: "inc.fire.002",
                BadgeWarningCode: null),

            new DispatcherUnitStatusDto(
                "unit.police.01", "Radiowóz 01", "police",
                Status: "available",
                CooldownRemainingSeconds: 0,
                EtaSeconds: null,
                AssignedIncidentId: null,
                BadgeWarningCode: null),

            new DispatcherUnitStatusDto(
                "unit.fire.02", "Wóz Strażacki 02", "fire",
                Status: "cooldown",
                CooldownRemainingSeconds: 20,
                EtaSeconds: null,
                AssignedIncidentId: null,
                BadgeWarningCode: "traffic_delay"),
        };

        return Task.FromResult(new DispatcherUnitCooldownsDto(
            SessionId: "session.showcase.01",
            MissionId: resolved,
            Units: units));
    }

    // ── V26: Session-based operator HUD ─────────────────────────────────────────

    /// <inheritdoc/>
    public async Task<OperatorIntakeStateDto> GetOperatorIntakeFromSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var session = _store.TryGet(sessionId);
        if (session is null)
        {
            return new OperatorIntakeStateDto(
                SessionId: sessionId, MissionId: "unknown",
                OverallState: "empty",
                EmptyCount: 0, ActiveCount: 0, EscalatedCount: 0, FailCount: 0,
                MaxVisibleCards: 3,
                Cards: Array.Empty<OperatorIntakeCardDto>(),
                CategoryOptions: Array.Empty<OperatorIntakeCategoryOptionDto>());
        }

        var rules = await ResolveCategoryRulesAsync(cancellationToken);
        var cards = session.Incidents.Select(inc =>
        {
            var cardState = inc.Status switch
            {
                "active" or "dispatched" => "active",
                "escalated"              => "escalated",
                "failed"                 => "fail",
                _                        => "empty"
            };
            var priority = inc.Severity switch
            {
                "critical" => "critical",
                "high"     => "high",
                "medium"   => "medium",
                _          => "low"
            };

            var entry = rules.Resolve(inc.Category);
            return new OperatorIntakeCardDto(
                IncidentId: inc.IncidentId,
                TitleKey: inc.Title,
                Category: entry.Key,
                CardState: cardState,
                Priority: priority,
                EscalationCountdownSeconds: cardState == "active" ? 120 : null,
                RequiresSharedAction: inc.Severity == "critical",
                AssignedUnitId: null,
                CategoryLabel: entry.Label);
        }).ToList();

        var overallState = cards.Any(c => c.CardState == "escalated") ? "escalated"
            : cards.Any(c => c.CardState == "fail")    ? "fail"
            : cards.Any(c => c.CardState == "active")  ? "active"
            : "empty";

        var dto = new OperatorIntakeStateDto(
            SessionId: sessionId,
            MissionId: session.SessionCode,
            OverallState: overallState,
            EmptyCount: cards.Count(c => c.CardState == "empty"),
            ActiveCount: cards.Count(c => c.CardState == "active"),
            EscalatedCount: cards.Count(c => c.CardState == "escalated"),
            FailCount: cards.Count(c => c.CardState == "fail"),
            MaxVisibleCards: 3,
            Cards: cards,
            CategoryOptions: IncidentCategoryPolicy.OptionsFor(rules, cards));

        return dto;
    }

    // ── V26: Operator intake category dictionary ──────────────────────────────

    /// <summary>Slownik kategorii dla migawki operatora; brak rejestrowanego katalogu = defaulty MVP.</summary>
    private async Task<IncidentCategoryRules> ResolveCategoryRulesAsync(CancellationToken cancellationToken)
        => _categories is null
            ? IncidentCategoryPolicy.Default()
            : await _categories.GetRulesAsync(cancellationToken);

    // ── V26: Session-based dispatcher HUD ────────────────────────────────────────

    /// <inheritdoc/>
    public async Task<DispatcherUnitCooldownsDto> GetDispatcherStatusFromSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var session = _store.TryGet(sessionId);
        if (session is null)
        {
            return new DispatcherUnitCooldownsDto(
                SessionId: sessionId, MissionId: "unknown",
                Units: Array.Empty<DispatcherUnitStatusDto>());
        }

        var unitStatuses = new List<DispatcherUnitStatusDto>();
        foreach (var unit in session.Units)
        {
            var cooldownKey = $"dispatch:cooldown:{sessionId}:{unit.UnitId}";
            var cooldownEntry = await _cache.GetAsync<DispatchCooldownEntry>(cooldownKey, cancellationToken);
            var cooldownRemaining = cooldownEntry is not null && cooldownEntry.ExpiresAt > DateTimeOffset.UtcNow
                ? (int)(cooldownEntry.ExpiresAt - DateTimeOffset.UtcNow).TotalSeconds
                : 0;

            var liveStatus = cooldownRemaining > 0 ? "cooldown" : unit.Status;

            unitStatuses.Add(new DispatcherUnitStatusDto(
                UnitId: unit.UnitId,
                DisplayName: unit.UnitId.Replace('.', ' '),
                UnitType: unit.UnitType,
                Status: liveStatus,
                CooldownRemainingSeconds: cooldownRemaining,
                EtaSeconds: liveStatus == "on_route" ? 120 : null,
                AssignedIncidentId: null,
                BadgeWarningCode: null));
        }

        return new DispatcherUnitCooldownsDto(
            SessionId: sessionId,
            MissionId: session.SessionCode,
            Units: unitStatuses);
    }

    /// <summary>Model pomocniczy do odczytu cooldownu z <see cref="IDistributedCacheService"/>.</summary>
    private sealed record DispatchCooldownEntry(DateTimeOffset ExpiresAt);

    // ── V26: Session-based coordinator HUD ───────────────────────────────────────

    /// <inheritdoc/>
    public Task<CoordinatorStatusDto> GetCoordinatorStatusFromSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var session = _store.TryGet(sessionId);
        if (session is null)
        {
            return Task.FromResult(new CoordinatorStatusDto(
                sessionId, 0, 0, 0, 0, false, "no_session",
                Array.Empty<EscalatedIncidentSummaryDto>(),
                Array.Empty<RolePresenceDto>()));
        }

        var escalated = session.Incidents
            .Where(i => string.Equals(i.Status, "escalated", StringComparison.OrdinalIgnoreCase))
            .Select(i =>
            {
                var assignedUnit = session.Units
                    .FirstOrDefault(u => !string.Equals(u.Status, "available", StringComparison.OrdinalIgnoreCase))
                    ?.UnitId;
                return new EscalatedIncidentSummaryDto(
                    i.IncidentId, i.Title, i.Category, i.Severity, i.Status, assignedUnit);
            })
            .ToList();

        var criticalCount = session.Incidents.Count(i =>
            string.Equals(i.Severity, "critical", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(i.Status, "resolved", StringComparison.OrdinalIgnoreCase));

        var availableUnits = session.Units.Count(u =>
            string.Equals(u.Status, "available", StringComparison.OrdinalIgnoreCase));

        var pendingCount = session.Incidents.Count(i =>
            string.Equals(i.Status, "pending", StringComparison.OrdinalIgnoreCase));

        var resourceExhausted = availableUnits == 0 && pendingCount > 0;

        var signal = criticalCount >= 2 ? "multi_critical"
            : escalated.Count > 0 ? "escalation_active"
            : resourceExhausted ? "resource_exhausted"
            : "normal";

        var rolePresence = session.Roles.Select(r =>
            new RolePresenceDto(r.Role, r.HasHuman, r.HasBot, r.OccupantId)).ToList();

        return Task.FromResult(new CoordinatorStatusDto(
            SessionId: sessionId,
            TotalIncidents: session.Incidents.Count,
            EscalatedCount: escalated.Count,
            CriticalCount: criticalCount,
            AvailableUnits: availableUnits,
            ResourceExhausted: resourceExhausted,
            CoordinatorSignal: signal,
            EscalatedIncidents: escalated,
            RolePresence: rolePresence));
    }

    // ── V26: Session-based crisis officer HUD ───────────────────────────────────

    /// <inheritdoc/>
    public Task<CrisisStatusDto> GetCrisisStatusFromSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var session = _store.TryGet(sessionId);
        if (session is null)
        {
            return Task.FromResult(new CrisisStatusDto(
                sessionId, "unknown", false, "none", 0, 0, false,
                Array.Empty<CriticalIncidentDto>(),
                Array.Empty<string>()));
        }

        var criticalIncidents = session.Incidents
            .Where(i => string.Equals(i.Severity, "critical", StringComparison.OrdinalIgnoreCase))
            .Select(i => new CriticalIncidentDto(
                i.IncidentId, i.Title, i.Category,
                i.Zone,
                i.Status,
                session.Units.FirstOrDefault(u =>
                    !string.Equals(u.Status, "available", StringComparison.OrdinalIgnoreCase))?.UnitId))
            .ToList();

        var botBackfillCount = session.Roles.Count(r => !r.HasHuman && r.HasBot);
        var highBotBackfill  = botBackfillCount >= 3;

        var crisisLevel = criticalIncidents.Count >= 3 ? "critical"
            : criticalIncidents.Count >= 2 ? "high"
            : criticalIncidents.Count >= 1 ? "medium"
            : "normal";

        var crisisProtocolActive = crisisLevel is "critical" or "high";

        var dominantCategory = criticalIncidents
            .GroupBy(i => i.Category)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault()?.Key ?? "general";

        var activeProtocol = crisisProtocolActive
            ? dominantCategory.ToLowerInvariant() switch
            {
                "fire"    => "mass_fire_protocol",
                "medical" => "mass_casualty_protocol",
                "rescue"  => "search_rescue_protocol",
                _         => "general_crisis_protocol"
            }
            : "none";

        var activeProcedures = new List<string>();
        if (crisisProtocolActive) activeProcedures.Add(activeProtocol);
        if (highBotBackfill) activeProcedures.Add("high_bot_backfill_alert");

        return Task.FromResult(new CrisisStatusDto(
            SessionId: sessionId,
            CrisisLevel: crisisLevel,
            CrisisProtocolActive: crisisProtocolActive,
            ActiveProtocolType: activeProtocol,
            CriticalIncidentCount: criticalIncidents.Count,
            BotBackfillCount: botBackfillCount,
            HighBotBackfill: highBotBackfill,
            CriticalIncidents: criticalIncidents,
            ActiveProcedures: activeProcedures));
    }
}
