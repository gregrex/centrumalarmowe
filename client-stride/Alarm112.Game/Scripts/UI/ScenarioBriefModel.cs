// Mission briefing projection for the vertical slice (docs/ui/33_MISSION_BRIEFING_SCREEN.md).
//
// The briefing SCREEN belongs to the presentation layer (StrideHudRenderSystem.DrawBriefing).
// The authoritative briefing facts live on the server: MissionFlowService.GetMissionBriefingAsync
// reads data/content/mission-briefing.v1.json and serves GET /api/mission-briefing/localized/demo
// as MissionBriefingDto / LocalizedMissionBriefingDto. This client model reflects the same slice
// content so the briefing matches the server, and never invents facts the server does not carry.
//
// Engine-free on purpose (no Stride.Engine, no Alarm112.Contracts dependency) so the same
// projection feeds the Stride renderer and the plain unit tests (same shape as RoundWireModel).
//
// Integration point (AGENTS.md 7): the client has NO briefing transport yet - SessionNetworkClient
// pulls round-state and lobbies only. Until the client calls GET /api/mission-briefing/localized,
// ScenarioBriefModel.Load(MissionBriefSource.VerticalSlice()) reflects the slice content. The
// VerticalSlice() values are a faithful mirror of data/content/mission-briefing.v1.json, not a
// guess. See docs/implementation/69 for the hand-off to the live localized briefing DTO.
using System.Collections.Generic;
using System.Linq;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Client-side mirror of the server MissionBriefingDto (docs/ui/33, mission-briefing.v1.json).</summary>
public sealed record MissionBriefSource(
    string MissionId,
    string TitleKey,
    string Difficulty,
    int EstimatedMinutes,
    string WeatherPreset,
    string TimeOfDay,
    IReadOnlyList<string> PrimaryObjectives,
    IReadOnlyList<string> SecondaryObjectives,
    IReadOnlyList<string> RiskTags,
    IReadOnlyList<string> RecommendedRoles,
    IReadOnlyList<string> SuggestedUnits,
    string SpeakerPortraitId,
    string SpeakerLineKey,
    IReadOnlyList<string> Hotspots)
{
    /// <summary>Faithful mirror of the vertical-slice briefing content (mission-briefing.v1.json).</summary>
    public static MissionBriefSource VerticalSlice() => new(
        "mission.01.03",
        "mission.01.03.title",
        "high",
        14,
        "storm_night",
        "night",
        new[] { "obj.keep_response_time", "obj.correct_priority", "obj.limit_losses" },
        new[] { "obj.zero_dead_units", "obj.keep_city_stability" },
        new[] { "risk.flooded_routes", "risk.power_loss", "risk.high_call_volume" },
        new[] { "dispatcher", "operator" },
        new[] { "ems.alpha", "fire.bravo", "police.delta" },
        "portrait.commander.helena",
        "briefing.line.001",
        new[] { "west_bridge", "mall_block", "hospital_corridor" });
}

/// <summary>
/// Presents the briefing as the readable sections docs/ui/33 lists: header, hero, objectives,
/// risk, recommended team, speaker, map hotspots. Maps content keys to short Polish labels so the
/// renderer never has to know content keys. Unknown keys fall back to the raw key (never blank).
/// </summary>
public sealed class ScenarioBriefModel
{
    private MissionBriefSource _source = MissionBriefSource.VerticalSlice();

    /// <summary>Currently projected briefing facts (server-mirrored content). Never null.</summary>
    public MissionBriefSource Source => _source;

    /// <summary>Replaces the projected facts; null keeps the current mirror (defensive).</summary>
    public void Load(MissionBriefSource? source)
    {
        if (source is not null)
            _source = source;
    }

    public string MissionId => _source.MissionId;
    public string Title => TitleFor(_source.TitleKey, _source.MissionId);
    public string DifficultyLabel => MapDifficulty(_source.Difficulty);
    public bool DifficultyIsHard => MapDifficulty(_source.Difficulty) == "WYSOKI";
    public string EstimatedLabel => MapEstimated(_source.EstimatedMinutes);
    public string WeatherLabel => MapWeather(_source.WeatherPreset);
    public string TimeLabel => MapTime(_source.TimeOfDay);

    public IReadOnlyList<string> PrimaryObjectiveLines => LabelLines(_source.PrimaryObjectives, ObjectiveLabel);
    public IReadOnlyList<string> SecondaryObjectiveLines => LabelLines(_source.SecondaryObjectives, ObjectiveLabel);
    public IReadOnlyList<string> RiskLines => LabelLines(_source.RiskTags, RiskLabel);
    public IReadOnlyList<string> HotspotLines => LabelLines(_source.Hotspots, HotspotLabel);

    /// <summary>Recommended-role chips as short Polish role titles (docs/ui/30 RoleHudLayout).</summary>
    public IReadOnlyList<string> RecommendedRoleChips =>
        _source.RecommendedRoles.Select(RoleChip).ToList();

    public IReadOnlyList<string> UnitChips => LabelLines(_source.SuggestedUnits, UnitLabel);

    public bool HasSecondaryObjectives => _source.SecondaryObjectives.Count > 0;
    public bool HasSpeaker =>
        !string.IsNullOrWhiteSpace(_source.SpeakerPortraitId) ||
        !string.IsNullOrWhiteSpace(_source.SpeakerLineKey);
    public bool HotspotsPresent => _source.Hotspots.Count > 0;

    /// <summary>Speaker one-liner the briefing rail shows; a known line key maps to text, else a generic call.</summary>
    public string SpeakerLine => MapSpeakerLine(_source.SpeakerLineKey);

    /// <summary>Compact hero line joining weather + time-of-day + estimated length (docs/ui/33 hero panel).</summary>
    public string HeroSummary =>
        WeatherLabel + "  \u2022  " + TimeLabel + "  \u2022  " + EstimatedLabel;

    // ── label maps (content key -> Polish short text; unknown key -> raw key) ──────────────

    public static string TitleFor(string titleKey, string missionId) => titleKey switch
    {
        "mission.01.03.title" => "BURZLIWA NOC",
        _ => string.IsNullOrWhiteSpace(titleKey) ? missionId : titleKey,
    };

    public static string MapDifficulty(string? key) => key switch
    {
        "low" => "NISKI",
        "medium" => "SREDNI",
        "high" => "WYSOKI",
        _ => FallbackKey(key),
    };

    public static string MapWeather(string? key) => key switch
    {
        "storm_night" => "BURZA",
        "rain" => "DESZCZ",
        "fog" => "MGLA",
        "clear" => "POGODNIE",
        "snow" => "SNIEG",
        _ => FallbackKey(key),
    };

    public static string MapTime(string? key) => key switch
    {
        "night" => "NOC",
        "evening" => "WIECZOR",
        "day" => "DZIEN",
        "dawn" => "SWIT",
        "dusk" => "ZMIERZCH",
        _ => FallbackKey(key),
    };

    public static string MapEstimated(int minutes) =>
        minutes > 0 ? "OK. " + minutes + " MIN" : "CZAS NIEZNANY";

    public static string ObjectiveLabel(string? key) => key switch
    {
        "obj.keep_response_time" => "Utrzymaj czas reakcji",
        "obj.correct_priority" => "Wlasciwa priorytetyzacja",
        "obj.limit_losses" => "Ogranicz straty",
        "obj.zero_dead_units" => "Zero strat jednostek",
        "obj.keep_city_stability" => "Utrzymaj stabilnosc miasta",
        _ => FallbackKey(key),
    };

    public static string RiskLabel(string? key) => key switch
    {
        "risk.flooded_routes" => "Zalane trasy dojazdu",
        "risk.power_loss" => "Zanik zasilania",
        "risk.high_call_volume" => "Duzy naplyw zgloszen",
        _ => FallbackKey(key),
    };

    public static string UnitLabel(string? key) => key switch
    {
        "ems.alpha" => "ZRM ALPHA",
        "fire.bravo" => "STRAZ BRAVO",
        "police.delta" => "POLICJA DELTA",
        _ => FallbackKey(key),
    };

    public static string HotspotLabel(string? key) => key switch
    {
        "west_bridge" => "Zachodni most",
        "mall_block" => "Blok handlowy",
        "hospital_corridor" => "Korytarz szpitala",
        _ => FallbackKey(key),
    };

    public static string MapSpeakerLine(string? lineKey) => lineKey switch
    {
        "briefing.line.001" => "Dowodio: burzliwa noc, duzy ruch. Trzymaj czas reakcji i priorytety.",
        _ => string.IsNullOrWhiteSpace(lineKey) ? "Dowodio: sluhy w gotowosci." : lineKey,
    };

    /// <summary>Role chip text; maps a recommended role id to the role HUD title, else upper raw id.</summary>
    public static string RoleChip(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return string.Empty;
        return RoleHudLayout.For(role).Title;
    }

    private static IReadOnlyList<string> LabelLines(IReadOnlyList<string> keys, System.Func<string, string> map) =>
        keys.Select(map).ToList();

    private static string FallbackKey(string? key) =>
        string.IsNullOrWhiteSpace(key) ? "NIEZNANE" : key.ToUpperInvariant();
}
