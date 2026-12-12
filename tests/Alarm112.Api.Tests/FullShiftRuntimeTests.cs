using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;

namespace Alarm112.Api.Tests;

/// <summary>
/// Runtime pełnego dyżuru (vertical slice): katalog 20-30 typow zdarzen, deterministyczna
/// chronologia 20-30 zdarzen w jednym mieście i stan dyzuru w danej minucie.
/// Zrodla: docs/implementation/01_VERTICAL_SLICE_SCOPE.md, docs/implementation/75_FULL_SHIFT_RUNTIME.md.
/// </summary>
public sealed class FullShiftRuntimeTests
{
    private const string ShiftId = "shift-full-01";

    [Fact]
    public async Task ValidateAsync_CheckedInFiles_AreValid()
    {
        var result = await RealService().ValidateAsync(default);

        Assert.True(result.IsValid, string.Join(" | ", result.Issues));
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task ValidateAsync_CatalogHas20To30EventTypes()
    {
        var result = await RealService().ValidateAsync(default);

        Assert.InRange(result.CatalogSize, FullShiftRuntimeService.MinCatalogSize, FullShiftRuntimeService.MaxCatalogSize);
        Assert.InRange(result.ScheduledEvents, FullShiftRuntimeService.MinCatalogSize, FullShiftRuntimeService.MaxCatalogSize);
    }

    [Fact]
    public async Task GetTimelineAsync_IsDeterministicAcrossCalls()
    {
        var service = RealService();

        var first = await service.GetTimelineAsync(ShiftId, default);
        var second = await service.GetTimelineAsync(ShiftId, default);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.Events.Select(e => e.InstanceId), second!.Events.Select(e => e.InstanceId));
        Assert.Equal(first.Events.Select(e => (e.IncidentId, e.AtMinute)), second.Events.Select(e => (e.IncidentId, e.AtMinute)));
    }

    [Fact]
    public async Task GetTimelineAsync_CoversOneCityWithFourRolesAndBots()
    {
        var timeline = await RealService().GetTimelineAsync(ShiftId, default);

        Assert.NotNull(timeline);
        Assert.NotEmpty(timeline!.City);
        Assert.Equal(4, timeline.Roles.Count);
        Assert.Contains("CallOperator", timeline.Roles);
        Assert.Contains("Dispatcher", timeline.Roles);
        Assert.Contains("OperationsCoordinator", timeline.Roles);
        Assert.Contains("CrisisOfficer", timeline.Roles);
        Assert.True(timeline.BotFillEmptySlots);
        Assert.True(timeline.DurationMinutes > 0);
    }

    [Fact]
    public async Task GetTimelineAsync_EventsAreChronologicalAndInsideShiftWindow()
    {
        var timeline = await RealService().GetTimelineAsync(ShiftId, default);

        Assert.NotNull(timeline);
        Assert.InRange(timeline!.Events.Count, FullShiftRuntimeService.MinCatalogSize, FullShiftRuntimeService.MaxCatalogSize);
        Assert.Equal(timeline.Events.Select(e => e.AtMinute), timeline.Events.Select(e => e.AtMinute).OrderBy(value => value));
        Assert.All(timeline.Events, e => Assert.InRange(e.AtMinute, 0, timeline.DurationMinutes - 1));
        Assert.All(timeline.Events, e => Assert.Matches("^" + ShiftId + "-E\\d{3}$", e.InstanceId));
        Assert.Equal(timeline.Events.Count, timeline.Events.Select(e => e.InstanceId).Distinct().Count());
    }

    [Fact]
    public async Task GetTimelineAsync_UnknownShiftIdReturnsNull()
    {
        var timeline = await RealService().GetTimelineAsync("shift-does-not-exist", default);

        Assert.Null(timeline);
    }

    [Fact]
    public async Task GetStateAsync_AtStartSpawnsFirstWaveOnly()
    {
        var state = await RealService().GetStateAsync(ShiftId, 0, default);

        Assert.NotNull(state);
        Assert.Equal("Active", state!.Phase);
        Assert.False(state.IsComplete);
        Assert.Equal(24, state.TotalEvents);
        Assert.Equal(3, state.SpawnedEvents);
        Assert.Equal(21, state.PendingEvents);
        Assert.All(state.Spawned, e => Assert.Equal(0, e.AtMinute));
    }

    [Fact]
    public async Task GetStateAsync_MidShiftSplitsSpawnedAndPending()
    {
        var state = await RealService().GetStateAsync(ShiftId, 15, default);

        Assert.NotNull(state);
        Assert.Equal("Active", state!.Phase);
        Assert.Equal(state.SpawnedEvents + state.PendingEvents, state.TotalEvents);
        Assert.All(state.Spawned, e => Assert.True(e.AtMinute <= 15));
        Assert.All(state.Pending, e => Assert.True(e.AtMinute > 15));
    }

    [Fact]
    public async Task GetStateAsync_PastDurationIsCompletedAndClampsNegativeElapsed()
    {
        var service = RealService();

        var end = await service.GetStateAsync(ShiftId, 999, default);
        var negative = await service.GetStateAsync(ShiftId, -5, default);

        Assert.NotNull(end);
        Assert.NotNull(negative);
        Assert.Equal("Completed", end!.Phase);
        Assert.True(end.IsComplete);
        Assert.Equal(end.TotalEvents, end.SpawnedEvents);
        Assert.Equal(0, end.PendingEvents);
        Assert.Equal(0, negative!.ElapsedMinutes);
        Assert.Equal("Active", negative.Phase);
    }

    [Fact]
    public async Task ValidateAsync_MissingFilesReportsIssuesWithoutThrowing()
    {
        var loader = new JsonContentBundleLoader(Path.Combine(Path.GetTempPath(), "alarm112-nope-" + Guid.NewGuid().ToString("N")));

        var result = await new FullShiftRuntimeService(loader).ValidateAsync(default);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Issues);
        Assert.Null(await new FullShiftRuntimeService(loader).GetTimelineAsync(ShiftId, default));
        Assert.Null(await new FullShiftRuntimeService(loader).GetStateAsync(ShiftId, 5, default));
    }

    [Fact]
    public async Task ValidateAsync_WithoutLoaderIsInvalid()
    {
        var result = await new FullShiftRuntimeService().ValidateAsync(default);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Issues);
    }

    [Fact]
    public async Task ValidateAsync_BrokenScheduleReferencesUnknownIncident()
    {
        var root = CreateTempDataRoot(
            config: """
            {"incidents":[{"id":"x-1","category":"Medical","severity":"High","zone":"Z","title":"T","requiredUnits":["unit.ambulance.basic"]}]}
            """,
            shift: """
            {"id":"shift-t","name":"t","city":"c","durationMinutes":10,"roles":["CallOperator"],"botFillEmptySlots":true,"waves":[{"atMinute":0,"events":[{"incidentId":"ghost"}]}]}
            """);
        try
        {
            var result = await new FullShiftRuntimeService(new JsonContentBundleLoader(root)).ValidateAsync(default);

            Assert.False(result.IsValid);
            Assert.Contains(result.Issues, issue => issue.Contains("ghost", StringComparison.Ordinal));
            Assert.Contains(result.Issues, issue => issue.Contains("20-30", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static FullShiftRuntimeService RealService()
    {
        var root = FindSolutionRoot();
        Assert.NotNull(root);
        return new FullShiftRuntimeService(new JsonContentBundleLoader(Path.Combine(root!, "data")));
    }

    private static string CreateTempDataRoot(string config, string shift)
    {
        var root = Path.Combine(Path.GetTempPath(), "alarm112-fullshift-" + Guid.NewGuid().ToString("N"));
        var configDir = Path.Combine(root, "config");
        Directory.CreateDirectory(configDir);
        File.WriteAllText(Path.Combine(configDir, "incidents.catalog.json"), config);
        File.WriteAllText(Path.Combine(configDir, "full_shift.json"), shift);
        return root;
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
}
