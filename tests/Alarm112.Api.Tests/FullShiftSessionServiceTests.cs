using Alarm112.Application.Services;
using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

/// <summary>
/// Sesyjny runtime pełnego dyżuru: start tworzy sesje z fala zero i 4 rolami bot,
/// tick dopisuje kolejne fale idempotentnie, stan rosnie z upstreamem runtime.
/// Zrodlo: docs/implementation/75_FULL_SHIFT_RUNTIME.md.
/// </summary>
public sealed class FullShiftSessionServiceTests
{
    private const string ShiftId = FullShiftSessionService.DefaultShiftId;

    [Fact]
    public async Task StartAsync_CreatesSessionWithFirstWaveAndBotRoles()
    {
        var (service, store, _) = CreateService(out var clock);

        var result = await service.StartAsync(null, default);

        Assert.NotNull(result);
        Assert.Equal(ShiftId, result!.Timeline.ShiftId);
        Assert.Equal(24, result.Timeline.Events.Count);

        var snapshot = store.TryGet(result.SessionId);
        Assert.NotNull(snapshot);
        Assert.Equal(3, snapshot!.Incidents.Count);
        Assert.All(snapshot.Incidents, i => Assert.Equal("pending", i.Status));
        Assert.Equal(4, snapshot.Roles.Count);
        Assert.All(snapshot.Roles, r => { Assert.True(r.HasBot); Assert.False(r.HasHuman); });
        Assert.NotEmpty(snapshot.Units);
    }

    [Fact]
    public async Task StartAsync_UnknownShiftReturnsNull()
    {
        var (service, _, _) = CreateService(out _);

        var result = await service.StartAsync("shift-nope", default);

        Assert.Null(result);
    }

    [Fact]
    public async Task TickAsync_SpawnedWavesAreIdempotentAndAccumulate()
    {
        var (service, store, clock) = CreateService(out _);
        var start = await service.StartAsync(null, default);
        Assert.NotNull(start);

        clock.Now = clock.Now.AddMinutes(5);
        var first = await service.TickAsync(start!.SessionId, default);
        Assert.NotNull(first);
        Assert.Equal(4, first!.SpawnedIncidents.Count);
        Assert.Equal(7, first.State.SpawnedEvents);

        var again = await service.TickAsync(start.SessionId, default);
        Assert.NotNull(again);
        Assert.Empty(again!.SpawnedIncidents);

        var snapshot = store.TryGet(start.SessionId);
        Assert.NotNull(snapshot);
        Assert.Equal(7, snapshot!.Incidents.Count);
        Assert.Equal(7, snapshot.Incidents.Select(i => i.IncidentId).Distinct().Count());
    }

    [Fact]
    public async Task TickAsync_PastDurationSpawnsEverythingAndCompletes()
    {
        var (service, store, clock) = CreateService(out _);
        var start = await service.StartAsync(null, default);
        Assert.NotNull(start);

        clock.Now = clock.Now.AddMinutes(60);
        var tick = await service.TickAsync(start!.SessionId, default);

        Assert.NotNull(tick);
        Assert.True(tick!.State.IsComplete);
        Assert.Equal("Completed", tick.State.Phase);
        Assert.Equal(24, tick.State.SpawnedEvents);
        Assert.Equal(0, tick.State.PendingEvents);

        var snapshot = store.TryGet(start.SessionId);
        Assert.NotNull(snapshot);
        Assert.Equal(24, snapshot!.Incidents.Count);
    }

    [Fact]
    public async Task GetStateAsync_UnknownSessionReturnsNull()
    {
        var (service, _, _) = CreateService(out _);

        var state = await service.GetStateAsync("shift-unknown", default);

        Assert.Null(state);
    }

    [Fact]
    public async Task GetStateAsync_ReflectsElapsedMinutesFromStart()
    {
        var (service, _, clock) = CreateService(out _);
        var start = await service.StartAsync(null, default);
        Assert.NotNull(start);

        clock.Now = clock.Now.AddMinutes(12);
        var state = await service.GetStateAsync(start!.SessionId, default);

        Assert.NotNull(state);
        Assert.Equal(12, state!.ElapsedMinutes);
        Assert.Equal("Active", state.Phase);
        Assert.Equal(11, state.SpawnedEvents);
    }

    [Fact]
    public async Task GetReportAsync_UnknownSessionReturnsNull()
    {
        var (service, _, _) = CreateService(out _);

        var report = await service.GetReportAsync("shift-unknown", default);

        Assert.Null(report);
    }

    [Fact]
    public async Task GetReportAsync_CountsResolvedIncidentsAndShiftMetrics()
    {
        var (service, store, _) = CreateService(out _);
        var start = await service.StartAsync(null, default);
        Assert.NotNull(start);

        var snapshot = store.TryGet(start!.SessionId)!;
        var resolved = snapshot.Incidents.First() with { Status = "resolved" };
        store.Save(snapshot with { Incidents = snapshot.Incidents.Select(i => i.IncidentId == resolved.IncidentId ? resolved : i).ToList() });

        var report = await service.GetReportAsync(start.SessionId, default);

        Assert.NotNull(report);
        Assert.False(string.IsNullOrWhiteSpace(report!.Grade));
        var metric = Assert.Single(report.Metrics, m => m.MetricId == "metric.incidents.resolved");
        Assert.Equal("1", metric.Value);
        var spawned = Assert.Single(report.Metrics, m => m.MetricId == "metric.shift.spawned");
        Assert.Equal("3", spawned.Value);
    }
    private static (FullShiftSessionService Service, InMemorySessionStore Store, MutableClock Clock) CreateService(out MutableClock clock)
    {
        var createdClock = new MutableClock(DateTimeOffset.UtcNow);
        clock = createdClock;
        var root = FindSolutionRoot();
        Assert.NotNull(root);
        var runtime = new FullShiftRuntimeService(new JsonContentBundleLoader(Path.Combine(root!, "data")));
        var store = new InMemorySessionStore();
        var service = new FullShiftSessionService(runtime, store, () => createdClock.Now);
        return (service, store, createdClock);
    }

    private static string? FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Alarm112.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }

        return null;
    }

    private sealed class MutableClock(DateTimeOffset now)
    {
        public DateTimeOffset Now { get; set; } = now;
    }
}
