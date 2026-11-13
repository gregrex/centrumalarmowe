// Tests for the home hub projection (docs/ui/23_HOME_HUB_PROTOTYPE.md + docs/ui/20).
namespace Alarm112.Game.Scripts.UI;

public class HomeHubModelTests
{
    private static HomeMetaSnapshot Snap(
        int level = 1,
        bool active = false,
        string activeLabel = "",
        int done = 0,
        int total = 1,
        bool locked = false,
        bool coop = true,
        bool reward = false,
        string daily = "DYZUR BEZ BLEDOW") =>
        new(level, 0, 0, 0, active, activeLabel, done, total, locked, coop, reward, daily);

    [Fact]
    public void VerticalSlice_Mirror_Has_Offline_Transport_And_Warning_Status()
    {
        var hub = new HomeHubModel();
        Assert.Equal(HomeTransport.Offline, hub.Transport);
        Assert.Equal("TRYB LOKALNY - OFFLINE", hub.StatusLabel());
        Assert.True(hub.StatusIsWarning());
    }

    [Fact]
    public void TopBar_Has_Four_Cells_With_Slice_Defaults()
    {
        var hub = new HomeHubModel();
        var cells = hub.TopBar();
        Assert.Equal(4, cells.Count);
        Assert.Equal("LVL 1", cells[0].Value);
        Assert.Equal("0", cells[1].Value);
        Assert.Equal("0", cells[2].Value);
        Assert.Equal("0", cells[3].Value);
    }

    [Fact]
    public void ContinueCard_Is_Unavailable_Without_Active_Session()
    {
        var hub = new HomeHubModel();
        var card = hub.ContinueCard();
        Assert.False(card.Available);
        Assert.Equal("BRAK AKTYWNEJ ZMIANY", card.Subtitle);
    }

    [Fact]
    public void ContinueCard_Uses_Active_Session_Label_When_Present()
    {
        var hub = new HomeHubModel();
        hub.Load(Snap(active: true, activeLabel: "ZMIANA A"));
        hub.SetTransport(HomeTransport.Online);
        var card = hub.ContinueCard();
        Assert.True(card.Available);
        Assert.Equal("ZMIANA A", card.Subtitle);
    }

    [Fact]
    public void QuickPlay_Is_Always_Available()
    {
        var hub = new HomeHubModel();
        var card = hub.QuickPlayCard();
        Assert.True(card.Available);
        Assert.Equal("JEDNO MIASTO - CZTERY ROLE", card.Subtitle);
    }

    [Fact]
    public void CardGrid_Campaign_Progresses_Or_Locks()
    {
        var open = new HomeHubModel();
        var campaignOpen = open.CardGrid()[0];
        Assert.Equal("0/1", campaignOpen.StateLine);
        Assert.False(campaignOpen.Warning);

        var locked = new HomeHubModel();
        locked.Load(Snap(locked: true));
        var campaignLocked = locked.CardGrid()[0];
        Assert.Equal("ZABLOKOWANA", campaignLocked.StateLine);
        Assert.True(campaignLocked.Warning);
    }

    [Fact]
    public void CardGrid_Coop_Warns_When_Unavailable()
    {
        var hub = new HomeHubModel();
        hub.Load(Snap(coop: false));
        var coop = hub.CardGrid()[1];
        Assert.Equal("NIEDOSTEPNE", coop.StateLine);
        Assert.True(coop.Warning);
    }

    [Fact]
    public void CardGrid_Reward_Shows_Pending_State()
    {
        var hub = new HomeHubModel();
        hub.Load(Snap(reward: true));
        var reward = hub.CardGrid()[3];
        Assert.Equal("GOTOWE DO ODBIORU", reward.StateLine);
    }

    [Fact]
    public void StatusLabel_Offline_Is_Warning()
    {
        var hub = new HomeHubModel();
        hub.SetTransport(HomeTransport.Offline);
        Assert.Equal("TRYB LOKALNY - OFFLINE", hub.StatusLabel());
        Assert.True(hub.StatusIsWarning());
    }

    [Fact]
    public void StatusLabel_Prioritizes_Transport_Then_Reward_Locked_Coop_Active()
    {
        var reconnecting = new HomeHubModel();
        reconnecting.Load(Snap(reward: true, locked: true, coop: false, active: true));
        reconnecting.SetTransport(HomeTransport.Reconnecting);
        Assert.Equal("PONOWNE POLACZENIE", reconnecting.StatusLabel());

        var reward = new HomeHubModel();
        reward.Load(Snap(reward: true, locked: true, coop: false, active: true));
        reward.SetTransport(HomeTransport.Online);
        Assert.Equal("NAGRODA CZEKA", reward.StatusLabel());

        var locked = new HomeHubModel();
        locked.Load(Snap(locked: true, coop: false, active: true));
        locked.SetTransport(HomeTransport.Online);
        Assert.Equal("KAMPANIA ZABLOKOWANA", locked.StatusLabel());

        var coop = new HomeHubModel();
        coop.Load(Snap(coop: false, active: true));
        coop.SetTransport(HomeTransport.Online);
        Assert.Equal("COOP NIEDOSTEPNE", coop.StatusLabel());

        var active = new HomeHubModel();
        active.Load(Snap(active: true));
        active.SetTransport(HomeTransport.Online);
        Assert.Equal("POWROT DO ZMIANY", active.StatusLabel());
    }

    [Fact]
    public void FirstLaunch_Vs_Returning_Status()
    {
        var first = new HomeHubModel();
        first.SetTransport(HomeTransport.Online);
        Assert.Equal("PIERWSZY DYZUR", first.StatusLabel());

        var returning = new HomeHubModel();
        returning.Load(Snap(level: 2, done: 1));
        returning.SetTransport(HomeTransport.Online);
        Assert.Equal("SYSTEM GOTOWY", returning.StatusLabel());
        Assert.False(returning.StatusIsWarning());
    }

    [Fact]
    public void TransportLabel_Matches_Three_Transport_States()
    {
        var hub = new HomeHubModel();
        Assert.Equal("BACKEND - TRYB OFFLINE", hub.TransportLabel());
        hub.SetTransport(HomeTransport.Reconnecting);
        Assert.Equal("BACKEND - PONAWIAM PROBE", hub.TransportLabel());
        hub.SetTransport(HomeTransport.Online);
        Assert.Equal("BACKEND - POLACZONY", hub.TransportLabel());
    }

    [Fact]
    public void Load_Null_Keeps_Mirror_And_Version_Label_Is_Stable()
    {
        var hub = new HomeHubModel();
        hub.Load(Snap(level: 5));
        hub.Load(null);
        Assert.Equal(5, hub.Source.PlayerLevel);
        Assert.Contains("0.1.0", hub.VersionBuildLabel);
        Assert.Contains("vertical-slice", hub.VersionBuildLabel);
    }
}
