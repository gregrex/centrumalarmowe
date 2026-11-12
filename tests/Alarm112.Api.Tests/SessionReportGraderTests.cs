using Alarm112.Application.Models;
using Alarm112.Application.Services;
using Alarm112.Contracts;

namespace Alarm112.Api.Tests;

/// <summary>
/// Testy gradacji raportu po stronie serwera (v39): progi z configu + ocena liczona z telemetrii
/// zapisanego snapshotu (liczby incydentow i statusy jednostek). Reguly odzwierciedlaja klient RoundFlowModel.
/// </summary>
public sealed class SessionReportGraderTests
{
    [Fact]
    public void ResolveThresholds_NullConfig_UsesDefaults()
    {
        var t = SessionReportGrader.ResolveThresholds(null);
        Assert.Equal(900, t.GradeS);
        Assert.Equal(800, t.GradeA);
        Assert.Equal(700, t.GradeB);
        Assert.Equal(600, t.GradeC);
        Assert.Equal(900, t.Star3);
        Assert.Equal(700, t.Star2);
    }

    [Fact]
    public void ResolveThresholds_IncoherentGrades_FallsBackToDefaults()
    {
        var config = new RoundGradingConfigJson(1, new RoundGradeThresholdsJson(700, 800, 500, 400), new RoundStarThresholdsJson(650, 950));
        var t = SessionReportGrader.ResolveThresholds(config);
        Assert.Equal(900, t.GradeS);
        Assert.Equal(800, t.GradeA);
        Assert.Equal(900, t.Star3);
        Assert.Equal(700, t.Star2);
    }

    [Fact]
    public void ResolveThresholds_CoherentCustomConfig_Applied()
    {
        var config = new RoundGradingConfigJson(1, new RoundGradeThresholdsJson(950, 850, 750, 650), new RoundStarThresholdsJson(950, 650));
        var t = SessionReportGrader.ResolveThresholds(config);
        Assert.Equal(950, t.GradeS);
        Assert.Equal(850, t.GradeA);
        Assert.Equal(750, t.GradeB);
        Assert.Equal(650, t.GradeC);
        Assert.Equal(950, t.Star3);
        Assert.Equal(650, t.Star2);
    }

    [Fact]
    public void Grade_AllResolvedIntact_LetsSLetters3Stars()
    {
        var incidents = new[] { Incident("resolved"), Incident("resolved"), Incident("resolved") };
        var units = new[] { Unit("available"), Unit("dispatched") };
        var g = SessionReportGrader.Grade(incidents, units, SessionReportGrader.ResolveThresholds(null));
        Assert.Equal("S", g.Letter);
        Assert.Equal(3, g.Stars);
        Assert.Equal(1000, g.Score);
        Assert.Equal(3, g.Resolved);
    }

    [Fact]
    public void Grade_ResolvedWithEscalation_LetterA2Stars()
    {
        var incidents = new[] { Incident("resolved"), Incident("resolved"), Incident("escalated") };
        var units = new[] { Unit("available") };
        var g = SessionReportGrader.Grade(incidents, units, SessionReportGrader.ResolveThresholds(null));
        Assert.Equal("A", g.Letter);
        Assert.Equal(2, g.Stars);
        Assert.Equal(1, g.Escalated);
    }

    [Fact]
    public void Grade_HasFailedIncident_ForcesFailGrade()
    {
        var incidents = new[] { Incident("resolved"), Incident("resolved"), Incident("failed") };
        var units = new[] { Unit("available") };
        var g = SessionReportGrader.Grade(incidents, units, SessionReportGrader.ResolveThresholds(null));
        Assert.Equal("F", g.Letter);
        Assert.Equal(1, g.Failed);
    }

    [Fact]
    public void Grade_AllOpenIncidents_ForcesFailGrade()
    {
        var incidents = new[] { Incident("pending"), Incident("active"), Incident("pending") };
        var units = new[] { Unit("available") };
        var g = SessionReportGrader.Grade(incidents, units, SessionReportGrader.ResolveThresholds(null));
        Assert.Equal("F", g.Letter);
        Assert.Equal(3, g.Open);
    }

    [Fact]
    public void Grade_UnitLossesApplyPenaltyAndDropStars()
    {
        var incidents = new[] { Incident("resolved"), Incident("resolved"), Incident("resolved") };
        var units = new[] { Unit("destroyed"), Unit("lost"), Unit("available") };
        var g = SessionReportGrader.Grade(incidents, units, SessionReportGrader.ResolveThresholds(null));
        Assert.Equal(2, g.UnitLosses);
        Assert.Equal(880, g.Score);
        Assert.Equal("A", g.Letter);
        Assert.Equal(2, g.Stars);
    }

    [Fact]
    public async Task RepoConfigFile_ResolvesToDefaultThresholds()
    {
        var loader = new JsonContentBundleLoader(Path.Combine(FindSolutionRoot(), "data"));
        var config = await loader.LoadConfigAsync<RoundGradingConfigJson>("round_grading.json", default);
        var t = SessionReportGrader.ResolveThresholds(config);
        Assert.Equal(900, t.GradeS);
        Assert.Equal(800, t.GradeA);
        Assert.Equal(700, t.GradeB);
        Assert.Equal(600, t.GradeC);
        Assert.Equal(900, t.Star3);
        Assert.Equal(700, t.Star2);
    }

    [Fact]
    public void Grade_BreachUnderTwo_DeductsPenaltyAndCapsAtTwoStars()
    {
        var incidents = new[]
        {
            Incident("resolved") with { SlaBreachedAtUtc = DateTimeOffset.UtcNow },
            Incident("resolved"),
            Incident("resolved")
        };

        var g = SessionReportGrader.Grade(incidents, new[] { Unit("available") }, SessionReportGrader.ResolveThresholds(null));

        Assert.Equal(1, g.SlaBreaches);
        Assert.Equal(960, g.Score);
        Assert.Equal(2, g.Stars);
    }

    [Fact]
    public void Grade_ThreeBreaches_DropsStarsToOne()
    {
        var now = DateTimeOffset.UtcNow;
        var incidents = new[]
        {
            Incident("resolved") with { SlaBreachedAtUtc = now },
            Incident("resolved") with { SlaBreachedAtUtc = now },
            Incident("resolved") with { SlaBreachedAtUtc = now }
        };

        var g = SessionReportGrader.Grade(incidents, new[] { Unit("available") }, SessionReportGrader.ResolveThresholds(null));

        Assert.Equal(3, g.SlaBreaches);
        Assert.Equal(880, g.Score);
        Assert.Equal(1, g.Stars);
    }

    [Fact]
    public void ResolveThresholds_SlaPenalty_ConfigurableAndClamped()
    {
        Assert.Equal(SessionReportGrader.DefaultSlaPenalty, SessionReportGrader.ResolveThresholds(null).SlaPenalty);
        Assert.Equal(0, SessionReportGrader.ResolveThresholds(new RoundGradingConfigJson(1, null, null, 0)).SlaPenalty);
        Assert.Equal(SessionReportGrader.MaxSlaPenalty,
            SessionReportGrader.ResolveThresholds(new RoundGradingConfigJson(1, null, null, SessionReportGrader.MaxSlaPenalty + 10)).SlaPenalty);
    }


    [Fact]
    public void Grade_StrictSlaTolerance_OneBreachDropsStarsToOne()
    {
        var incidents = new[]
        {
            Incident("resolved") with { SlaBreachedAtUtc = DateTimeOffset.UtcNow },
            Incident("resolved"),
            Incident("resolved")
        };

        var strict = SessionReportGrader.ResolveThresholds(new RoundGradingConfigJson(1, null, null, null, 0));
        var g = SessionReportGrader.Grade(incidents, new[] { Unit("available") }, strict);

        Assert.Equal(1, g.SlaBreaches);
        Assert.Equal(960, g.Score);
        Assert.Equal(1, g.Stars);
    }

    [Fact]
    public void ResolveThresholds_SlaMaxBreachesTwoStars_ConfigurableAndClamped()
    {
        Assert.Equal(SessionReportGrader.DefaultMaxBreachesForTwoStars, SessionReportGrader.ResolveThresholds(null).MaxBreachesForTwoStars);
        Assert.Equal(0, SessionReportGrader.ResolveThresholds(new RoundGradingConfigJson(1, null, null, null, 0)).MaxBreachesForTwoStars);
        Assert.Equal(SessionReportGrader.MaxBreachesForTwoStarsCeiling,
            SessionReportGrader.ResolveThresholds(new RoundGradingConfigJson(1, null, null, null, SessionReportGrader.MaxBreachesForTwoStarsCeiling + 5)).MaxBreachesForTwoStars);
    }

    private static IncidentDto Incident(string status) =>
        new("id", "title", "Medical", "Medium", "Zone", status);

    private static DispatchUnitDto Unit(string status) =>
        new("unit", "Ambulance", status, "Zone");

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
