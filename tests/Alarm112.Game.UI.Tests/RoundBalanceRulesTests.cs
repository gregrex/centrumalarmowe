using System;
using Alarm112.Game.Scripts.Session;
using Xunit;

namespace Alarm112.Game.Tests;

public class RoundBalanceRulesTests
{
    private static string ConfigPath() => RoundBalanceRules.LocateConfigPath(AppContext.BaseDirectory)!;

    [Fact]
    public void RepoConfig_IsCoherent_AndMatchesMvpDefaults()
    {
        var loaded = RoundBalanceRules.LoadOrDefault(new[] { ConfigPath() });
        Assert.Equal(RoundBalanceThresholds.Default, loaded);
    }

    [Fact]
    public void Parse_CustomConfig_ShiftsThresholds()
    {
        var json = @"{""grades"":{""S"":950,""A"":850,""B"":750,""C"":650},""stars"":{""three"":950,""two"":750}}";
        Assert.Equal(new RoundBalanceThresholds(950, 850, 750, 650, 950, 750), RoundBalanceRules.Parse(json));
    }

    [Fact]
    public void Parse_MalformedJson_FallsBackToDefaults()
    {
        Assert.Equal(RoundBalanceThresholds.Default, RoundBalanceRules.Parse("{not json"));
    }

    [Fact]
    public void Parse_NonCoherentGrades_FallsBackToDefaults()
    {
        var json = @"{""grades"":{""S"":700,""A"":800,""B"":700,""C"":600},""stars"":{""three"":900,""two"":700}}";
        Assert.Equal(RoundBalanceThresholds.Default, RoundBalanceRules.Parse(json));
    }

    [Fact]
    public void Parse_MissingStarsSection_FallsBackToDefaults()
    {
        var json = @"{""grades"":{""S"":900,""A"":800,""B"":700,""C"":600}}";
        Assert.Equal(RoundBalanceThresholds.Default, RoundBalanceRules.Parse(json));
    }

    [Fact]
    public void Round_UsesCustomGradeThresholds()
    {
        var flow = new RoundFlowModel(new RoundBalanceThresholds(850, 800, 700, 600, 900, 700));
        flow.Start("seed-b");
        flow.BeginActive();
        flow.BeginRecovery();
        var inputs = new GradingInputs(860, 4, 4, 0, 0, true, 1);
        flow.Finish(inputs);
        Assert.Equal(850, flow.Balance.GradeS);
        Assert.Equal('S', flow.Grade!.Letter);
        Assert.Equal('A', RoundFlowModel.ComputeGrade(inputs, RoundOutcome.Success).Letter);
    }

    [Fact]
    public void Round_UsesCustomStarThresholds()
    {
        var flow = new RoundFlowModel(new RoundBalanceThresholds(900, 800, 700, 600, 750, 600));
        flow.Start("seed-c");
        flow.BeginActive();
        flow.BeginRecovery();
        var inputs = new GradingInputs(780, 4, 4, 0, 0, true, 1);
        flow.Finish(inputs);
        Assert.Equal(3, flow.Grade!.Stars);
        Assert.Equal(2, RoundFlowModel.ComputeGrade(inputs, RoundOutcome.Success).Stars);
    }

    [Fact]
    public void Parse_ReadsSlaKnobs_FromContent()
    {
        var json = @"{""grades"":{""S"":900,""A"":800,""B"":700,""C"":600},""stars"":{""three"":900,""two"":700},""slaPenalty"":60,""slaMaxBreachesTwoStars"":3}";
        Assert.Equal(new RoundBalanceThresholds(900, 800, 700, 600, 900, 700, 60, 3), RoundBalanceRules.Parse(json));
    }

    [Fact]
    public void Parse_OutOfRangeSlaKnobs_AreClamped()
    {
        var json = @"{""grades"":{""S"":900,""A"":800,""B"":700,""C"":600},""stars"":{""three"":900,""two"":700},""slaPenalty"":900,""slaMaxBreachesTwoStars"":-3}";
        var parsed = RoundBalanceRules.Parse(json);
        Assert.Equal(RoundBalanceRules.SlaPenaltyCeiling, parsed.SlaPenalty);
        Assert.Equal(0, parsed.MaxBreachesTwoStars);
    }

    [Fact]
    public void Parse_SlaKnobsMissing_KeepServerDefaults()
    {
        var json = @"{""grades"":{""S"":950,""A"":850,""B"":750,""C"":650},""stars"":{""three"":950,""two"":750}}";
        var parsed = RoundBalanceRules.Parse(json);
        Assert.Equal(RoundBalanceRules.DefaultSlaPenalty, parsed.SlaPenalty);
        Assert.Equal(RoundBalanceRules.DefaultMaxBreachesTwoStars, parsed.MaxBreachesTwoStars);
    }
}
