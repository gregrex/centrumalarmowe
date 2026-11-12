// Tests for the one shared city pressure presentation used by every HUD renderer (docs/ui/22, docs/ui/49).
namespace Alarm112.Game.Scripts.UI;

public class CityPressurePresentationTests
{
    [Fact]
    public void Label_KnownBands_MapToPolishQualifiers()
    {
        Assert.Equal("STABILNE", CityPressurePresentation.Label(CityPressurePresentation.BandStable));
        Assert.Equal("PODWYZSZONE", CityPressurePresentation.Label(CityPressurePresentation.BandElevated));
        Assert.Equal("KRYTYCZNE", CityPressurePresentation.Label(CityPressurePresentation.BandCritical));
        Assert.Equal("KRYSYS", CityPressurePresentation.Label(CityPressurePresentation.BandCollapseRisk));
    }

    [Fact]
    public void Label_MissingOrUnknownBand_ReadsStableButKeepsTheWireValue()
    {
        Assert.Equal("STABILNE", CityPressurePresentation.Label(null));
        Assert.Equal("STABILNE", CityPressurePresentation.Label("   "));
        Assert.Equal("STABILNE", CityPressurePresentation.Label("pressure.ghost"));
        Assert.Equal("pressure.ghost", CityPressurePresentation.Normalize("pressure.ghost"));
        Assert.Equal(CityPressurePresentation.BandStable, CityPressurePresentation.Normalize("   "));
    }

    [Fact]
    public void Badge_ClampsValueAndUsesTheBandQualifier()
    {
        Assert.Equal("MIASTO: KRYTYCZNE 0%", CityPressurePresentation.Badge(-5, CityPressurePresentation.BandCritical));
        Assert.Equal("MIASTO: KRYTYCZNE 100%", CityPressurePresentation.Badge(140, CityPressurePresentation.BandCritical));
        Assert.Equal("MIASTO: PODWYZSZONE 33%", CityPressurePresentation.Badge(33, "pressure.elevated"));
    }

    [Fact]
    public void LiveRouteRenderer_BadgeFollowsTheWireBandNotNumericThresholds()
    {
        var live = new LiveRouteRenderer();

        live.SetCityPressure(49, "pressure.collapse_risk");
        Assert.Equal("MIASTO: KRYSYS 49%", live.CityPressureBadge);

        live.SetCityPressure(95, "pressure.stable");
        Assert.Equal("MIASTO: STABILNE 95%", live.CityPressureBadge);
        Assert.Contains("MIASTO: STABILNE 95%", live.TopBarText);
    }

    [Fact]
    public void LiveRouteRenderer_MissingBand_DefaultsToStable()
    {
        var live = new LiveRouteRenderer();

        live.SetCityPressure(60);

        Assert.Equal(CityPressurePresentation.BandStable, live.CityPressureBand);
        Assert.Equal("MIASTO: STABILNE 60%", live.CityPressureBadge);
    }

    [Fact]
    public void ShiftHud_And_LiveRouteRenderer_ShowIdenticalBadges()
    {
        var hud = new ShiftHudModel();
        var live = new LiveRouteRenderer();

        hud.SetCityPressure(57, "pressure.critical");
        live.SetCityPressure(57, "pressure.critical");

        Assert.Equal(hud.CityPressureText, live.CityPressureBadge);
    }
}
