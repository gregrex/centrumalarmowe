using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

public sealed class RoundRuntimeServiceTests
{
    [Fact]
    public async Task GetRoundStateAsync_ComputesPhaseAndCounters_FromActiveSession()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.001",
            "LIVE-01",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a"),
                new RoleSlotDto("role.dispatcher", true, false, "player.b"),
                new RoleSlotDto("role.coordinator", false, true, "bot.c"),
                new RoleSlotDto("role.crisis-officer", false, true, "bot.d")
            },
            new[]
            {
                new IncidentDto("inc.fire.001", "Halon fire", "fire", "critical", "zone.central", "active"),
                new IncidentDto("inc.medical.001", "Injury", "medical", "high", "zone.north", "dispatched"),
                new IncidentDto("inc.medical.002", "Resolved call", "medical", "normal", "zone.east", "resolved")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var service = new RoundRuntimeService(store);
        var state = await service.GetRoundStateAsync("session.live.001", CancellationToken.None);

        Assert.Equal("round.phase.dispatch-window", state.Phase);
        Assert.Equal(2, state.OpenIncidents);
        Assert.Equal(2, state.ActiveHumanPlayers);
        Assert.Equal(2, state.ActiveBotPlayers);
        Assert.Equal(4, state.RolePanels.Count);
        Assert.All(state.RolePanels, panel => Assert.Equal("alert.critical", panel.AlertState));
        Assert.All(state.RolePanels, panel => Assert.Equal(2, panel.PrimaryCounter));
        Assert.Equal(1, state.SharedActionsPending);
    }

    [Fact]
    public async Task GetRoundStateAsync_NoOpenIncidents_ReportsLoadedAlert()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.002",
            "LIVE-02",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "normal", "zone.central", "resolved"),
                new IncidentDto("inc.b", "B", "medical", "normal", "zone.north", "failed")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var service = new RoundRuntimeService(store);
        var state = await service.GetRoundStateAsync("session.live.002", CancellationToken.None);

        Assert.Equal(0, state.OpenIncidents);
        Assert.All(state.RolePanels, panel => Assert.Equal("alert.loaded", panel.AlertState));
        Assert.All(state.RolePanels, panel => Assert.Equal(string.Empty, panel.FocusIncidentId));
    }

    [Fact]
    public async Task GetRoundStateAsync_MapsRecoveryState_ToResolveWindowPhase()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.003",
            "LIVE-03",
            "Recovery",
            new[]
            {
                new RoleSlotDto("role.dispatcher", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "medical", "high", "zone.central", "active")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var service = new RoundRuntimeService(store);
        var state = await service.GetRoundStateAsync("session.live.003", CancellationToken.None);

        Assert.Equal("round.phase.resolve-window", state.Phase);
    }

    [Fact]
    public async Task GetRoundStateAsync_FallsBackToDemoPayload_WhenSessionMissing()
    {
        var store = new InMemorySessionStore();
        var service = new RoundRuntimeService(store);

        var state = await service.GetRoundStateAsync("session.unknown", CancellationToken.None);

        Assert.Equal("round.demo.001", state.RoundId);
        Assert.Equal("round.phase.dispatch-window", state.Phase);
        Assert.Equal(4, state.RolePanels.Count);
    }

    [Fact]
    public async Task GetRoundStateAsync_CountsPendingSharedActions_FromOpenCriticalIncidents()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.004",
            "LIVE-04",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a"),
                new RoleSlotDto("role.coordinator", false, true, "bot.c")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "active"),
                new IncidentDto("inc.b", "B", "medical", "critical", "zone.north", "dispatched"),
                new IncidentDto("inc.c", "C", "medical", "high", "zone.east", "active"),
                new IncidentDto("inc.d", "D", "fire", "critical", "zone.west", "resolved")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var service = new RoundRuntimeService(store);
        var state = await service.GetRoundStateAsync("session.live.004", CancellationToken.None);

        Assert.Equal(3, state.OpenIncidents);
        Assert.Equal(2, state.SharedActionsPending);
    }


    [Fact]
    public async Task GetRoundStateAsync_FillsAwaitingAckCounter_FromCoordinatorQueue()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.005",
            "LIVE-05",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            Array.Empty<IncidentDto>(),
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var coordinator = new SharedActionCoordinator(TimeProvider.System, new InMemoryConnectionRegistry(), store, new InMemorySharedActionStateStore());
        await coordinator.SubmitAsync("session.live.005", new SharedActionDto(
            "sa-live-005", "inc.a", "shared.escalate.major-incident", "CallOperator",
            new[] { "CallOperator", "Dispatcher" }, 20, false), CancellationToken.None);

        var service = new RoundRuntimeService(store, coordinator);
        var state = await service.GetRoundStateAsync("session.live.005", CancellationToken.None);

        Assert.Equal(1, state.SharedActionsAwaitingAck);
        Assert.Equal(0, state.SharedActionsPending);

        var withoutCoordinator = new RoundRuntimeService(store);
        var fallback = await withoutCoordinator.GetRoundStateAsync("session.live.005", CancellationToken.None);
        Assert.Equal(0, fallback.SharedActionsAwaitingAck);
    }

    [Fact]
    public async Task GetRoundStateAsync_ReportsCityPressure_AndBand_FromOpenIncidents()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.006",
            "LIVE-06",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "active"),
                new IncidentDto("inc.b", "B", "medical", "high", "zone.north", "dispatched"),
                new IncidentDto("inc.c", "C", "medical", "normal", "zone.east", "resolved")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var service = new RoundRuntimeService(store);
        var state = await service.GetRoundStateAsync("session.live.006", CancellationToken.None);

        Assert.Equal(25, state.CityPressure);
        Assert.Equal("pressure.elevated", state.CityPressureBand);
    }

    [Fact]
    public async Task GetRoundStateAsync_QuietCity_ReportsZeroStablePressure()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.007",
            "LIVE-07",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "resolved"),
                new IncidentDto("inc.b", "B", "medical", "normal", "zone.north", "failed")
            },
            new[]
            {
                new DispatchUnitDto("unit.a", "ambulance", "available", "zone.north")
            },
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var service = new RoundRuntimeService(store);
        var state = await service.GetRoundStateAsync("session.live.007", CancellationToken.None);

        Assert.Equal(0, state.CityPressure);
        Assert.Equal("pressure.stable", state.CityPressureBand);
    }

    [Fact]
    public async Task GetRoundStateAsync_BusyFleet_RaisesPressure_AboveAvailableFleet()
    {
        var store = new InMemorySessionStore();
        var busy = new SessionSnapshotDto(
            "session.live.008",
            "LIVE-08",
            "Active",
            new[]
            {
                new RoleSlotDto("role.dispatcher", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "active")
            },
            new[]
            {
                new DispatchUnitDto("unit.a", "fire-engine", "engaged", "zone.central"),
                new DispatchUnitDto("unit.b", "ambulance", "returning", "zone.north")
            },
            Array.Empty<HudAlertDto>());
        var free = new SessionSnapshotDto(
            "session.live.009",
            "LIVE-09",
            "Active",
            new[]
            {
                new RoleSlotDto("role.dispatcher", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "active")
            },
            new[]
            {
                new DispatchUnitDto("unit.a", "fire-engine", "available", "zone.central"),
                new DispatchUnitDto("unit.b", "ambulance", "available", "zone.north")
            },
            Array.Empty<HudAlertDto>());
        store.Save(busy);
        store.Save(free);

        var service = new RoundRuntimeService(store);
        var busyState = await service.GetRoundStateAsync("session.live.008", CancellationToken.None);
        var freeState = await service.GetRoundStateAsync("session.live.009", CancellationToken.None);

        Assert.Equal(37, busyState.CityPressure);
        Assert.Equal("pressure.elevated", busyState.CityPressureBand);
        Assert.Equal(15, freeState.CityPressure);
        Assert.Equal("pressure.stable", freeState.CityPressureBand);
    }

    [Fact]
    public async Task GetRoundStateAsync_DemoPayload_ReportsSeededCityPressure()
    {
        var store = new InMemorySessionStore();
        var service = new RoundRuntimeService(store);

        var state = await service.GetRoundStateAsync("session.unknown", CancellationToken.None);

        Assert.Equal("round.demo.001", state.RoundId);
        Assert.Equal(57, state.CityPressure);
        Assert.Equal("pressure.critical", state.CityPressureBand);
    }

    [Fact]
    public async Task GetRoundStateAsync_UsesCityPressureWeights_FromConfigBundle()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.010",
            "LIVE-10",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "active"),
                new IncidentDto("inc.b", "B", "medical", "high", "zone.north", "dispatched")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var loader = new JsonContentBundleLoader(Path.Combine(FindSolutionRoot(), "data"));
        var service = new RoundRuntimeService(store, null, loader);
        var state = await service.GetRoundStateAsync("session.live.010", CancellationToken.None);

        Assert.Equal(25, state.CityPressure);
        Assert.Equal("pressure.elevated", state.CityPressureBand);
    }

    [Fact]
    public async Task GetRoundStateAsync_MissingConfig_FallsBackToCodeWeights()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.011",
            "LIVE-11",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "active"),
                new IncidentDto("inc.b", "B", "medical", "high", "zone.north", "dispatched")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var missing = Path.Combine(Path.GetTempPath(), "alarm112-missing-config-", Guid.NewGuid().ToString("n"));
        var loader = new JsonContentBundleLoader(missing);
        var service = new RoundRuntimeService(store, null, loader);
        var state = await service.GetRoundStateAsync("session.live.011", CancellationToken.None);

        Assert.Equal(25, state.CityPressure);
        Assert.Equal("pressure.elevated", state.CityPressureBand);
    }

    [Fact]
    public async Task GetRoundStateAsync_TakesBandThresholdsFromContentBundle()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.021",
            "LIVE-21",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.a", "A", "fire", "critical", "zone.central", "active"),
                new IncidentDto("inc.b", "B", "medical", "high", "zone.north", "dispatched")
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        // Ten sam cisnienie 25: defaulty 25/50/80 daja elevated, a content z progami 10/20/30 musi dac critical.
        var root = Path.Combine(Path.GetTempPath(), "alarm112-band-content-", Guid.NewGuid().ToString("n"));
        var contentDir = Path.Combine(root, "content");
        Directory.CreateDirectory(contentDir);
        File.WriteAllText(
            Path.Combine(contentDir, "city-pressure-runtime.v1.json"),
            "{\"bands\":[{\"id\":\"stable\",\"min\":0,\"max\":9},{\"id\":\"elevated\",\"min\":10,\"max\":19},{\"id\":\"critical\",\"min\":20,\"max\":29},{\"id\":\"collapse_risk\",\"min\":30,\"max\":100}]}");

        try
        {
            var loader = new JsonContentBundleLoader(root);
            var service = new RoundRuntimeService(store, null, loader);
            var state = await service.GetRoundStateAsync("session.live.021", CancellationToken.None);

            Assert.Equal(25, state.CityPressure);
            Assert.Equal("pressure.critical", state.CityPressureBand);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task GetRoundStateAsync_CountsDownSla_OfMostUrgentOpenIncident()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.012",
            "LIVE-12",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.old", "Old", "medical", "high", "zone.north", "active", DateTimeOffset.UtcNow.AddSeconds(-120)),
                new IncidentDto("inc.hot", "Hot", "fire", "critical", "zone.central", "active", DateTimeOffset.UtcNow.AddSeconds(-30)),
                new IncidentDto("inc.done", "Done", "fire", "critical", "zone.west", "resolved", DateTimeOffset.UtcNow.AddSeconds(-400))
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var state = await new RoundRuntimeService(store).GetRoundStateAsync("session.live.012", CancellationToken.None);

        Assert.Equal("inc.hot", state.SlaIncidentId);
        Assert.Equal("critical", state.SlaSeverity);
        Assert.Equal(75, state.SlaSeconds);
        Assert.NotNull(state.SlaSecondsRemaining);
        Assert.InRange(state.SlaSecondsRemaining.GetValueOrDefault(), 44, 45);
        Assert.False(state.SlaOverdue);
    }

    [Fact]
    public async Task GetRoundStateAsync_SlaAfterThreshold_FlagsOverdue()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.013",
            "LIVE-13",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.late", "Late", "police", "critical", "zone.central", "active", DateTimeOffset.UtcNow.AddSeconds(-200))
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var state = await new RoundRuntimeService(store).GetRoundStateAsync("session.live.013", CancellationToken.None);

        Assert.Equal("inc.late", state.SlaIncidentId);
        Assert.NotNull(state.SlaSecondsRemaining);
        Assert.InRange(state.SlaSecondsRemaining.GetValueOrDefault(), -126, -125);
        Assert.True(state.SlaOverdue);
    }

    [Fact]
    public async Task GetRoundStateAsync_NoOpenIncidents_LeavesSlaEmpty()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.014",
            "LIVE-14",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.done", "Done", "fire", "critical", "zone.west", "resolved", DateTimeOffset.UtcNow.AddSeconds(-400)),
                new IncidentDto("inc.lost", "Lost", "medical", "high", "zone.north", "failed", DateTimeOffset.UtcNow.AddSeconds(-90))
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var state = await new RoundRuntimeService(store).GetRoundStateAsync("session.live.014", CancellationToken.None);

        Assert.Null(state.SlaIncidentId);
        Assert.Null(state.SlaSecondsRemaining);
        Assert.False(state.SlaOverdue);
    }
    [Fact]
    public async Task GetRoundStateAsync_PastSla_MarksBreachAndPersistsIt()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.015",
            "LIVE-15",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.breach", "Breach", "medical", "critical", "zone.central", "active", DateTimeOffset.UtcNow.AddSeconds(-200))
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var service = new RoundRuntimeService(store);
        var first = await service.GetRoundStateAsync("session.live.015", CancellationToken.None);
        var second = await service.GetRoundStateAsync("session.live.015", CancellationToken.None);
        var stored = store.TryGet("session.live.015")!;

        Assert.Equal(1, first.SlaBreaches);
        Assert.Equal(1, second.SlaBreaches);
        Assert.NotNull(stored.Incidents.Single().SlaBreachedAtUtc);
    }

    [Fact]
    public async Task GetRoundStateAsync_WithinSla_KeepsBreachesAtZero()
    {
        var store = new InMemorySessionStore();
        var snapshot = new SessionSnapshotDto(
            "session.live.016",
            "LIVE-16",
            "Active",
            new[]
            {
                new RoleSlotDto("role.operator", true, false, "player.a")
            },
            new[]
            {
                new IncidentDto("inc.fresh", "Fresh", "medical", "critical", "zone.central", "active", DateTimeOffset.UtcNow.AddSeconds(-10))
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());
        store.Save(snapshot);

        var state = await new RoundRuntimeService(store).GetRoundStateAsync("session.live.016", CancellationToken.None);
        var stored = store.TryGet("session.live.016")!;

        Assert.Equal(0, state.SlaBreaches);
        Assert.False(state.SlaOverdue);
        Assert.Null(stored.Incidents.Single().SlaBreachedAtUtc);
    }

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Alarm112.sln")))
                return dir.FullName;
            dir = dir.Parent!;
        }
        return AppContext.BaseDirectory;
    }
}
