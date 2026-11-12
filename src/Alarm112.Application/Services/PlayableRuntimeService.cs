using System.Globalization;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Demo runtime dla klienta Stride. Identyfikatory wezlow nigdy nie sa wymyslane w tym
/// serwisie: geometrie i jej wezly daje ICityMapService, czyli data/content/city-map.v1.json
/// (docs/backend/12, docs/art/23). Brak kotwicy w mapie = encja nie wchodzi do payloadu.
/// </summary>
public sealed class PlayableRuntimeService : IPlayableRuntimeService
{
    private const int DemoSlotCount = 3;
    private const string ZoneNodePrefix = "zone.";
    private const string StationNodePrefix = "station.";
    private const string UnitStatusAvailable = "available";

    private static readonly DemoSlot[] DemoSlotCatalog =
    {
        new DemoSlot("inc.med.010", "medical", "incident.medical.010", "critical", "operator",
            "unit.ems.alpha", "EMS-A", "ambulance", UnitStatusAvailable, 35, 40, "clear", false, 1),
        new DemoSlot("inc.fire.011", "fire", "incident.fire.011", "high", "dispatcher",
            "unit.fire.bravo", "FIRE-B", "fire_engine", "busy", 60, 30, "delayed", true, 3),
        new DemoSlot("inc.pol.012", "police", "incident.pol.012", "medium", "operator",
            "unit.pol.delta", "POL-D", "patrol", UnitStatusAvailable, 40, 20, "clear", false, 1),
    };

    private readonly ICityMapService? _cityMap;

    public PlayableRuntimeService(ICityMapService? cityMap = null)
    {
        _cityMap = cityMap;
    }

    public async Task<PlayableRuntimeMapDto> GetPlayableRuntimeMapAsync(string? missionId, CancellationToken cancellationToken)
    {
        var resolvedMissionId = string.IsNullOrWhiteSpace(missionId) ? "mission.01.05" : missionId;
        var anchors = await ResolveAnchorsAsync(cancellationToken);
        var used = Math.Min(DemoSlotCatalog.Length, anchors.Count);
        var incidents = new ActiveIncidentDto[used];
        var units = new UnitRuntimeDto[used];
        var routes = new RouteOverlaySegmentDto[used];

        for (var index = 0; index < used; index++)
        {
            var slot = DemoSlotCatalog[index];
            var anchor = anchors[index];
            incidents[index] = new ActiveIncidentDto(
                slot.IncidentId, slot.IncidentType, slot.TitleKey, slot.Severity, anchor.ZoneNodeId,
                "queued", slot.RequiredRole, slot.UnitId, slot.EtaSeconds, slot.Pressure,
                false, Array.Empty<string>());
            units[index] = new UnitRuntimeDto(
                slot.UnitId, slot.CallSign, slot.UnitType, slot.UnitStatus, anchor.StationNodeId,
                0, slot.EtaSeconds, slot.UnitStatus == UnitStatusAvailable, false);
            routes[index] = new RouteOverlaySegmentDto(
                "route." + (index + 1).ToString("000", CultureInfo.InvariantCulture),
                anchor.StationNodeId, anchor.ZoneNodeId, slot.RouteStyle, slot.RouteCritical, slot.TrafficLevel);
        }

        var payload = new PlayableRuntimeMapDto(
            resolvedMissionId,
            used > 0 ? anchors[0].ZoneNodeId : string.Empty,
            57,
            incidents,
            units,
            routes);
        return payload;
    }

    /// <summary>
    /// Kotwice demo biera z geometrii mapy: polaczenie stacja -> strefa daje jednostke
    /// i incydent w jednym kroku, wiec trasa zawsze lezy na realnym luku mapy.
    /// </summary>
    private async Task<IReadOnlyList<RuntimeAnchor>> ResolveAnchorsAsync(CancellationToken cancellationToken)
    {
        if (_cityMap is null)
            return Array.Empty<RuntimeAnchor>();

        var map = await _cityMap.GetCityMapAsync(cancellationToken);
        var anchors = new List<RuntimeAnchor>();
        var anchoredStations = new HashSet<string>(StringComparer.Ordinal);

        foreach (var connection in map.Connections)
        {
            var isStationToZone = connection.FromNodeId.StartsWith(StationNodePrefix, StringComparison.Ordinal) &&
                connection.ToNodeId.StartsWith(ZoneNodePrefix, StringComparison.Ordinal);
            if (!isStationToZone || !anchoredStations.Add(connection.FromNodeId))
                continue;

            anchors.Add(new RuntimeAnchor(connection.FromNodeId, connection.ToNodeId));
            if (anchors.Count == DemoSlotCount)
                break;
        }

        if (anchors.Count > 0)
            return anchors;

        // MVP fallback: mapa bez polaczen stacja -> strefa; parujemy wezly po koleji.
        var stations = map.Nodes
            .Where(node => node.NodeId.StartsWith(StationNodePrefix, StringComparison.Ordinal))
            .ToList();
        var zones = map.Nodes
            .Where(node => node.NodeId.StartsWith(ZoneNodePrefix, StringComparison.Ordinal))
            .ToList();
        var pairs = Math.Min(stations.Count, zones.Count);
        for (var index = 0; index < pairs && anchors.Count < DemoSlotCount; index++)
            anchors.Add(new RuntimeAnchor(stations[index].NodeId, zones[index].NodeId));

        return anchors;
    }

    public Task<IReadOnlyList<ObjectiveStateTransitionDto>> GetObjectiveStateMachineAsync(string? missionId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ObjectiveStateTransitionDto> payload = new[]
        {
            new ObjectiveStateTransitionDto("obj.primary.01", "active", "progress", "dispatch.medical.success", 25),
            new ObjectiveStateTransitionDto("obj.primary.01", "progress", "completed", "incident.resolved", 75),
            new ObjectiveStateTransitionDto("obj.secondary.01", "active", "at_risk", "time.exceeded.critical", -20),
            new ObjectiveStateTransitionDto("obj.secondary.01", "at_risk", "failed", "chain_event.started", -80)
        };
        return Task.FromResult(payload);
    }

    public Task<DispatcherLoopDto> GetDispatcherLoopAsync(string? missionId, CancellationToken cancellationToken)
    {
        var resolvedMissionId = string.IsNullOrWhiteSpace(missionId) ? "mission.01.05" : missionId;
        var payload = new DispatcherLoopDto(
            resolvedMissionId,
            new[] { "assign", "reinforce", "reroute", "hold", "cancel" },
            new[]
            {
                new RuntimeDispatchOutcomeDto("inc.med.010", "dispatch.success.fast", 18, 6, "dispatch.success"),
                new RuntimeDispatchOutcomeDto("inc.fire.011", "dispatch.delayed", -6, -3, "dispatch.delayed"),
                new RuntimeDispatchOutcomeDto("inc.pol.012", "dispatch.standard", 4, 0, "dispatch.standard")
            },
            "assign");
        return Task.FromResult(payload);
    }

    public Task<CityStatusDto> GetCityPressureRuntimeAsync(string? missionId, CancellationToken cancellationToken)
    {
        var payload = new CityStatusDto(57, "critical", "traffic_heavy", "weather_rain", "media_spike", 5);
        return Task.FromResult(payload);
    }

    public Task<ReportProgressionDto> GetReportProgressionAsync(string? missionId, CancellationToken cancellationToken)
    {
        var resolvedMissionId = string.IsNullOrWhiteSpace(missionId) ? "mission.01.05" : missionId;
        var payload = new ReportProgressionDto(
            resolvedMissionId,
            "A",
            2,
            68,
            new[] { "reward.credit.01", "reward.badge.response", "reward.cosmetic.banner" },
            new[] { "continue", "retry", "back_home" });
        return Task.FromResult(payload);
    }

    private sealed record DemoSlot(
        string IncidentId,
        string IncidentType,
        string TitleKey,
        string Severity,
        string RequiredRole,
        string UnitId,
        string CallSign,
        string UnitType,
        string UnitStatus,
        int EtaSeconds,
        int Pressure,
        string RouteStyle,
        bool RouteCritical,
        int TrafficLevel);

    private sealed record RuntimeAnchor(string StationNodeId, string ZoneNodeId);
}
