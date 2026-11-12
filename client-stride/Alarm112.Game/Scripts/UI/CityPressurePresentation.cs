// Shared on-screen city pressure presentation (docs/ui/22, docs/gameplay/37).
// Thresholds are the server authority (src/Alarm112.Application/Services/CityPressurePolicy.cs);
// render code reads the band that arrives over the wire and never re-derives limits from the value.
// The adaptive music axis (AdaptiveMusicDirector) keeps its own thresholds on purpose (docs/audio/03).
namespace Alarm112.Game.Scripts.UI;

/// <summary>Turns the wire band into the HUD qualifier so every renderer shows the same thing.</summary>
public static class CityPressurePresentation
{
    public const string BandStable = "pressure.stable";
    public const string BandElevated = "pressure.elevated";
    public const string BandCritical = "pressure.critical";
    public const string BandCollapseRisk = "pressure.collapse_risk";

    /// <summary>Clamps a raw pressure value into the display range.</summary>
    public static int Clamp(int pressure) => pressure < 0 ? 0 : pressure > 100 ? 100 : pressure;

    /// <summary>Missing band reads as stable; unknown bands are kept so telemetry stays honest.</summary>
    public static string Normalize(string? band) =>
        string.IsNullOrWhiteSpace(band) ? BandStable : band.Trim();

    /// <summary>Polish badge qualifier; anything unknown reads as stable.</summary>
    public static string Label(string? band) => Normalize(band) switch
    {
        BandElevated => "PODWYZSZONE",
        BandCritical => "KRYTYCZNE",
        BandCollapseRisk => "KRYSYS",
        _ => "STABILNE",
    };

    /// <summary>Top-bar text: the qualifier comes from the band, never from the numeric value.</summary>
    public static string Badge(int pressure, string? band) =>
        "MIASTO: " + Label(band) + " " + Clamp(pressure) + "%";
}
