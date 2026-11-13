// Tests for the mission-briefing projection (docs/ui/33). The model mirrors the server slice
// content (mission-briefing.v1.json) and maps content keys to Polish labels; it never invents
// facts and never blanks an unknown key. There is no briefing transport on the client wire yet,
// so the VerticalSlice mirror is the honest source until GET /api/mission-briefing/localized lands.
namespace Alarm112.Game.Scripts.UI;

public class ScenarioBriefModelTests
{
    [Fact]
    public void VerticalSlice_MirrorsServerContent()
    {
        var m = new ScenarioBriefModel();
        Assert.Equal("mission.01.03", m.MissionId);
        Assert.Equal("WYSOKI", m.DifficultyLabel);
        Assert.True(m.DifficultyIsHard);
        Assert.Equal("BURZA", m.WeatherLabel);
        Assert.Equal("NOC", m.TimeLabel);
        Assert.Equal("OK. 14 MIN", m.EstimatedLabel);
        Assert.Equal("BURZLIWA NOC", m.Title);
    }

    [Fact]
    public void Objectives_MapToPolishLines()
    {
        var m = new ScenarioBriefModel();
        Assert.Equal(new[] { "Utrzymaj czas reakcji", "Wlasciwa priorytetyzacja", "Ogranicz straty" },
            m.PrimaryObjectiveLines);
        Assert.Equal(new[] { "Zero strat jednostek", "Utrzymaj stabilnosc miasta" },
            m.SecondaryObjectiveLines);
        Assert.True(m.HasSecondaryObjectives);
    }

    [Fact]
    public void Risks_Hotspots_Units_MapToPolish()
    {
        var m = new ScenarioBriefModel();
        Assert.Contains("Zalane trasy dojazdu", m.RiskLines);
        Assert.Contains("Zachodni most", m.HotspotLines);
        Assert.Contains("ZRM ALPHA", m.UnitChips);
        Assert.True(m.HotspotsPresent);
    }

    [Fact]
    public void RecommendedRoleChips_UseRoleHudTitles()
    {
        var m = new ScenarioBriefModel();
        var chips = m.RecommendedRoleChips;
        Assert.Equal(2, chips.Count);
        Assert.Contains("DYSPOZYTOR", chips);
    }

    [Fact]
    public void Speaker_Present_WithKnownLine()
    {
        var m = new ScenarioBriefModel();
        Assert.True(m.HasSpeaker);
        Assert.Contains("Dowodio", m.SpeakerLine);
    }

    [Fact]
    public void HeroSummary_JoinsWeatherTimeLength()
    {
        var m = new ScenarioBriefModel();
        Assert.Equal("BURZA  \u2022  NOC  \u2022  OK. 14 MIN", m.HeroSummary);
    }

    [Fact]
    public void UnknownKeys_FallBackToRawKeyNeverBlank()
    {
        Assert.Equal("COS_INNEGO", ScenarioBriefModel.ObjectiveLabel("cos_innego"));
        Assert.Equal("COS_INNEGO", ScenarioBriefModel.RiskLabel("cos_innego"));
        Assert.Equal("NIEZNANE", ScenarioBriefModel.MapDifficulty(""));
        Assert.Equal("POGODNIE", ScenarioBriefModel.MapWeather("clear"));
    }

    [Fact]
    public void Load_Null_KeepsCurrentMirror()
    {
        var m = new ScenarioBriefModel();
        m.Load(null);
        Assert.Equal("mission.01.03", m.MissionId);
    }

    [Fact]
    public void Load_AltSource_ReprojectsEverySection()
    {
        var alt = new MissionBriefSource(
            "mission.02.01", "mission.02.01.title", "low", 6, "clear", "day",
            new[] { "obj.keep_response_time" }, new string[0], new string[0],
            new[] { "operator" }, new string[0], string.Empty, string.Empty, new string[0]);
        var m = new ScenarioBriefModel();
        m.Load(alt);
        Assert.Equal("NISKI", m.DifficultyLabel);
        Assert.False(m.DifficultyIsHard);
        Assert.Equal("POGODNIE  \u2022  DZIEN  \u2022  OK. 6 MIN", m.HeroSummary);
        Assert.False(m.HasSecondaryObjectives);
        Assert.False(m.HasSpeaker);
        Assert.False(m.HotspotsPresent);
        Assert.Single(m.PrimaryObjectiveLines);
        Assert.Equal("mission.02.01.title", m.Title);
        Assert.Equal("Dowodio: sluhy w gotowosci.", m.SpeakerLine);
    }

    [Fact]
    public void EstimatedLabel_ZeroMinutes_IsUnknown()
    {
        Assert.Equal("CZAS NIEZNANY", ScenarioBriefModel.MapEstimated(0));
    }
}
