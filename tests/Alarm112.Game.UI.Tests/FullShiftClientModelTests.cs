using Alarm112.Contracts;
using Alarm112.Game.Scripts.Session;

namespace Alarm112.Game.UI.Tests;

/// <summary>
/// Model kliencki pełnego dyżuru (docs/implementation/75_FULL_SHIFT_RUNTIME.md):
/// stan z wyników REST, dedupe nowych zgłoszeń, ignorowanie starszych stanów i kadencja ticka.
/// </summary>
public sealed class FullShiftClientModelTests
{
    private static FullShiftStartResultDto MakeStart(int waves = 1, int perWave = 3)
    {
        var events = Enumerable.Range(0, waves * perWave)
            .Select(index => new FullShiftEventDto(
                InstanceId: $"shift-full-01-E{index + 1:D3}",
                IncidentId: $"incident-{index}",
                Title: $"T{index}",
                Category: "Medical",
                Severity: "High",
                Zone: "Z",
                AtMinute: (index / perWave) * 5,
                RequiredUnits: ["unit.ambulance.basic"]))
            .ToList();

        var timeline = new FullShiftTimelineDto(
            "shift-full-01", "Pełny dyżur", "Miasteczko", 45,
            ["CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer"],
            true, "balanced", events);

        var firstWave = events.Where(e => e.AtMinute <= 0).ToList();

        return new FullShiftStartResultDto(
            "shift-session-1", "SHIFT", timeline,
            new FullShiftStateDto("shift-full-01", 0, "Active", events.Count, firstWave.Count, events.Count - firstWave.Count, false, firstWave, events.Where(e => e.AtMinute > 0).ToList()));
    }

    private static FullShiftTickResultDto MakeTick(string sessionId, int elapsed, int spawnedCount, int total, params IncidentDto[] fresh)
    {
        return new FullShiftTickResultDto(
            new FullShiftStateDto("shift-full-01", elapsed, elapsed >= 45 ? "Completed" : "Active", total, spawnedCount, total - spawnedCount, elapsed >= 45, [], []),
            fresh);
    }

    [Fact]
    public void ApplyStart_SetsSessionAndFirstWave()
    {
        var model = new FullShiftClientModel();
        FullShiftStartResultDto? started = null;
        model.OnStarted += result => started = result;

        model.ApplyStart(MakeStart());

        Assert.True(model.IsRunning);
        Assert.Equal("shift-session-1", model.SessionId);
        Assert.Equal("shift-full-01", model.ShiftId);
        Assert.Equal(3, model.TotalEvents);
        Assert.Equal(3, model.SpawnedCount);
        Assert.Equal(0, model.PendingCount);
        Assert.Equal("Active", model.Phase);
        Assert.NotNull(started);
    }

    [Fact]
    public void ApplyTick_EmitsOnlyFreshIncidentsOnce()
    {
        var model = new FullShiftClientModel();
        model.ApplyStart(MakeStart(waves: 2, perWave: 3));
        var emitted = new List<IncidentDto>();
        model.OnNewIncidents += incidents => emitted.AddRange(incidents);

        var fresh = new IncidentDto("shift-full-01-E004", "T3", "Medical", "High", "Z", "pending");
        model.ApplyTick(MakeTick("shift-session-1", 5, 4, 6, fresh));
        model.ApplyTick(MakeTick("shift-session-1", 5, 4, 6, fresh));

        Assert.Equal(4, model.SpawnedCount);
        Assert.Equal(2, model.PendingCount);
        Assert.Single(emitted);
    }

    [Fact]
    public void ApplyState_IgnoresStaleElapsedGoingBackwards()
    {
        var model = new FullShiftClientModel();
        model.ApplyStart(MakeStart(waves: 3, perWave: 2));
        model.ApplyTick(MakeTick("shift-session-1", 10, 4, 6));

        model.ApplyState(new FullShiftStateDto("shift-full-01", 5, "Active", 6, 3, 3, false, [], []));

        Assert.Equal(10, model.ElapsedMinutes);
        Assert.Equal(4, model.SpawnedCount);
    }

    [Fact]
    public void ApplyState_CompletedStopsRunningAndRaisesPhase()
    {
        var model = new FullShiftClientModel();
        model.ApplyStart(MakeStart(waves: 3, perWave: 2));
        var phases = new List<string>();
        model.OnPhaseChanged += phase => phases.Add(phase);

        model.ApplyState(new FullShiftStateDto("shift-full-01", 45, "Completed", 6, 6, 0, true, [], []));

        Assert.True(model.IsCompleted);
        Assert.False(model.IsRunning);
        Assert.Contains("Completed", phases);
    }

    [Fact]
    public void AttachReport_StoresAndEmitsOnce()
    {
        var model = new FullShiftClientModel();
        var attached = 0;
        model.OnReportAttached += _ => attached++;
        var report = new SessionReportDto("shift-session-1", "A", 40, [], "Dobrze", "Ryzyko", 0);

        model.AttachReport(report);

        Assert.Same(report, model.Report);
        Assert.Equal(1, attached);
    }

    [Fact]
    public void Reset_ClearsEverything()
    {
        var model = new FullShiftClientModel();
        model.ApplyStart(MakeStart());

        model.Reset();

        Assert.False(model.IsRunning);
        Assert.Null(model.SessionId);
        Assert.Equal("None", model.Phase);
        Assert.Equal(0, model.TotalEvents);
        Assert.Null(model.Report);
    }

    [Fact]
    public void ShouldPoll_RespectsIntervalAndGuardsBadValues()
    {
        var last = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

        Assert.False(FullShiftClientModel.ShouldPoll(last.AddSeconds(10), last));
        Assert.True(FullShiftClientModel.ShouldPoll(last.AddSeconds(30), last));
        Assert.False(FullShiftClientModel.ShouldPoll(last.AddSeconds(10), last, intervalSeconds: 0));
        Assert.True(FullShiftClientModel.ShouldPoll(last.AddSeconds(30), last, intervalSeconds: 0));
        Assert.False(FullShiftClientModel.ShouldPoll(last.AddSeconds(-5), last));
    }

    [Fact]
    public void ApplyMethods_RejectNulls()
    {
        var model = new FullShiftClientModel();

        Assert.Throws<ArgumentNullException>(() => model.ApplyStart(null!));
        Assert.Throws<ArgumentNullException>(() => model.ApplyState(null!));
        Assert.Throws<ArgumentNullException>(() => model.ApplyTick(null!));
        Assert.Throws<ArgumentNullException>(() => model.AttachReport(null!));
    }
}
