// Home hub projection for the vertical slice (docs/ui/23_HOME_HUB_PROTOTYPE.md + docs/ui/20).
// Autorytet: liczby mety (poziom/XP/waluty/sygnaly) naleza do serwera meta/progression (docs/ui/20).
// Klient tylko projektuje uklad (top-bar, hero, siatka kart, status). VerticalSlice() to wierny mirror MVP.
using System.Collections.Generic;
using System.Globalization;

namespace Alarm112.Game.Scripts.UI;

public enum HomeTransport { Offline, Reconnecting, Online }

public sealed record HomeMetaSnapshot(
    int PlayerLevel,
    int XpTotal,
    int Currency,
    int Notifications,
    bool HasActiveSession,
    string ActiveSessionLabel,
    int CampaignCompleted,
    int CampaignTotal,
    bool CampaignLocked,
    bool CoopAvailable,
    bool RewardPending,
    string DailyChallengeSummary)
{
    public static HomeMetaSnapshot VerticalSlice() =>
        new(1, 0, 0, 0, false, string.Empty, 0, 1, false, true, false, "DYZUR BEZ BLEDOW");
}

public sealed record HomeCell(string Label, string Value);

public sealed record HeroCard(string Id, string Title, string Subtitle, bool Available);

public sealed record HomeCard(string Id, string Title, string StateLine, bool Warning);

public sealed class HomeHubModel
{
    public const string Title = "112";
    public const string Subtitle = "CENTRUM ALARMOWE";
    public const string Tagline = "CENTRUM OPERACYJNE";
    public const string VersionLabel = "0.1.0";
    public const string BuildLabel = "vertical-slice";

    private HomeMetaSnapshot _source = HomeMetaSnapshot.VerticalSlice();
    private HomeTransport _transport = HomeTransport.Offline;

    public HomeMetaSnapshot Source => _source;
    public HomeTransport Transport => _transport;

    public void Load(HomeMetaSnapshot? source)
    {
        if (source is not null)
            _source = source;
    }

    public void SetTransport(HomeTransport transport) => _transport = transport;

    public string VersionBuildLabel => "BUILD " + VersionLabel + " " + BuildLabel;

    public IReadOnlyList<HomeCell> TopBar() => new[]
    {
        new HomeCell("POZIOM", "LVL " + Num(_source.PlayerLevel)),
        new HomeCell("XP", Num(_source.XpTotal)),
        new HomeCell("WALUTY", Num(_source.Currency)),
        new HomeCell("SYGNALY", Num(_source.Notifications)),
    };

    public HeroCard ContinueCard() =>
        new(
            "continue-session",
            "KONTYNUUJ DYZUR",
            _source.HasActiveSession && !string.IsNullOrWhiteSpace(_source.ActiveSessionLabel)
                ? _source.ActiveSessionLabel
                : "BRAK AKTYWNEJ ZMIANY",
            _source.HasActiveSession);

    public HeroCard QuickPlayCard() =>
        new("quick-play", "SZYBKI DYZUR", "JEDNO MIASTO - CZTERY ROLE", true);

    public IReadOnlyList<HomeCard> CardGrid()
    {
        var campaignWarn = _source.CampaignLocked || _source.CampaignTotal <= 0;
        var campaignState = _source.CampaignLocked
            ? "ZABLOKOWANA"
            : Num(_source.CampaignCompleted) + "/" + Num(_source.CampaignTotal);
        var coopState = _source.CoopAvailable ? "BOTY GOTOWE" : "NIEDOSTEPNE";
        var dailyState = string.IsNullOrWhiteSpace(_source.DailyChallengeSummary)
            ? "BRAK"
            : _source.DailyChallengeSummary;
        var rewardState = _source.RewardPending ? "GOTOWE DO ODBIORU" : "BRAK";
        return new[]
        {
            new HomeCard("campaign-progress", "KAMPANIA", campaignState, campaignWarn),
            new HomeCard("coop-party", "COOP", coopState, !_source.CoopAvailable),
            new HomeCard("daily-challenge", "WYZWANIE DNIA", dailyState, false),
            new HomeCard("reward-inbox", "NAGRODY", rewardState, false),
        };
    }

    public string StatusLabel()
    {
        if (_transport == HomeTransport.Reconnecting)
            return "PONOWNE POLACZENIE";
        if (_transport == HomeTransport.Offline)
            return "TRYB LOKALNY - OFFLINE";
        if (_source.RewardPending)
            return "NAGRODA CZEKA";
        if (_source.CampaignLocked)
            return "KAMPANIA ZABLOKOWANA";
        if (!_source.CoopAvailable)
            return "COOP NIEDOSTEPNE";
        if (_source.HasActiveSession)
            return "POWROT DO ZMIANY";
        if (IsFirstLaunch())
            return "PIERWSZY DYZUR";
        return "SYSTEM GOTOWY";
    }

    public bool StatusIsWarning() =>
        _transport == HomeTransport.Reconnecting
        || _transport == HomeTransport.Offline
        || _source.CampaignLocked
        || !_source.CoopAvailable;

    public string TransportLabel() => _transport switch
    {
        HomeTransport.Online => "BACKEND - POLACZONY",
        HomeTransport.Reconnecting => "BACKEND - PONAWIAM PROBE",
        _ => "BACKEND - TRYB OFFLINE",
    };

    private bool IsFirstLaunch() => _source.PlayerLevel <= 1 && _source.CampaignCompleted <= 0;

    private static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);
}
