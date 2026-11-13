using System;
using System.Linq;
using Alarm112.Game.Scripts.Session;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public class RoundReportModelTests
{
    private static RoundFlowModel Finished(GradingInputs inputs)
    {
        var flow = new RoundFlowModel();
        flow.Start("seed-1");
        flow.BeginActive();
        flow.BeginRecovery();
        flow.Finish(inputs);
        return flow;
    }

    [Fact]
    public void Build_Success_PopulatesGradeStarsAndForwardCtas()
    {
        var inputs = new GradingInputs(900, 3, 3, 0, 0, true, 1);
        var model = new RoundReportModel();
        model.Build(Finished(inputs));

        Assert.True(model.IsReady);
        Assert.Equal("Ocena: S", model.GradeLabel);
        Assert.Equal("\u2605\u2605\u2605", model.StarsText);
        Assert.Equal("Misja wykonana", model.OutcomeLabel);
        Assert.Empty(model.FailureLines);
        Assert.Equal(new[] { MissionCta.NextMission, MissionCta.Home }, model.Ctas);
        Assert.Equal(new[] { "Nastepna misja", "Menu glowne" }, model.CtaLabels);
    }

    [Fact]
    public void Build_Fail_PopulatesFailuresAdviceAndRetryCtas()
    {
        var inputs = new GradingInputs(0, 0, 3, 0, 0, false, 0)
        {
            FailBranches = new[] { FailReason.WrongPrioritization },
        };
        var model = new RoundReportModel();
        model.Build(Finished(inputs));

        Assert.True(model.IsReady);
        Assert.Equal("Ocena: F", model.GradeLabel);
        Assert.Equal("\u2606\u2606\u2606", model.StarsText);
        Assert.Equal("Misja nieudana", model.OutcomeLabel);
        Assert.Contains("zla priorytetyzacja", model.FailureLines);
        Assert.False(string.IsNullOrWhiteSpace(model.Advice));
        Assert.Contains(MissionCta.Retry, model.Ctas);
    }

    [Fact]
    public void Build_Partial_OffersRetryAndNextMission()
    {
        var inputs = new GradingInputs(750, 2, 3, 0, 0, true, 0);
        var model = new RoundReportModel();
        model.Build(Finished(inputs));

        Assert.True(model.IsReady);
        Assert.Equal("Ocena: B", model.GradeLabel);
        Assert.Equal("Czesciowy sukces", model.OutcomeLabel);
        Assert.Contains(MissionCta.Retry, model.Ctas);
        Assert.Contains(MissionCta.NextMission, model.Ctas);
    }

    [Fact]
    public void Build_NotReady_WhenRoundNotInSummary()
    {
        var flow = new RoundFlowModel();
        flow.Start("seed-2");
        var model = new RoundReportModel();
        model.Build(flow);

        Assert.False(model.IsReady);
        Assert.Empty(model.CtaLabels);
        Assert.Equal("", model.GradeLabel);
    }

    [Fact]
    public void Helpers_StarsAndCtaLabels_AreConsistent()
    {
        Assert.Equal("\u2605\u2605\u2606", RoundReportModel.FormatStars(2));
        Assert.Equal("\u2606\u2606\u2606", RoundReportModel.FormatStars(-1));
        Assert.Equal("\u2605\u2605\u2605", RoundReportModel.FormatStars(9));
        foreach (MissionCta cta in Enum.GetValues<MissionCta>())
            Assert.False(string.IsNullOrWhiteSpace(RoundReportModel.Label(cta)));
    }

    [Fact]
    public void Build_SlaBreaches_AddPenaltyAndLimitLines()
    {
        var inputs = new GradingInputs(780, 3, 3, 0, 0, true, 0, SlaBreaches: 3);
        var model = new RoundReportModel();
        model.Build(Finished(inputs));

        Assert.Equal(2, model.MetricLines.Count);
        Assert.Equal("SLA: 3 naruszenia (-120 pkt)", model.MetricLines[0]);
        Assert.Equal("Limit SLA 2 przekroczony - 1 gwiazdka", model.MetricLines[1]);
        Assert.Equal(1, model.StarsText.Count(c => c == '★'));
    }

    [Fact]
    public void Build_NoSlaBreaches_SingleCleanLine()
    {
        var model = new RoundReportModel();
        model.Build(Finished(new GradingInputs(900, 3, 3, 0, 0, true, 1)));

        Assert.Equal(new[] { "SLA: 0 naruszen - pelne punkty" }, model.MetricLines);
    }

    [Fact]
    public void Build_SlaLines_ClearOutsideSummary()
    {
        var model = new RoundReportModel();
        model.Build(Finished(new GradingInputs(700, 3, 3, 0, 0, true, 0, SlaBreaches: 1)));
        Assert.Equal("SLA: 1 naruszenie (-40 pkt)", model.MetricLines[0]);

        var flow = new RoundFlowModel();
        flow.Start("seed-3");
        model.Build(flow);
        Assert.Empty(model.MetricLines);
    }

    [Fact]
    public void BreachWord_UsesPolishPluralForms()
    {
        Assert.Equal("naruszenie", RoundReportModel.BreachWord(1));
        Assert.Equal("naruszenia", RoundReportModel.BreachWord(2));
        Assert.Equal("naruszen", RoundReportModel.BreachWord(5));
        Assert.Equal("naruszen", RoundReportModel.BreachWord(12));
        Assert.Equal("naruszenia", RoundReportModel.BreachWord(22));
    }

    [Fact]
    public void Build_Narrative_ProducesHighlightLines()
    {
        var flow = new RoundFlowModel();
        flow.Start("n1");
        flow.BeginActive();
        flow.BeginRecovery();
        flow.FinishWithServerGrade(new RoundGrade('A', 3, RoundOutcome.Success, null), 0,
            "Szybkie rozdzielenie sil", "Pozna reakcja na eskalacje");

        var model = new RoundReportModel();
        model.Build(flow);

        Assert.Equal(new[]
        {
            "NAJLEPSZY MOMENT: Szybkie rozdzielenie sil",
            "NAJWEKSZE RYZYKO: Pozna reakcja na eskalacje"
        }, model.HighlightLines);
    }

    [Fact]
    public void Build_NoNarrative_HighlightsEmpty()
    {
        var model = new RoundReportModel();
        model.Build(Finished(new GradingInputs(900, 3, 3, 0, 0, true, 1)));
        Assert.Empty(model.HighlightLines);
    }
}
