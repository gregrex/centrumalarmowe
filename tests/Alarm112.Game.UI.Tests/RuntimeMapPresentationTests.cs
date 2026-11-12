// Tests for the runtime map presentation: city map geometry is the only source of pin positions (docs/ui/20, docs/gameplay/29).
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

public class RuntimeMapPresentationTests
{
    private const string ZoneCentral = "zone.central";
    private const string ZoneNorth = "zone.residential.north";
    private const string StationFire = "station.fire.1";

    [Fact]
    public void Markers_ProjectOnlyNodesPresentInTheCityMap()
    {
        var view = new RuntimeMapPresentation();
        view.SetGeometry(Map());
        view.SetRuntime(Runtime(
            ZoneCentral,
            new[] { Incident("inc.med.010", "medical", "critical", ZoneCentral, "queued"),
                    Incident("inc.ghost.013", "police", "high", "zone.center", "assigned") },
            Array.Empty<UnitRuntimeDto>(),
            Array.Empty<RouteOverlaySegmentDto>()));

        Assert.Single(view.Markers);
        Assert.Equal(RuntimeMapPresentation.MarkerIncident, view.Markers[0].MarkerKind);
        Assert.Equal("inc.med.010", view.Markers[0].EntityId);
        Assert.Equal(ZoneCentral, view.Markers[0].NodeId);
        Assert.Equal(0.5d, view.Markers[0].X);
        Assert.Equal(0.36d, view.Markers[0].Y);
        Assert.Equal(new[] { "inc.ghost.013" }, view.UnresolvedEntityIds);
    }

    [Fact]
    public void Routes_WithUnknownEnd_DropAndTrackTheSegment()
    {
        var view = new RuntimeMapPresentation();
        view.SetGeometry(Map());
        view.SetRuntime(Runtime(
            ZoneCentral,
            Array.Empty<ActiveIncidentDto>(),
            Array.Empty<UnitRuntimeDto>(),
            new[]
            {
                new RouteOverlaySegmentDto("route.001", StationFire, ZoneCentral, "delayed", true, 3),
                new RouteOverlaySegmentDto("route.002", StationFire, "zone.mall", "clear", false, 0)
            }));

        Assert.Single(view.Routes);
        Assert.Equal("route.001", view.Routes[0].SegmentId);
        Assert.Equal("OPONIONA", view.Routes[0].StyleLabel);
        Assert.True(view.Routes[0].IsCritical);
        Assert.Equal(0.67d, view.Routes[0].FromX);
        Assert.Equal(0.56d, view.Routes[0].FromY);
        Assert.Equal(new[] { "route.002" }, view.UnresolvedEntityIds);
    }

    [Fact]
    public void SetRuntime_WithoutGeometry_EmitsNoEntitiesAndInventsNoPositions()
    {
        var view = new RuntimeMapPresentation();
        view.SetRuntime(Runtime(
            ZoneCentral,
            new[] { Incident("inc.med.010", "medical", "critical", ZoneCentral, "queued") },
            new[] { Unit("unit.fire.bravo", "FIRE-B", "fire_engine", "busy", StationFire, false) },
            new[] { new RouteOverlaySegmentDto("route.001", StationFire, ZoneCentral, "clear", false, 1) }));

        Assert.True(view.HasRuntime);
        Assert.False(view.HasGeometry);
        Assert.Empty(view.Markers);
        Assert.Empty(view.Routes);
        Assert.Equal(new[] { "inc.med.010", "unit.fire.bravo", "route.001" }, view.UnresolvedEntityIds);
    }

    [Fact]
    public void SetRuntime_Null_ClearsEntitiesButKeepsGeometry()
    {
        var view = new RuntimeMapPresentation();
        view.SetGeometry(Map());
        view.SetRuntime(Runtime(
            ZoneCentral,
            new[] { Incident("inc.med.010", "medical", "high", ZoneCentral, "queued") },
            Array.Empty<UnitRuntimeDto>(),
            Array.Empty<RouteOverlaySegmentDto>()));
        Assert.Single(view.Markers);

        view.SetRuntime(null);

        Assert.False(view.HasRuntime);
        Assert.True(view.HasGeometry);
        Assert.Empty(view.Markers);
        Assert.Empty(view.Routes);
        Assert.Empty(view.UnresolvedEntityIds);
        Assert.True(view.TryGetNode(ZoneCentral, out _, out _));
    }

    [Fact]
    public void SetOrder_GeometryArrivingAfterRuntime_StillProjectsEveryEntity()
    {
        var view = new RuntimeMapPresentation();
        view.SetRuntime(Runtime(
            ZoneNorth,
            new[] { Incident("inc.pol.012", "police", "medium", ZoneNorth, "on_scene") },
            new[] { Unit("unit.pol.delta", "POL-D", "patrol", "available", StationFire, false) },
            new[] { new RouteOverlaySegmentDto("route.003", StationFire, ZoneNorth, "reroute", false, 2) }));
        Assert.Empty(view.Markers);

        view.SetGeometry(Map());

        Assert.Equal(2, view.Markers.Count);
        Assert.Single(view.Routes);
        Assert.Empty(view.UnresolvedEntityIds);
        Assert.Equal(ZoneNorth, view.CurrentZoneId);
        Assert.True(view.CurrentZoneIsResolved);
    }

    [Fact]
    public void SetGeometry_ReplaceDropsStaleNodes()
    {
        var view = new RuntimeMapPresentation();
        view.SetGeometry(Map());
        view.SetGeometry(new CityMapDto("city.nowogrod", "map.v1.quickplay",
            new[] { new CityNodeDto(ZoneCentral, "zone.label.central", "zone", 0.5d, 0.36d) },
            Array.Empty<CityConnectionDto>()));
        view.SetRuntime(Runtime(
            ZoneCentral,
            Array.Empty<ActiveIncidentDto>(),
            new[] { Unit("unit.fire.bravo", "FIRE-B", "fire_engine", "busy", StationFire, false) },
            Array.Empty<RouteOverlaySegmentDto>()));

        Assert.Empty(view.Markers);
        Assert.Equal(new[] { "unit.fire.bravo" }, view.UnresolvedEntityIds);
        Assert.True(view.CurrentZoneIsResolved);
    }

    [Fact]
    public void CurrentZone_UnknownZoneId_IsReportedButNotInvented()
    {
        var view = new RuntimeMapPresentation();
        view.SetGeometry(Map());
        view.SetRuntime(Runtime("zone.center", Array.Empty<ActiveIncidentDto>(),
            Array.Empty<UnitRuntimeDto>(), Array.Empty<RouteOverlaySegmentDto>()));

        Assert.Equal("zone.center", view.CurrentZoneId);
        Assert.False(view.CurrentZoneIsResolved);
    }

    [Fact]
    public void TryProject_ScalesNodeCoordinatesIntoThePanel()
    {
        var view = new RuntimeMapPresentation();
        view.SetGeometry(Map());

        Assert.True(view.TryProject(ZoneCentral, 100f, 200f, 400f, 800f, out var x, out var y));
        Assert.Equal(300d, (double)x, 3);
        Assert.Equal(488d, (double)y, 3);

        Assert.False(view.TryProject("zone.center", 100f, 200f, 400f, 800f, out var missingX, out var missingY));
        Assert.Equal(0f, missingX);
        Assert.Equal(0f, missingY);
        Assert.False(view.TryProject(null, 100f, 200f, 400f, 800f, out _, out _));
    }

    [Fact]
    public void BotBackfilledUnit_CriticalPinWithAiBadge()
    {
        var view = new RuntimeMapPresentation();
        view.SetGeometry(Map());
        view.SetRuntime(Runtime(ZoneCentral, Array.Empty<ActiveIncidentDto>(),
            new[] { Unit("unit.pol.delta", "POL-D", "patrol", "en_route", ZoneCentral, true) },
            Array.Empty<RouteOverlaySegmentDto>()));

        var marker = Assert.Single(view.Markers);
        Assert.Equal(RuntimeMapPresentation.MarkerUnit, marker.MarkerKind);
        Assert.Equal("POL-D", marker.Label);
        Assert.Equal("W DRODZE \u2022 AI", marker.StateLabel);
        Assert.True(marker.IsCritical);
    }

    [Fact]
    public void Labels_KnownWireKeys_MapToPolishQualifiers()
    {
        Assert.Equal("POZAR", RuntimeMapPresentation.IncidentLabel("fire"));
        Assert.Equal("MEDYCZNE", RuntimeMapPresentation.IncidentLabel("medical"));
        Assert.Equal("KRYTYCZNE", RuntimeMapPresentation.SeverityLabel("critical"));
        Assert.Equal("SREDNIE", RuntimeMapPresentation.SeverityLabel("medium"));
        Assert.Equal("W KOLEJCE", RuntimeMapPresentation.IncidentStatusLabel("queued"));
        Assert.Equal("NA MIEJSCU", RuntimeMapPresentation.IncidentStatusLabel("on_scene"));
        Assert.Equal("DOSTEPNA", RuntimeMapPresentation.UnitStatusLabel("available"));
        Assert.Equal("ODDECINKOWANA", RuntimeMapPresentation.UnitStatusLabel("cooldown"));
        Assert.Equal("PRZEJEZDNA", RuntimeMapPresentation.RouteStyleLabel("clear"));
        Assert.Equal("ZABLOKOWANA", RuntimeMapPresentation.RouteStyleLabel("blocked"));
        Assert.True(RuntimeMapPresentation.SeverityIsCritical("Critical"));
        Assert.False(RuntimeMapPresentation.SeverityIsCritical("high"));
    }

    [Fact]
    public void Labels_UnknownKeys_UppercaseTheWireValueWithoutDiacritics()
    {
        Assert.Equal("ZGLOSZENIE", RuntimeMapPresentation.IncidentLabel(null));
        Assert.Equal("HAZMAT", RuntimeMapPresentation.IncidentLabel("hazmat"));
        Assert.Equal("INNE_ZDARZENIE", RuntimeMapPresentation.IncidentLabel(" inne.zdarzenie "));
        Assert.Equal("PRIORYTET", RuntimeMapPresentation.SeverityLabel(""));
        Assert.Equal("MIASTO_CENTRUM", RuntimeMapPresentation.RouteStyleLabel("miasto.centrum"));
        Assert.Equal("TASK_FORCE", RuntimeMapPresentation.UnitStatusLabel("task-force"));
    }

    private static CityMapDto Map() => new(
        "city.nowogrod",
        "map.v1.quickplay",
        new[]
        {
            new CityNodeDto(ZoneCentral, "zone.label.central", "zone", 0.5d, 0.36d),
            new CityNodeDto(ZoneNorth, "zone.label.residential_north", "zone", 0.32d, 0.18d),
            new CityNodeDto(StationFire, "station.label.fire_1", "station", 0.67d, 0.56d)
        },
        new[]
        {
            new CityConnectionDto("c2", StationFire, ZoneCentral, "road")
        });

    private static PlayableRuntimeMapDto Runtime(
        string currentZoneId,
        IReadOnlyList<ActiveIncidentDto> incidents,
        IReadOnlyList<UnitRuntimeDto> units,
        IReadOnlyList<RouteOverlaySegmentDto> routes) =>
        new("mission.01.05", currentZoneId, 42, incidents, units, routes);

    private static ActiveIncidentDto Incident(
        string incidentId,
        string incidentType,
        string severity,
        string nodeId,
        string status) =>
        new(incidentId, incidentType, "incident.title." + incidentType, severity, nodeId, status,
            "CallOperator", "unit.fire.bravo", 40, 30, false, Array.Empty<string>());

    private static UnitRuntimeDto Unit(
        string unitId,
        string callSign,
        string unitType,
        string status,
        string nodeId,
        bool botBackfilled) =>
        new(unitId, callSign, unitType, status, nodeId, 0, 30, status == "available", botBackfilled);
}
