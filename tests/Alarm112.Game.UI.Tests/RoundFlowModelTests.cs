using System;
using System.Linq;
using Alarm112.Game.Scripts.Session;
using Xunit;

namespace Alarm112.Game.Tests;

public class RoundFlowModelTests
{
    [Fact]
    public void Start_EntersCountdown_ResetsPriorState()
    {
        var m = new RoundFlowModel();
        m.Start("seed-1");
        Assert.Equal(RoundPhase.Countdown, m.Phase);
        Assert.Equal("seed-1", m.Seed);
        Assert.Equal(RoundOutcome.None, m.Outcome);
    }

    [Fact]
    public void PhaseTransitions_EnforceOrder()
    {
        var m = new RoundFlowModel();
        m.Start("s");
        Assert.False(m.BeginRecovery());        // za wczesnie
        Assert.True(m.BeginActive());
        Assert.True(m.BeginRecovery());
        Assert.Equal(RoundPhase.Recovery, m.Phase);
    }

    [Fact]
    public void Finish_WhenAllObjectivesDone_IsSuccess()
    {
        var m = new RoundFlowModel();
        m.Start("s"); m.BeginActive(); m.BeginRecovery();
        var g = m.Finish(new GradingInputs(920, 4, 4, 0, 0, true, 1));
        Assert.Equal(RoundOutcome.Success, g.Outcome);
        Assert.Equal(RoundPhase.Summary, m.Phase);
        Assert.Equal('S', g.Letter);
        Assert.Equal(3, g.Stars);
    }

    [Fact]
    public void Finish_Partial_WhenSomeObjectivesDone()
    {
        var m = new RoundFlowModel();
        m.Start("s"); m.BeginActive(); m.BeginRecovery();
        var g = m.Finish(new GradingInputs(720, 2, 4, 1, 1, true, 0));
        Assert.Equal(RoundOutcome.Partial, g.Outcome);
        Assert.Equal(2, g.Stars);
        Assert.Equal('B', g.Letter);
    }

    [Fact]
    public void Finish_Fail_OnCriticalBranch()
    {
        var m = new RoundFlowModel();
        m.Start("s"); m.BeginActive(); m.BeginRecovery();
        var inputs = new GradingInputs(500, 2, 4, 3, 2, false, 0)
        {
            FailBranches = new[] { FailReason.ObjectiveCritical }
        };
        var g = m.Finish(inputs);
        Assert.Equal(RoundOutcome.Fail, g.Outcome);
        Assert.Equal('F', g.Letter);
        Assert.Equal(0, g.Stars);
        Assert.NotNull(g.RetryAdvice);
    }

    [Fact]
    public void AllowedCtas_DependOnOutcome()
    {
        var m = new RoundFlowModel();
        m.Start("s"); m.BeginActive(); m.BeginRecovery();
        m.Finish(new GradingInputs(920, 4, 4, 0, 0, true, 1));
        var success = m.AllowedCtas();
        Assert.Contains(MissionCta.NextMission, success);
        Assert.DoesNotContain(MissionCta.Retry, success);

        var f = new RoundFlowModel();
        f.Start("s"); f.BeginActive(); f.BeginRecovery();
        f.Finish(new GradingInputs(400, 0, 4, 4, 3, false, 0)
        {
            FailBranches = new[] { FailReason.Timer }
        });
        var fail = f.AllowedCtas();
        Assert.Contains(MissionCta.Retry, fail);
        Assert.DoesNotContain(MissionCta.NextMission, fail);
    }

    [Fact]
    public void RegisterFailBranch_DedupsAndOrdersTop3()
    {
        var m = new RoundFlowModel();
        m.RegisterFailBranch(FailReason.Timer);
        m.RegisterFailBranch(FailReason.Timer);
        m.RegisterFailBranch(FailReason.CascadingOverload);
        Assert.Equal(2, m.FailBranches.Count);
        Assert.Equal(new[] { FailReason.Timer, FailReason.CascadingOverload }, m.TopFailures());
        Assert.Equal(2, m.RetryHints().Count);
    }

    [Fact]
    public void Retry_ReusesSeedWithVariant()
    {
        var m = new RoundFlowModel();
        m.Start("seed-x", variant: false);
        m.BeginActive(); m.BeginRecovery();
        m.Finish(new GradingInputs(300, 0, 4, 5, 4, false, 0)
        {
            FailBranches = new[] { FailReason.Timer }
        });
        m.Retry(useVariant: true);
        Assert.Equal(RoundPhase.Countdown, m.Phase);
        Assert.Equal("seed-x", m.Seed);
        Assert.True(m.Variant);
        Assert.Empty(m.FailBranches);
    }

    [Fact]
    public void FinishWithServerGrade_AppliesServerOutcome()
    {
        var m = new RoundFlowModel();
        m.Start("s"); m.BeginActive(); m.BeginRecovery();
        var g = m.FinishWithServerGrade(new RoundGrade('A', 2, RoundOutcome.Partial, null));
        Assert.Equal(RoundOutcome.Partial, m.Outcome);
        Assert.Equal('A', g.Letter);
        Assert.Equal(RoundPhase.Summary, m.Phase);
    }

    [Fact]
    public void Finish_BeforeRecovery_Throws()
    {
        var m = new RoundFlowModel();
        m.Start("s");
        Assert.Throws<InvalidOperationException>(
            () => m.Finish(new GradingInputs(900, 4, 4, 0, 0, true, 1)));
    }

    [Fact]
    public void Grade_Star1_WhenLowScoreButNotFail()
    {
        var i = new GradingInputs(650, 2, 4, 1, 1, false, 0);
        var outcome = RoundFlowModel.ComputeOutcome(i);
        var g = RoundFlowModel.ComputeGrade(i, outcome);
        Assert.Equal(RoundOutcome.Partial, outcome);
        Assert.Equal(1, g.Stars);
        Assert.Equal('C', g.Letter);
    }

    [Fact]
    public void Grade_Star3_BlockedBySlaBreach()
    {
        var clean = new GradingInputs(920, 4, 4, 0, 0, true, 1);
        var breached = new GradingInputs(920, 4, 4, 0, 0, true, 1, SlaBreaches: 1);
        Assert.Equal(3, RoundFlowModel.ComputeGrade(clean, RoundOutcome.Success).Stars);
        Assert.Equal(2, RoundFlowModel.ComputeGrade(breached, RoundOutcome.Success).Stars);
    }

    [Fact]
    public void Grade_Star2_BlockedAboveBreachLimit()
    {
        var balance = new RoundBalanceThresholds(900, 800, 700, 600, 900, 700, SlaPenalty: 50, MaxBreachesTwoStars: 2);
        var within = new GradingInputs(780, 4, 4, 0, 0, true, 0, SlaBreaches: 2);
        var over = new GradingInputs(780, 4, 4, 0, 0, true, 0, SlaBreaches: 3);
        Assert.Equal(2, RoundFlowModel.ComputeGrade(within, RoundOutcome.Partial, balance).Stars);
        Assert.Equal(1, RoundFlowModel.ComputeGrade(over, RoundOutcome.Partial, balance).Stars);
    }

    [Fact]
    public void SlaPenalty_PointsFollowContentKnob()
    {
        var balance = new RoundBalanceThresholds(900, 800, 700, 600, 900, 700, SlaPenalty: 50);
        Assert.Equal(150, RoundFlowModel.ComputeSlaPenalty(3, balance));
        Assert.Equal(0, RoundFlowModel.ComputeSlaPenalty(-4, balance));
    }

    [Fact]
    public void Finish_StoresBreaches_AndServerGradeOverwritesThem()
    {
        var m = new RoundFlowModel();
        m.Start("s"); m.BeginActive(); m.BeginRecovery();
        m.Finish(new GradingInputs(780, 4, 4, 0, 0, true, 0, SlaBreaches: 2));
        Assert.Equal(2, m.SlaBreaches);
        Assert.Equal(80, m.SlaPenalty);
        m.Retry(useVariant: false);
        Assert.Equal(0, m.SlaBreaches);
        m.BeginActive(); m.BeginRecovery();
        m.FinishWithServerGrade(new RoundGrade('B', 1, RoundOutcome.Partial, null), slaBreaches: 5);
        Assert.Equal(5, m.SlaBreaches);
        Assert.Equal(200, m.SlaPenalty);
    }

    [Fact]
    public void FinishWithServerGrade_TrimsNarrative_AndStartClearsIt()
    {
        var m = new RoundFlowModel();
        m.Start("s"); m.BeginActive(); m.BeginRecovery();
        m.FinishWithServerGrade(new RoundGrade('A', 3, RoundOutcome.Success, null), 0, "  Top  ", "");
        Assert.Equal("Top", m.BestMoment);
        Assert.Null(m.BiggestRisk);

        m.Retry(useVariant: false);
        m.BeginActive(); m.BeginRecovery();
        m.FinishWithServerGrade(new RoundGrade('A', 3, RoundOutcome.Success, null));
        Assert.Null(m.BestMoment);
        Assert.Null(m.BiggestRisk);
    }
}
