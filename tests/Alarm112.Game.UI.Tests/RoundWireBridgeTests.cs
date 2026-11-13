using System;
using System.Linq;
using Alarm112.Game.Scripts.Session;

namespace Alarm112.Game.UI.Tests;

public class RoundWireBridgeTests
{
    private static DateTime T0 => new DateTime(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);
    private static DateTimeOffset T0Off => new DateTimeOffset(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static RoundWireSnapshot Snap(string phaseKey, int pending = 0, string roundId = "r1") =>
        new(roundId, 0, 0, phaseKey, 1, 0, 0, pending);

    [Fact]
    public void PhaseFromKey_MapsCanonicalVocabulary()
    {
        Assert.Equal(RoundPhase.Countdown, RoundWireMap.PhaseFromKey("round.phase.alert-window"));
        Assert.Equal(RoundPhase.Active, RoundWireMap.PhaseFromKey("round.phase.dispatch-window"));
        Assert.Equal(RoundPhase.Recovery, RoundWireMap.PhaseFromKey("round.phase.resolve-window"));
        Assert.Equal(RoundPhase.Summary, RoundWireMap.PhaseFromKey("round.phase.report"));
        Assert.Equal(RoundPhase.Idle, RoundWireMap.PhaseFromKey(null));
        Assert.Equal(RoundPhase.Idle, RoundWireMap.PhaseFromKey("round.phase.unknown"));
    }

    [Fact]
    public void ApplyRoundState_StartsOnFirstNonIdlePhase()
    {
        var round = new RoundFlowModel();
        var bridge = new RoundWireBridge(round, new ObjectiveTracker());
        var changed = bridge.ApplyRoundState(Snap("round.phase.alert-window"), T0);
        Assert.Equal(RoundPhase.Countdown, round.Phase);
        Assert.Contains(RoundPhase.Countdown, changed);
        Assert.True(bridge.HasStarted);
    }

    [Fact]
    public void ApplyRoundState_AdvancesForwardOnly()
    {
        var round = new RoundFlowModel();
        var bridge = new RoundWireBridge(round, new ObjectiveTracker());
        bridge.ApplyRoundState(Snap("round.phase.alert-window"), T0);
        bridge.ApplyRoundState(Snap("round.phase.dispatch-window"), T0);
        Assert.Equal(RoundPhase.Active, round.Phase);
        bridge.ApplyRoundState(Snap("round.phase.resolve-window"), T0);
        Assert.Equal(RoundPhase.Recovery, round.Phase);
        // report on round-state must NOT jump to Summary without a grade
        bridge.ApplyRoundState(Snap("round.phase.report"), T0);
        Assert.Equal(RoundPhase.Recovery, round.Phase);
    }

    [Fact]
    public void ApplyRoundState_IdempotentNoDuplicatePhaseOrFeed()
    {
        var round = new RoundFlowModel();
        var obj = new ObjectiveTracker();
        var bridge = new RoundWireBridge(round, obj);
        bridge.ApplyRoundState(Snap("round.phase.dispatch-window", 2), T0);
        var beforeFeed = obj.Feed.Count;
        var changed = bridge.ApplyRoundState(Snap("round.phase.dispatch-window", 2), T0);
        Assert.Empty(changed);
        Assert.Equal(beforeFeed, obj.Feed.Count);
    }

    [Fact]
    public void SharedActionsRiseAndFall_PushesCriticalThenLow()
    {
        var round = new RoundFlowModel();
        var obj = new ObjectiveTracker();
        var bridge = new RoundWireBridge(round, obj);
        bridge.ApplyRoundState(Snap("round.phase.dispatch-window", 0), T0);
        bridge.ApplyRoundState(Snap("round.phase.dispatch-window", 3), T0);
        var warnings = obj.Feed.Where(e => e.Kind == FeedKind.TeamWarning).ToList();
        Assert.Contains(warnings, e => e.Priority == ObjectivePriority.Critical);
        bridge.ApplyRoundState(Snap("round.phase.dispatch-window", 0), T0);
        Assert.Contains(obj.Feed.Where(e => e.Kind == FeedKind.TeamWarning),
            e => e.Priority == ObjectivePriority.Low);
    }

    [Fact]
    public void SharedActionsAwaitingAck_RaisesAndClearsCombinedSignal()
    {
        var round = new RoundFlowModel();
        var obj = new ObjectiveTracker();
        var bridge = new RoundWireBridge(round, obj);
        bridge.ApplyRoundState(new RoundWireSnapshot("r1", 0, 0, "round.phase.dispatch-window", 1, 0, 0, 0, 0), T0);
        bridge.ApplyRoundState(new RoundWireSnapshot("r1", 0, 0, "round.phase.dispatch-window", 1, 0, 0, 0, 1), T0);
        var warnings = obj.Feed.Where(e => e.Kind == FeedKind.TeamWarning).ToList();
        Assert.Contains(warnings, e => e.Priority == ObjectivePriority.Critical);
        bridge.ApplyRoundState(new RoundWireSnapshot("r1", 0, 0, "round.phase.dispatch-window", 1, 0, 0, 0, 0), T0);
        Assert.Contains(obj.Feed.Where(e => e.Kind == FeedKind.TeamWarning),
            e => e.Priority == ObjectivePriority.Low);
    }

    [Fact]
    public void ApplyReport_ClosesWithMappedGrade()
    {
        var round = new RoundFlowModel();
        var obj = new ObjectiveTracker();
        var bridge = new RoundWireBridge(round, obj);
        bridge.ApplyRoundState(Snap("round.phase.resolve-window"), T0);
        var grade = bridge.ApplyReport(new RoundReportWire("A", 61, 8, 2), T0);
        Assert.NotNull(grade);
        Assert.Equal('A', grade!.Letter);
        Assert.Equal(2, grade.Stars);
        Assert.Equal(RoundOutcome.Partial, grade.Outcome);
        Assert.Equal(RoundPhase.Summary, round.Phase);
        Assert.Contains(obj.Feed, e => e.Kind == FeedKind.MissionCompleteGate);
    }

    [Fact]
    public void ApplyReport_RejectsWhenNotStarted()
    {
        var round = new RoundFlowModel();
        var bridge = new RoundWireBridge(round, new ObjectiveTracker());
        var grade = bridge.ApplyReport(new RoundReportWire("S", 40, 8, 0), T0);
        Assert.Null(grade);
        Assert.Equal(RoundPhase.Idle, round.Phase);
    }

    [Fact]
    public void GradeLetter_VariantsMapToOutcomeAndStars()
    {
        var s = RoundWireMap.GradeFromReport(new RoundReportWire("S", 10, 8, 0));
        Assert.Equal(RoundOutcome.Success, s.Outcome);
        Assert.Equal(3, s.Stars);
        var f = RoundWireMap.GradeFromReport(new RoundReportWire("grade.f", 10, 8, 4));
        Assert.Equal(RoundOutcome.Fail, f.Outcome);
        Assert.Equal(0, f.Stars);
        Assert.NotNull(f.RetryAdvice);
        Assert.Equal('F', f.Letter);
    }

    [Fact]
    public void ApplyReport_AfterSummaryIsNoOp()
    {
        var round = new RoundFlowModel();
        var bridge = new RoundWireBridge(round, new ObjectiveTracker());
        bridge.ApplyRoundState(Snap("round.phase.resolve-window"), T0);
        bridge.ApplyReport(new RoundReportWire("B", 55, 8, 1), T0);
        var again = bridge.ApplyReport(new RoundReportWire("C", 55, 8, 1), T0);
        Assert.Null(again);
    }

    [Fact]
    public void ApplyReport_CarriesSlaBreachesIntoRoundLoop()
    {
        var round = new RoundFlowModel();
        var bridge = new RoundWireBridge(round, new ObjectiveTracker());
        bridge.ApplyRoundState(Snap("round.phase.resolve-window"), T0);
        bridge.ApplyReport(new RoundReportWire("B", 55, 8, 1, SlaBreaches: 4), T0);

        Assert.Equal(4, round.SlaBreaches);
        Assert.Equal(160, round.SlaPenalty);
    }

    [Fact]
    public void ApplyReport_CarriesNarrativeAndTrims()
    {
        var round = new RoundFlowModel();
        var bridge = new RoundWireBridge(round, new ObjectiveTracker());
        bridge.ApplyRoundState(Snap("round.phase.resolve-window"), T0);
        bridge.ApplyReport(new RoundReportWire("A", 60, 8, 2, BestMoment: "  Szybka dyspozycja  ", BiggestRisk: "Slaby patrol"), T0);

        Assert.Equal("Szybka dyspozycja", round.BestMoment);
        Assert.Equal("Slaby patrol", round.BiggestRisk);
    }

    [Fact]
    public void ApplyReport_MissingNarrativeStaysNull()
    {
        var round = new RoundFlowModel();
        var bridge = new RoundWireBridge(round, new ObjectiveTracker());
        bridge.ApplyRoundState(Snap("round.phase.resolve-window"), T0);
        bridge.ApplyReport(new RoundReportWire("A", 60, 8, 2, BestMoment: "   ", BiggestRisk: null), T0);

        Assert.Null(round.BestMoment);
        Assert.Null(round.BiggestRisk);
    }

    [Fact]
    public void PullPlanner_ReportOnlyInRecoveryOrSummary()
    {
        Assert.False(RoundPullPlanner.ShouldPullReport(RoundPhase.Countdown, false));
        Assert.False(RoundPullPlanner.ShouldPullReport(RoundPhase.Active, false));
        Assert.True(RoundPullPlanner.ShouldPullReport(RoundPhase.Recovery, false));
        Assert.True(RoundPullPlanner.ShouldPullReport(RoundPhase.Summary, false));
    }

    [Fact]
    public void PullPlanner_ReportOnceGuard()
    {
        Assert.False(RoundPullPlanner.ShouldPullReport(RoundPhase.Recovery, true));
        Assert.False(RoundPullPlanner.ShouldPullReport(null, false));
    }

    [Fact]
    public void PullPlanner_RoundStateBootstrapPullsWithoutPriorState()
    {
        Assert.True(RoundPullPlanner.ShouldPullRoundState(default, T0Off, RoundPullPlanner.RoundStateFallbackSeconds));
    }

    [Fact]
    public void PullPlanner_RoundStateFallbackOnlyWhenPushStale()
    {
        var fresh = T0Off.AddSeconds(-2);
        Assert.False(RoundPullPlanner.ShouldPullRoundState(fresh, T0Off, RoundPullPlanner.RoundStateFallbackSeconds));
        var stale = T0Off.AddSeconds(-7);
        Assert.True(RoundPullPlanner.ShouldPullRoundState(stale, T0Off, RoundPullPlanner.RoundStateFallbackSeconds));
    }

    private static RoundWireSnapshot PressureSnap(string band, int pressure) =>
        new("r1", 0, 0, "round.phase.dispatch-window", 1, 0, 0, 0, 0, pressure, band);

    [Fact]
    public void ApplyRoundState_ExposesCityPressureFromWire()
    {
        var bridge = new RoundWireBridge(new RoundFlowModel(), new ObjectiveTracker());
        bridge.ApplyRoundState(PressureSnap("pressure.elevated", 34), T0);

        Assert.Equal(34, bridge.CityPressure);
        Assert.Equal("pressure.elevated", bridge.PressureBand);
    }

    [Fact]
    public void ApplyRoundState_CityPressureDefaultsToStable()
    {
        var bridge = new RoundWireBridge(new RoundFlowModel(), new ObjectiveTracker());
        bridge.ApplyRoundState(Snap("round.phase.dispatch-window"), T0);

        Assert.Equal(0, bridge.CityPressure);
        Assert.Equal("pressure.stable", bridge.PressureBand);
    }

    [Fact]
    public void ApplyRoundState_UnknownPressureBand_NormalizesToStable()
    {
        var bridge = new RoundWireBridge(new RoundFlowModel(), new ObjectiveTracker());
        bridge.ApplyRoundState(PressureSnap("", 90), T0);

        Assert.Equal("pressure.stable", bridge.PressureBand);
        Assert.Equal(90, bridge.CityPressure);
    }

    [Fact]
    public void ApplyRoundState_PressureRiseIntoCriticalBand_PushesFeedOnce()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);

        bridge.ApplyRoundState(PressureSnap("pressure.stable", 5), T0);
        bridge.ApplyRoundState(PressureSnap("pressure.elevated", 40), T0.AddSeconds(3));
        bridge.ApplyRoundState(PressureSnap("pressure.critical", 66), T0.AddSeconds(6));
        bridge.ApplyRoundState(PressureSnap("pressure.critical", 71), T0.AddSeconds(9));

        var warnings = objectives.Feed.Where(e => e.Kind == FeedKind.TeamWarning).ToList();
        Assert.Single(warnings);
        Assert.Equal(ObjectivePriority.Critical, warnings[0].Priority);
        Assert.Equal("city-pressure", warnings[0].RefId);
        Assert.Contains("krytyczne", warnings[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyRoundState_PressureFallsBelowCriticalBand_PushesRecoveryNote()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);

        bridge.ApplyRoundState(PressureSnap("pressure.critical", 66), T0);
        bridge.ApplyRoundState(PressureSnap("pressure.elevated", 41), T0.AddSeconds(3));

        var warnings = objectives.Feed.Where(e => e.Kind == FeedKind.TeamWarning).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.Equal(ObjectivePriority.Low, warnings[1].Priority);
        Assert.Contains("spada", warnings[1].Message, StringComparison.Ordinal);
    }

    private static RoundWireSnapshot SlaSnap(int? secondsRemaining, bool overdue = false, string severity = "critical", string incidentId = "inc.hot", int breaches = 0) =>
        new("r1", 0, 0, "round.phase.dispatch-window", 1, 0, 0, 0, 0, 0, "pressure.stable", incidentId, severity, 75, secondsRemaining, overdue, breaches);

    [Fact]
    public void ApplyRoundState_ExposesIncidentSlaFromWire()
    {
        var bridge = new RoundWireBridge(new RoundFlowModel(), new ObjectiveTracker());
        bridge.ApplyRoundState(SlaSnap(47), T0);

        Assert.Equal("inc.hot", bridge.SlaIncidentId);
        Assert.Equal("critical", bridge.SlaSeverity);
        Assert.Equal(75, bridge.SlaSeconds.GetValueOrDefault());
        Assert.Equal(47, bridge.SlaSecondsRemaining.GetValueOrDefault());
        Assert.True(bridge.HasSla);
        Assert.False(bridge.SlaOverdue);
    }

    [Fact]
    public void ApplyRoundState_SnapshotWithoutSla_ReportsNoSla()
    {
        var bridge = new RoundWireBridge(new RoundFlowModel(), new ObjectiveTracker());
        bridge.ApplyRoundState(Snap("round.phase.dispatch-window"), T0);

        Assert.False(bridge.HasSla);
        Assert.False(bridge.SlaOverdue);
        Assert.Null(bridge.SlaSecondsRemaining);
        Assert.Null(bridge.SlaIncidentId);
    }

    [Fact]
    public void ApplyRoundState_SlaThresholdCrossed_PushesCriticalWarningOnce()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);

        bridge.ApplyRoundState(SlaSnap(5), T0);
        bridge.ApplyRoundState(SlaSnap(-12, true), T0.AddSeconds(3));
        bridge.ApplyRoundState(SlaSnap(-42, true), T0.AddSeconds(6));

        var warnings = objectives.Feed.Where(e => e.Kind == FeedKind.TeamWarning).ToList();
        Assert.Single(warnings);
        Assert.Equal("incident-sla", warnings[0].RefId);
        Assert.Equal(ObjectivePriority.Critical, warnings[0].Priority);
        Assert.Contains("SLA", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("inc.hot", warnings[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyRoundState_SlaBackInTerm_PushesRecoveryNote()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);

        bridge.ApplyRoundState(SlaSnap(-12, true), T0);
        bridge.ApplyRoundState(SlaSnap(30), T0.AddSeconds(3));

        var warnings = objectives.Feed.Where(e => e.Kind == FeedKind.TeamWarning).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.Equal("incident-sla", warnings[1].RefId);
        Assert.Equal(ObjectivePriority.Low, warnings[1].Priority);
        Assert.Contains("terminie", warnings[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyRoundState_SlaClearedAfterClosingIncidents_PushesCalmNote()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);

        bridge.ApplyRoundState(SlaSnap(-12, true), T0);
        bridge.ApplyRoundState(Snap("round.phase.resolve-window"), T0.AddSeconds(3));

        Assert.False(bridge.HasSla);
        var warnings = objectives.Feed.Where(e => e.Kind == FeedKind.TeamWarning).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.Contains("obsluzone", warnings[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyRoundState_OverdueFlagWithoutCountdown_IsIgnored()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);
        bridge.ApplyRoundState(SlaSnap(null, true), T0);

        Assert.False(bridge.SlaOverdue);
        Assert.False(bridge.HasSla);
        Assert.DoesNotContain(objectives.Feed, entry => entry.Kind == FeedKind.TeamWarning);
    }

    [Fact]
    public void ApplyRoundState_SlaBreachCounterIncrease_PushesCriticalFeedOncePerBreach()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);

        bridge.ApplyRoundState(SlaSnap(47, false, "critical", "inc.hot", 0), T0);
        bridge.ApplyRoundState(SlaSnap(-5, true, "critical", "inc.cold", 1), T0.AddSeconds(3));
        bridge.ApplyRoundState(SlaSnap(-9, true, "critical", "inc.cold", 1), T0.AddSeconds(6));
        bridge.ApplyRoundState(SlaSnap(30, false, "high", "inc.warm", 2), T0.AddSeconds(9));

        var breaches = objectives.Feed.Where(e => e.RefId == "incident-sla-breach").ToList();
        Assert.Equal(2, breaches.Count);
        Assert.Equal(FeedKind.TeamWarning, breaches[0].Kind);
        Assert.Equal(ObjectivePriority.Critical, breaches[0].Priority);
        Assert.Equal(ObjectivePriority.Critical, breaches[1].Priority);
        Assert.Contains("1 w dyzurze", breaches[0].Message, StringComparison.Ordinal);
        Assert.Contains("2 w dyzurze", breaches[1].Message, StringComparison.Ordinal);
        Assert.Equal(2, bridge.SlaBreaches);
    }

    [Fact]
    public void ApplyRoundState_ExposesSlaBreachesFromWire()
    {
        var bridge = new RoundWireBridge(new RoundFlowModel(), new ObjectiveTracker());
        bridge.ApplyRoundState(SlaSnap(5, true, "high", "inc.hot", 3), T0);

        Assert.Equal(3, bridge.SlaBreaches);
    }

}
