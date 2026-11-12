using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Obsługuje runtime rundy: nakładki tras na mapie, live delta incydentów i stan jednostek w czasie rzeczywistym.
/// W vertical-slice zwraca dane statyczne; docelowo zasilany przez <see cref="ISessionStore"/> i system eventów.
/// </summary>
public sealed class RoundRuntimeService : IRoundRuntimeService
{
    private const int RoundTickSeconds = 3;

    // Demo (brak sesji) trzyma cisnienie spojne z dema CityStatusDto w PlayableRuntimeService (57).
    private const int DemoCityPressure = 57;

    // Demo pokazuje SLA najpilniejszego criticala spojne z dema OperationsBoardService (inc.medical.004).
    private const string DemoSlaIncidentId = "inc.medical.004";
    private const string DemoSlaSeverity = "critical";
    private const int DemoSlaSeconds = 75;
    private const int DemoSlaSecondsRemaining = 47;

    private readonly ISessionStore _sessionStore;
    private readonly ISharedActionCoordinator? _sharedActions;
    private readonly IContentBundleLoader? _configLoader;
    private CityPressureWeights? _resolvedWeights;
    private IncidentSlaRules? _resolvedSlaRules;
    private CityPressureBandThresholds? _resolvedBandThresholds;

    public RoundRuntimeService(ISessionStore sessionStore, ISharedActionCoordinator? sharedActions = null, IContentBundleLoader? configLoader = null)
    {
        _sessionStore = sessionStore;
        _sharedActions = sharedActions;
        _configLoader = configLoader;
    }

    /// <summary>Zwraca nakładkę trasy na mapę dla podanej jednostki jadącej do incydentu.</summary>
    /// <param name="sessionId">Identyfikator aktywnej sesji.</param>
    /// <param name="incidentId">Identyfikator incydentu docelowego.</param>
    /// <param name="unitId">Identyfikator jednostki w drodze.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>DTO z segmentami trasy, stylami wizualnymi i ostrzeżeniami nawigacyjnymi.</returns>
    public Task<RouteOverlayDto> GetRouteOverlayAsync(string sessionId, string incidentId, string unitId, CancellationToken cancellationToken)
    {
        var payload = new RouteOverlayDto(
            sessionId,
            incidentId,
            unitId,
            "heatmap.core.traffic-heavy",
            new[]
            {
                new RouteOverlaySegmentDto("seg.001", "station.fire.1", "cross.central.1", "overlay.style.normal", false, 2),
                new RouteOverlaySegmentDto("seg.002", "cross.central.1", "bridge.north", "overlay.style.warning", false, 4),
                new RouteOverlaySegmentDto("seg.003", "bridge.north", "zone.residential.north", "overlay.style.critical", true, 5)
            },
            new[] { "route.warning.traffic", "route.warning.narrow-access" });

        return Task.FromResult(payload);
    }

    /// <summary>Zwraca live delta incydentów dla aktywnej sesji (zmiany statusu, eskalacje, rozwiązania).</summary>
    /// <param name="sessionId">Identyfikator aktywnej sesji.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Kolekcja deltów incydentów posortowana chronologicznie.</returns>
    public Task<IReadOnlyCollection<IncidentDeltaDto>> GetLiveDeltasAsync(string sessionId, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<IncidentDeltaDto> payload = new[]
        {
            new IncidentDeltaDto("delta.001", "inc.fire.002", "delta.type.escalated", "critical", "active", -30, true, DateTimeOffset.UtcNow.AddSeconds(-8)),
            new IncidentDeltaDto("delta.002", "inc.medical.001", "delta.type.timeout-risk", "high", "active", -20, true, DateTimeOffset.UtcNow.AddSeconds(-6)),
            new IncidentDeltaDto("delta.003", "inc.medical.004", "delta.type.shared-action-needed", "critical", "awaiting-ack", -10, true, DateTimeOffset.UtcNow.AddSeconds(-4)),
            new IncidentDeltaDto("delta.004", "inc.medical.001", "delta.type.resolved", "normal", "resolved", 0, false, DateTimeOffset.UtcNow.AddSeconds(-1))
        };

        return Task.FromResult(payload);
    }

    /// <summary>Zwraca bieżący stan wszystkich jednostek w sesji (pozycja, status, cooldown, przypisanie bota).</summary>
    /// <param name="sessionId">Identyfikator aktywnej sesji.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Kolekcja DTO jednostek gotowa do renderowania na mapie i w HUD dyspozytora.</returns>
    public Task<IReadOnlyCollection<UnitRuntimeDto>> GetUnitsRuntimeAsync(string sessionId, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<UnitRuntimeDto> payload = new[]
        {
            new UnitRuntimeDto("unit.ambulance.01", "A-01", "medical", "returning", "zone.central", 35, 90, true, false),
            new UnitRuntimeDto("unit.ambulance.02", "A-02", "medical", "engaged", "zone.industrial.east", 120, 210, false, false),
            new UnitRuntimeDto("unit.fire.01", "F-01", "fire", "available", "station.fire.1", 0, 160, true, false),
            new UnitRuntimeDto("unit.police.01", "P-01", "police", "bot-assigned", "district.stadium", 20, 110, true, true)
        };

        return Task.FromResult(payload);
    }

    public async Task<RoundStateDto> GetRoundStateAsync(string sessionId, CancellationToken cancellationToken)
    {
        var snapshot = _sessionStore.TryGet(sessionId);
        if (snapshot is null)
        {
            return BuildDemoRoundState(sessionId);
        }

        int elapsed = Math.Max(0, (int)Math.Round((DateTimeOffset.UtcNow - snapshot.CreatedAt).TotalSeconds));
        int humanPlayers = snapshot.Roles.Count(slot => slot.HasHuman);
        int botPlayers = snapshot.Roles.Count(slot => slot.HasBot);
        int openIncidents = snapshot.Incidents.Count(IsOpenIncident);
        bool hasCritical = snapshot.Incidents.Any(incident => IsOpenIncident(incident) && IsCritical(incident.Severity));
        int sharedActionsPending = snapshot.Incidents.Count(incident => IsOpenIncident(incident) && IsCritical(incident.Severity));
        string alertState = hasCritical ? "alert.critical" : openIncidents > 0 ? "alert.warning" : "alert.loaded";
        string focusIncident = snapshot.Incidents.FirstOrDefault(IsOpenIncident)?.IncidentId ?? string.Empty;
        IReadOnlyCollection<RolePanelStateDto> panels = snapshot.Roles
            .Select(slot => new RolePanelStateDto(
                slot.Role,
                LayoutKeyFor(slot.Role),
                slot.HasHuman,
                slot.HasHuman || slot.HasBot,
                focusIncident,
                0,
                openIncidents,
                alertState))
            .ToList();

        int awaitingAck = _sharedActions is null
            ? 0
            : await _sharedActions.CountAwaitingAckAsync(sessionId, cancellationToken);

        // Cisnienie miasta liczy serwer (autorytet) - klient prezentuje i adaptuje audio, nie zglasza wlasnych progow.
        int cityPressure = CityPressurePolicy.Evaluate(snapshot, await ResolveWeightsAsync(cancellationToken));

        // Progi bandu ida z content bundle (data/content/city-pressure-runtime.v1.json), nie ze stalych w kodzie.
        CityPressureBandThresholds bandThresholds = await ResolveBandThresholdsAsync(cancellationToken);

        // SLA liczy serwer (autorytet IncidentSlaPolicy) - klient prezentuje w HUD i ma tylko rezerwe offline.
        var slaRules = await ResolveSlaRulesAsync(cancellationToken);
        var nowUtc = DateTimeOffset.UtcNow;

        // Trwale znaki naruszen SLA trafiaja do snapshotu sesji - raport koncowy ocenia te same fakty.
        snapshot = MarkSlaBreaches(snapshot, slaRules, nowUtc);

        var sla = IncidentSlaPolicy.Evaluate(snapshot.Incidents, slaRules, nowUtc);
        int slaBreaches = IncidentSlaPolicy.CountBreaches(snapshot.Incidents);

        var payload = new RoundStateDto(
            sessionId,
            sessionId,
            elapsed / RoundTickSeconds,
            elapsed,
            PhaseFor(snapshot.State),
            humanPlayers,
            botPlayers,
            openIncidents,
            sharedActionsPending,
            panels,
            awaitingAck,
            cityPressure,
            CityPressurePolicy.BandKey(cityPressure, bandThresholds),
            sla.IncidentId,
            sla.Severity,
            sla.SlaSeconds,
            sla.SecondsRemaining,
            sla.Overdue,
            slaBreaches);

        return payload;
    }

    // Zapisuje trwale znaki naruszen SLA w ISessionStore (docs/implementation/53), zeby raport koncowy
    // (SessionReportGrader) punktowal dokładnie te same naruszenia, ktore widzial gracz w HUDzie.
    private SessionSnapshotDto MarkSlaBreaches(SessionSnapshotDto snapshot, IncidentSlaRules rules, DateTimeOffset nowUtc)
    {
        int before = IncidentSlaPolicy.CountBreaches(snapshot.Incidents);
        var incidents = IncidentSlaPolicy.EvaluateMarks(snapshot.Incidents, rules, nowUtc);
        if (IncidentSlaPolicy.CountBreaches(incidents) == before)
        {
            return snapshot;
        }

        var updated = snapshot with { Incidents = incidents, LastUpdatedAt = nowUtc };
        _sessionStore.Save(updated);
        return updated;
    }

    // Wagi skladnikow cisnienia z data/config/city_pressure_rules.json (liveops); brak pliku = defaults MVP.
    private async Task<CityPressureWeights> ResolveWeightsAsync(CancellationToken cancellationToken)
    {
        var cached = _resolvedWeights;
        if (cached is not null)
            return cached;

        CityPressureWeights resolved = new CityPressureWeights();
        if (_configLoader is not null)
        {
            try
            {
                var rules = await _configLoader.LoadConfigAsync<CityPressureRulesFile>("city_pressure_rules.json", cancellationToken);
                if (rules?.CityPressure is not null)
                    resolved = rules.CityPressure;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Text.Json.JsonException)
            {
                // Brak lub uszkodzony config nie moze zatrzymac stanu rundy - zostaja defaulty MVP.
            }
        }

        var sanitized = resolved.Sanitize();
        _resolvedWeights = sanitized;
        return sanitized;
    }

    private sealed record CityPressureRulesFile(CityPressureWeights CityPressure);

    // Progi bandu HUDa z data/content/city-pressure-runtime.v1.json (content bundle); brak pliku = defaulty MVP.
    private async Task<CityPressureBandThresholds> ResolveBandThresholdsAsync(CancellationToken cancellationToken)
    {
        var cached = _resolvedBandThresholds;
        if (cached is not null)
            return cached;

        CityPressureBandThresholds resolved = new CityPressureBandThresholds();
        if (_configLoader is not null)
        {
            try
            {
                var content = await _configLoader.LoadContentAsync<CityPressureRuntimeFile>("city-pressure-runtime.v1.json", cancellationToken);
                resolved = CityPressureBandThresholds.FromBands(content?.Bands);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Text.Json.JsonException)
            {
                // Brak lub uszkodzony content nie moze zatrzymac stanu rundy - zostaja defaulty MVP.
            }
        }

        var sanitized = resolved.Sanitize();
        _resolvedBandThresholds = sanitized;
        return sanitized;
    }

    private sealed record CityPressureRuntimeFile(IReadOnlyList<CityPressureBandRow>? Bands);

    // Progi SLA z data/config/incident_sla_rules.json (liveops, format z docs/data/02); brak pliku = defaults MVP.
    private async Task<IncidentSlaRules> ResolveSlaRulesAsync(CancellationToken cancellationToken)
    {
        var cached = _resolvedSlaRules;
        if (cached is not null)
            return cached;

        IncidentSlaRules resolved = new IncidentSlaRules();
        if (_configLoader is not null)
        {
            try
            {
                var table = await _configLoader.LoadConfigAsync<IncidentSlaRulesFile>("incident_sla_rules.json", cancellationToken);
                resolved = IncidentSlaPolicy.FromRows(table?.SlaRules);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Text.Json.JsonException)
            {
                // Brak lub uszkodzona tabela nie moze zatrzymac stanu rundy - zostaja defaulty MVP.
            }
        }

        var sanitized = resolved.Sanitize();
        _resolvedSlaRules = sanitized;
        return sanitized;
    }

    private sealed record IncidentSlaRulesFile(IReadOnlyList<IncidentSlaRuleRow> SlaRules);

    // SharedActionsPending = liczba otwartych incydentow krytycznych (kazdy wymaga wspolnego potwierdzenia rol); zasada zgodna z OperationsBoardService.RequiresSharedAction.
    private static string PhaseFor(string state) => (state ?? string.Empty).ToLowerInvariant() switch
    {
        "countdown" => "round.phase.alert-window",
        "recovery" => "round.phase.resolve-window",
        "summary" => "round.phase.report",
        "archived" => "round.phase.report",
        "active" => "round.phase.dispatch-window",
        _ => "round.phase.alert-window"
    };

    private static string LayoutKeyFor(string role) => (role ?? string.Empty).ToLowerInvariant() switch
    {
        "role.operator" or "role.dispatcher" or "operator" or "dispatcher" => "split.panel.layout.operator-dispatcher",
        "role.coordinator" or "role.crisis-officer" or "coordinator" or "crisis-officer" => "split.panel.layout.coordinator-crisis",
        _ => "split.panel.layout.default"
    };

    private static bool IsOpenIncident(IncidentDto incident) => !StatusEquals(incident.Status, "resolved") && !StatusEquals(incident.Status, "failed");

    private static bool IsCritical(string severity) => string.Equals(severity, "critical", StringComparison.OrdinalIgnoreCase);

    private static bool StatusEquals(string status, string expected) => string.Equals(status, expected, StringComparison.OrdinalIgnoreCase);

    private static RoundStateDto BuildDemoRoundState(string sessionId)
    {
        IReadOnlyCollection<RolePanelStateDto> panels = new[]
        {
            new RolePanelStateDto("role.operator", "split.panel.layout.operator-dispatcher", true, true, "inc.medical.001", 2, 3, "alert.loaded"),
            new RolePanelStateDto("role.dispatcher", "split.panel.layout.operator-dispatcher", true, true, "inc.fire.002", 1, 4, "alert.warning"),
            new RolePanelStateDto("role.coordinator", "split.panel.layout.coordinator-crisis", false, true, "inc.medical.004", 1, 2, "alert.critical"),
            new RolePanelStateDto("role.crisis-officer", "split.panel.layout.coordinator-crisis", false, true, "inc.fire.002", 0, 1, "alert.loaded")
        };

        return new RoundStateDto(
            sessionId,
            "round.demo.001",
            12,
            44,
            "round.phase.dispatch-window",
            2,
            2,
            3,
            1,
            panels,
            0,
            DemoCityPressure,
            CityPressurePolicy.BandKey(DemoCityPressure),
            DemoSlaIncidentId,
            DemoSlaSeverity,
            DemoSlaSeconds,
            DemoSlaSecondsRemaining,
            false);
    }
}
