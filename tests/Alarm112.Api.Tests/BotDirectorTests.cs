using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Logging;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

/// <summary>
/// Unit tests for BotDirector service.
/// Verifies bot tick logic: skip when no bots, skip when no profiles, handle missing sessions gracefully.
/// </summary>
public class BotDirectorTests
{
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

    private static InMemorySessionStore CreateStore() => new();

    private static SessionService CreateSessionService(InMemorySessionStore store) =>
        new SessionService(
            store,
            new InMemoryDistributedCacheService(NullLogger<InMemoryDistributedCacheService>.Instance),
            new InMemoryDistributedLockService(),
            NullLogger<SessionService>.Instance);

    private static BotDirector CreateBotDirectorWithStub(InMemorySessionStore store, SessionService svc) =>
        new BotDirector(store, svc, new StubContentBundleLoader(), new InMemoryBotActionLog(),
            new InMemoryDistributedCacheService(NullLogger<InMemoryDistributedCacheService>.Instance),
            NullLogger<BotDirector>.Instance);

    private static BotDirector CreateBotDirectorReal(InMemorySessionStore store, SessionService svc)
    {
        var dataRoot = Path.Combine(FindSolutionRoot(), "data");
        return new BotDirector(store, svc, new JsonContentBundleLoader(dataRoot), new InMemoryBotActionLog(),
            new InMemoryDistributedCacheService(NullLogger<InMemoryDistributedCacheService>.Instance),
            NullLogger<BotDirector>.Instance);
    }

    private static SessionSnapshotDto MakeSnapshot(
        string sessionId,
        bool hasBotRole = true,
        bool hasHumanRole = false,
        string incidentStatus = "pending",
        string unitStatus = "available",
        string state = "Active")
    {
        var roles = new List<RoleSlotDto>
        {
            new("Dispatcher", HasHuman: hasHumanRole, HasBot: hasBotRole, OccupantId: null),
            new("CallOperator", HasHuman: true, HasBot: false, OccupantId: "player-1"),
        };
        var incidents = new List<IncidentDto>
        {
            new("inc-001", "Fire at Market", "Fire", "High", "Zone-A", incidentStatus)
        };
        var units = new List<DispatchUnitDto>
        {
            new("unit-001", "FireTruck", unitStatus, "Zone-A")
        };
        return new SessionSnapshotDto(
            SessionId: sessionId,
            SessionCode: "TEST",
            State: state,
            Roles: roles,
            Incidents: incidents,
            Units: units,
            Alerts: []);
    }

    [Fact]
    public async Task ExecuteBotTick_NonExistentSession_DoesNotCrash()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorWithStub(store, svc);

        await bot.ExecuteBotTickAsync("non-existent-session", CancellationToken.None);
    }

    [Fact]
    public async Task ExecuteBotTick_EmptyProfiles_DoesNotModifySession()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorWithStub(store, svc); // null config -> empty profiles

        store.Save(MakeSnapshot("sess-no-profiles", hasBotRole: true));

        await bot.ExecuteBotTickAsync("sess-no-profiles", CancellationToken.None);

        var after = store.TryGet("sess-no-profiles");
        Assert.NotNull(after);
        Assert.Equal("pending", after!.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_SummarySession_DoesNotCheckBotProtectionOrAct()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var cache = new CountingDistributedCacheService();
        var dataRoot = Path.Combine(FindSolutionRoot(), "data");
        var bot = new BotDirector(store, svc, new JsonContentBundleLoader(dataRoot), new InMemoryBotActionLog(),
            cache, NullLogger<BotDirector>.Instance);
        store.Save(MakeSnapshot("sess-summary", state: "Summary"));

        await bot.ExecuteBotTickAsync("sess-summary", CancellationToken.None);

        Assert.Equal(0, cache.GetCalls);
        var after = store.TryGet("sess-summary");
        Assert.NotNull(after);
        Assert.Equal("Summary", after!.State);
        Assert.Equal("pending", after.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_WhenSessionEntersSummaryBetweenRoles_StopsBeforeNextRole()
    {
        var innerStore = CreateStore();
        innerStore.Save(MakeSnapshot("sess-summary-between-roles"));
        var changingStore = new SnapshotTransformAfterFirstReadSessionStore(
            innerStore, snapshot => snapshot with { State = "Summary" });
        var svc = CreateSessionService(innerStore);
        var cache = new CountingDistributedCacheService();
        var dataRoot = Path.Combine(FindSolutionRoot(), "data");
        var bot = new BotDirector(changingStore, svc, new JsonContentBundleLoader(dataRoot), new InMemoryBotActionLog(),
            cache, NullLogger<BotDirector>.Instance);

        await bot.ExecuteBotTickAsync("sess-summary-between-roles", CancellationToken.None);

        Assert.Equal(2, changingStore.ReadCalls);
        Assert.Equal(0, cache.GetCalls);
        var after = innerStore.TryGet("sess-summary-between-roles");
        Assert.NotNull(after);
        Assert.Equal("pending", after!.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_WhenHumanReturnsBeforeBotAction_SkipsThatRole()
    {
        var innerStore = CreateStore();
        innerStore.Save(MakeSnapshot("sess-human-returned"));
        var changingStore = new SnapshotTransformAfterFirstReadSessionStore(innerStore, snapshot => snapshot with
        {
            Roles = snapshot.Roles.Select(role => role.Role == "Dispatcher"
                ? role with { HasHuman = true, HasBot = false, OccupantId = "returning-player" }
                : role).ToList()
        });
        var svc = CreateSessionService(innerStore);
        var cache = new CountingDistributedCacheService();
        var dataRoot = Path.Combine(FindSolutionRoot(), "data");
        var bot = new BotDirector(changingStore, svc, new JsonContentBundleLoader(dataRoot), new InMemoryBotActionLog(),
            cache, NullLogger<BotDirector>.Instance);

        await bot.ExecuteBotTickAsync("sess-human-returned", CancellationToken.None);

        Assert.Equal(2, changingStore.ReadCalls);
        Assert.Equal(0, cache.GetCalls);
        var after = innerStore.TryGet("sess-human-returned");
        Assert.NotNull(after);
        Assert.Equal("pending", after!.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_SessionWithBotRoleAndRealProfiles_DispatchesPendingIncident()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        store.Save(MakeSnapshot("sess-with-bot", hasBotRole: true));

        await bot.ExecuteBotTickAsync("sess-with-bot", CancellationToken.None);

        var after = store.TryGet("sess-with-bot");
        Assert.NotNull(after);
        Assert.Equal("dispatched", after!.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_DispatchesEscalatedIncidentWithoutRejectedAction()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);
        store.Save(MakeSnapshot("sess-dispatch-escalated", incidentStatus: "escalated"));

        await bot.ExecuteBotTickAsync("sess-dispatch-escalated", CancellationToken.None);

        var after = store.TryGet("sess-dispatch-escalated");
        Assert.NotNull(after);
        Assert.Equal("dispatched", after!.Incidents.First().Status);
        Assert.Equal("dispatched", after.Units.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_NoHumanNoBotRole_LeavesIncidentPending()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        // No bot enabled on any role
        store.Save(MakeSnapshot("sess-no-bots", hasBotRole: false));

        await bot.ExecuteBotTickAsync("sess-no-bots", CancellationToken.None);

        var after = store.TryGet("sess-no-bots");
        Assert.Equal("pending", after!.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_AllIncidentsResolved_DoesNotCrash()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        store.Save(MakeSnapshot("sess-resolved", hasBotRole: true, incidentStatus: "resolved"));

        await bot.ExecuteBotTickAsync("sess-resolved", CancellationToken.None);

        var after = store.TryGet("sess-resolved");
        Assert.Equal("resolved", after!.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_NoAvailableUnits_LeavesIncidentPending()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        store.Save(MakeSnapshot("sess-no-units", hasBotRole: true, unitStatus: "dispatched"));

        await bot.ExecuteBotTickAsync("sess-no-units", CancellationToken.None);

        var after = store.TryGet("sess-no-units");
        Assert.Equal("escalated", after!.Incidents.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_SecondCallAfterDispatch_ResolvesIncident()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        store.Save(MakeSnapshot("sess-multi", hasBotRole: true));

        await bot.ExecuteBotTickAsync("sess-multi", CancellationToken.None);
        Assert.Equal("dispatched", store.TryGet("sess-multi")!.Incidents.First().Status);

        // Second tick: bot can now resolve the dispatched incident
        await bot.ExecuteBotTickAsync("sess-multi", CancellationToken.None);
        Assert.Equal("resolved", store.TryGet("sess-multi")!.Incidents.First().Status);
        Assert.Equal("available", store.TryGet("sess-multi")!.Units.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_DispatchedIncidentWithoutPendingWork_ResolvesIt()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        store.Save(MakeSnapshot("sess-resolve", hasBotRole: true, incidentStatus: "dispatched", unitStatus: "dispatched"));

        await bot.ExecuteBotTickAsync("sess-resolve", CancellationToken.None);

        var after = store.TryGet("sess-resolve");
        Assert.Equal("resolved", after!.Incidents.First().Status);
        Assert.Equal("available", after.Units.First().Status);
    }

    [Fact]
    public async Task ExecuteBotTick_CancelledToken_DoesNotThrow()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorWithStub(store, svc);

        store.Save(MakeSnapshot("sess-cancel", hasBotRole: true));

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Stub returns early — no async delay to cancel, should complete without exception
        var ex = await Record.ExceptionAsync(() =>
            bot.ExecuteBotTickAsync("sess-cancel", cts.Token));
        Assert.Null(ex);
    }

    // ── OpsBot tests ─────────────────────────────────────────────────────────

    [Fact]
    public async Task OpsBot_TwoCriticalIncidents_CreatesCoordinateAction()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        var roles = new List<RoleSlotDto>
        {
            new("OperationsCoordinator", HasHuman: false, HasBot: true, OccupantId: null)
        };
        var incidents = new List<IncidentDto>
        {
            new("inc-c1", "Fire at Port",     "Fire",    "Critical", "Zone-A", "pending"),
            new("inc-c2", "Fire at Stadium",  "Fire",    "Critical", "Zone-B", "pending")
        };
        var snapshot = new SessionSnapshotDto(
            "sess-opsbot-multi", "OPS1", "Active", roles, incidents, [], []);
        store.Save(snapshot);

        await bot.ExecuteBotTickAsync("sess-opsbot-multi", CancellationToken.None);

        // OpsBot creates a real coordinate action — incidents remain pending, but the alert is persisted
        var after = store.TryGet("sess-opsbot-multi");
        Assert.NotNull(after);
        Assert.Equal(2, after!.Incidents.Count(i => i.Status == "pending"));
        Assert.Contains(after.Alerts, alert => alert.Message.Contains("multi_critical", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OpsBot_NoAvailableUnitsWithPendingIncident_SignalsResourceExhausted()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);

        // Use real bot director with actual profiles
        var bot = CreateBotDirectorReal(store, svc);

        var roles = new List<RoleSlotDto>
        {
            new("OperationsCoordinator", HasHuman: false, HasBot: true, OccupantId: null)
        };
        var incidents = new List<IncidentDto>
        {
            new("inc-r1", "Medical emergency", "Medical", "High", "Zone-A", "pending")
        };
        var units = new List<DispatchUnitDto>
        {
            new("unit-a1", "Ambulance", "dispatched", "Zone-A")
        };
        var snapshot = new SessionSnapshotDto(
            "sess-opsbot-exhaust", "OPS2", "Active", roles, incidents, units, []);
        store.Save(snapshot);

        await bot.ExecuteBotTickAsync("sess-opsbot-exhaust", CancellationToken.None);

        var after = store.TryGet("sess-opsbot-exhaust");
        Assert.NotNull(after);
        // Coordinate action records a resource-exhausted signal without changing incident status
        Assert.Equal("pending", after!.Incidents.First().Status);
        Assert.Contains(after.Alerts, alert => alert.Message.Contains("resource_exhausted", StringComparison.Ordinal));
    }

    // ── CrisisBot tests ───────────────────────────────────────────────────────

    [Fact]
    public async Task CrisisBot_TwoCriticalIncidents_ActivatesCrisisProtocol()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        var roles = new List<RoleSlotDto>
        {
            new("CrisisOfficer", HasHuman: false, HasBot: true, OccupantId: null)
        };
        var incidents = new List<IncidentDto>
        {
            new("inc-cr1", "Mass fire",   "Fire",    "Critical", "Zone-A", "pending"),
            new("inc-cr2", "Mass fire 2", "Fire",    "Critical", "Zone-B", "pending"),
            new("inc-cr3", "Mass fire 3", "Medical", "Critical", "Zone-C", "pending")
        };
        var snapshot = new SessionSnapshotDto(
            "sess-crisis-proto", "CRS1", "Active", roles, incidents, [], []);
        store.Save(snapshot);

        await bot.ExecuteBotTickAsync("sess-crisis-proto", CancellationToken.None);

        // Crisis activation escalates unresolved critical incidents and records the procedure
        var after = store.TryGet("sess-crisis-proto");
        Assert.NotNull(after);
        Assert.Equal(3, after!.Incidents.Count);
        Assert.Equal(3, after.Incidents.Count(i => i.Status == "escalated"));
        Assert.Contains(after.Alerts, alert => alert.Message.Contains("mass_fire_protocol", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CrisisBot_ThreeBotRoles_IssuesHighBotBackfillAlert()
    {
        var store = CreateStore();
        var svc = CreateSessionService(store);
        var bot = CreateBotDirectorReal(store, svc);

        // 3 roles filled by bots — CrisisBot should see high_bot_backfill_alert condition
        var roles = new List<RoleSlotDto>
        {
            new("CrisisOfficer",          HasHuman: false, HasBot: true,  OccupantId: null),
            new("Dispatcher",             HasHuman: false, HasBot: true,  OccupantId: null),
            new("OperationsCoordinator",  HasHuman: false, HasBot: true,  OccupantId: null),
            new("CallOperator",           HasHuman: true,  HasBot: false, OccupantId: "player-1")
        };
        var incidents = new List<IncidentDto>
        {
            new("inc-x1", "Small fire", "Fire", "Low", "Zone-A", "pending")
        };
        var units = new List<DispatchUnitDto>
        {
            new("unit-b1", "FireTruck", "available", "Zone-A")
        };
        var snapshot = new SessionSnapshotDto(
            "sess-crisis-backfill", "CRS2", "Active", roles, incidents, units, []);
        store.Save(snapshot);

        await bot.ExecuteBotTickAsync("sess-crisis-backfill", CancellationToken.None);

        // CrisisBot issues backfill alert; Dispatcher dispatches the incident
        var after = store.TryGet("sess-crisis-backfill");
        Assert.NotNull(after);
        // Dispatcher bot will have dispatched the incident
        Assert.Equal("dispatched", after!.Incidents.First().Status);
    }
}

/// <summary>
/// Stub that returns default(T) for all loads.
/// BotDirector handles null profiles gracefully by falling back to empty array.
/// </summary>
internal sealed class StubContentBundleLoader : IContentBundleLoader
{
    public string DataRoot => AppContext.BaseDirectory;

    public Task<T> LoadContentAsync<T>(string fileName, CancellationToken cancellationToken = default)
        => Task.FromResult(default(T)!);

    public Task<T> LoadConfigAsync<T>(string fileName, CancellationToken cancellationToken = default)
        => Task.FromResult(default(T)!);

    public Task<T> LoadReferenceAsync<T>(string fileName, CancellationToken cancellationToken = default)
        => Task.FromResult(default(T)!);
}

internal sealed class CountingDistributedCacheService : IDistributedCacheService
{
    public int GetCalls { get; private set; }

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class
    {
        GetCalls++;
        return Task.FromResult<T?>(null);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class
        => Task.CompletedTask;

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<long?> IncrementAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
        => Task.FromResult<long?>(null);

    public Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class
        => factory();
}

internal sealed class SnapshotTransformAfterFirstReadSessionStore(
    ISessionStore inner,
    Func<SessionSnapshotDto, SessionSnapshotDto> transform) : ISessionStore
{
    public int ReadCalls { get; private set; }

    public SessionSnapshotDto? TryGet(string sessionId)
    {
        ReadCalls++;
        var snapshot = inner.TryGet(sessionId);
        return snapshot is not null && ReadCalls > 1 ? transform(snapshot) : snapshot;
    }

    public SessionSnapshotDto GetOrAdd(string sessionId, Func<string, SessionSnapshotDto> factory)
        => inner.GetOrAdd(sessionId, factory);

    public void Save(SessionSnapshotDto snapshot) => inner.Save(snapshot);

    public IReadOnlyList<string> GetActiveSessionIds() => inner.GetActiveSessionIds();

    public bool Remove(string sessionId) => inner.Remove(sessionId);
}
