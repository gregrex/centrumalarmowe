// Tests for the engine-free map marker selection model (docs/ui/12, docs/ui/41). Fixtures build the
// same MapMarkerView records that RuntimeMapPresentation produces from the wire, never the renderer.
namespace Alarm112.Game.Scripts.UI;

public class MapMarkerSelectionTests
{
    private static MapMarkerView Incident(string id, double x, double y, bool critical = false) =>
        new(RuntimeMapPresentation.MarkerIncident, id, "POZAR", "W KOLEJCE / NISKIE", "n1", x, y, critical);

    private static MapMarkerView Unit(string id, double x, double y, bool bot = false) =>
        new(RuntimeMapPresentation.MarkerUnit, id, "R-01", "DOSTEPNA", "n1", x, y, bot);

    [Fact]
    public void ResolveNearestMarker_NullOrEmpty_ReturnsMinusOne()
    {
        Assert.Equal(-1, MapMarkerSelection.ResolveNearestMarker(null, 0.5, 0.5));
        Assert.Equal(-1, MapMarkerSelection.ResolveNearestMarker(new List<MapMarkerView>(), 0.5, 0.5));
    }

    [Fact]
    public void ResolveNearestMarker_TapOnMarker_ReturnsIt()
    {
        var markers = new List<MapMarkerView> { Incident("inc-1", 0.40, 0.60) };
        Assert.Equal(0, MapMarkerSelection.ResolveNearestMarker(markers, 0.41, 0.59));
    }

    [Fact]
    public void ResolveNearestMarker_TapOutsideTolerance_ReturnsMinusOne()
    {
        var markers = new List<MapMarkerView> { Incident("inc-1", 0.40, 0.60) };
        Assert.Equal(-1, MapMarkerSelection.ResolveNearestMarker(markers, 0.90, 0.10));
    }

    [Fact]
    public void ResolveNearestMarker_TwoMarkersInReach_PicksTheCloser()
    {
        var markers = new List<MapMarkerView> { Incident("far", 0.55, 0.50), Incident("near", 0.51, 0.50) };
        Assert.Equal(1, MapMarkerSelection.ResolveNearestMarker(markers, 0.50, 0.50));
    }

    [Fact]
    public void ResolveNearestMarker_EqualDistance_PicksTheLowerIndex()
    {
        var markers = new List<MapMarkerView> { Incident("a", 0.50, 0.48), Incident("b", 0.50, 0.52) };
        Assert.Equal(0, MapMarkerSelection.ResolveNearestMarker(markers, 0.50, 0.50));
    }

    [Fact]
    public void ResolveNearestMarker_NegativeTolerance_ClampedToExactHitOnly()
    {
        var markers = new List<MapMarkerView> { Incident("inc-1", 0.40, 0.60) };
        Assert.Equal(0, MapMarkerSelection.ResolveNearestMarker(markers, 0.40, 0.60, -1d));
        Assert.Equal(-1, MapMarkerSelection.ResolveNearestMarker(markers, 0.401, 0.60, -1d));
    }

    [Fact]
    public void ResolveMarkerAt_ReturnsMarkerOrNull()
    {
        var markers = new List<MapMarkerView> { Incident("inc-1", 0.40, 0.60) };
        Assert.Equal("inc-1", MapMarkerSelection.ResolveMarkerAt(markers, 0.41, 0.61)?.EntityId);
        Assert.Null(MapMarkerSelection.ResolveMarkerAt(markers, 0.10, 0.10));
    }

    [Fact]
    public void IsPresent_FindsEntityAndTreatsMissingOrNullAsAbsent()
    {
        var markers = new List<MapMarkerView> { Incident("inc-1", 0.40, 0.60), Unit("u-9", 0.30, 0.30) };
        Assert.True(MapMarkerSelection.IsPresent(markers, "u-9"));
        Assert.False(MapMarkerSelection.IsPresent(markers, "gone"));
        Assert.False(MapMarkerSelection.IsPresent(null, "inc-1"));
        Assert.False(MapMarkerSelection.IsPresent(markers, "  "));
    }

    [Fact]
    public void BuildCard_Null_ReturnsNull()
    {
        Assert.Null(MapMarkerSelection.BuildCard(null));
    }

    [Fact]
    public void BuildCard_CarriesIdentityAndStateFromTheMarker()
    {
        var card = MapMarkerSelection.BuildCard(Incident("inc-1", 0.4, 0.6));
        Assert.NotNull(card);
        Assert.Equal(RuntimeMapPresentation.MarkerIncident, card!.Kind);
        Assert.Equal("inc-1", card.EntityId);
        Assert.Equal("POZAR", card.Title);
        Assert.Equal("W KOLEJCE / NISKIE", card.StateLine);
    }

    [Fact]
    public void BuildCard_CriticalIncident_HasCriticalBadgeAndUrgentHint()
    {
        var card = MapMarkerSelection.BuildCard(Incident("inc-1", 0.4, 0.6, critical: true));
        Assert.Equal("POZIOM KRYTYCZNY", card!.BadgeLine);
        Assert.Contains("NATYCHMIAST", card.HintLine);
    }

    [Fact]
    public void BuildCard_PlainIncident_HasDispatchHint()
    {
        var card = MapMarkerSelection.BuildCard(Incident("inc-1", 0.4, 0.6, critical: false));
        Assert.Equal("POZIOM ZGLOSZENIA", card!.BadgeLine);
        Assert.Contains("WYSLIJ POMOC", card.HintLine);
    }

    [Fact]
    public void BuildCard_BotUnit_LabelsTeamAndBotBadge()
    {
        var card = MapMarkerSelection.BuildCard(Unit("u-9", 0.3, 0.3, bot: true));
        Assert.Equal("ZESPOL R-01", card!.Title);
        Assert.Equal("W ZESPOLE BOT AI", card.BadgeLine);
        Assert.Contains("PRZYPISAC ZADANIE", card.HintLine);
    }

    [Fact]
    public void BuildCard_HumanUnit_HasServiceBadge()
    {
        var card = MapMarkerSelection.BuildCard(Unit("u-9", 0.3, 0.3, bot: false));
        Assert.Equal("W ZESPOLE SLUZBY", card!.BadgeLine);
    }

    [Fact]
    public void StatusStrip_CountsOnlyExistingMarkers()
    {
        var markers = new List<MapMarkerView>
        {
            Incident("i1", 0.2, 0.2, critical: true),
            Incident("i2", 0.3, 0.3, critical: false),
            Unit("u1", 0.4, 0.4, bot: true),
            Unit("u2", 0.5, 0.5, bot: false),
        };
        Assert.Equal("ZGLOSZENIA 2  KRYTYCZNE 1  ZESPOLY 2  BOTY 1", MapMarkerSelection.StatusStrip(markers));
    }

    [Fact]
    public void StatusStrip_NullOrEmpty_ReadsAllZero()
    {
        Assert.Equal("ZGLOSZENIA 0  KRYTYCZNE 0  ZESPOLY 0  BOTY 0", MapMarkerSelection.StatusStrip(null));
        Assert.Equal("ZGLOSZENIA 0  KRYTYCZNE 0  ZESPOLY 0  BOTY 0", MapMarkerSelection.StatusStrip(new List<MapMarkerView>()));
    }
}

