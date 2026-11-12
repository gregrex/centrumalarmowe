using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Wagi skladnikow cisnienia miasta. Zrodlo: docs/gameplay/37 (skladniki), docs/gameplay/09 (równoległe zgłoszenia,
/// brak jednostek w strefach, criticals, media tension) i data/config/city_pressure_rules.json (liveops).
/// Brak lub uszkodzony plik = powazne defaults MVP (fail-safe, zgodne z AGENTS.md).
/// </summary>
public sealed record CityPressureWeights(
    int PerOpenIncident = 6,
    int PerHighIncident = 4,
    int PerCriticalIncident = 9,
    int NoAvailableUnits = 18,
    int PerUnavailableUnit = 2,
    int PerCriticalAlert = 5,
    int PerHighAlert = 3,
    int AlertCap = 12)
{
    private const int MaxWeight = 40;

    /// <summary>Odcina wartosci ujemne i absurdalne z liveops, zeby konfiguracja nie lamala hudu.</summary>
    public CityPressureWeights Sanitize() => new(
        Limit(PerOpenIncident),
        Limit(PerHighIncident),
        Limit(PerCriticalIncident),
        Limit(NoAvailableUnits),
        Limit(PerUnavailableUnit),
        Limit(PerCriticalAlert),
        Limit(PerHighAlert),
        Limit(AlertCap));

    private static int Limit(int value) => value < 0 ? 0 : value > MaxWeight ? MaxWeight : value;
}

/// <summary>
/// Autorytet cisnienia miasta na runtime rundy: serwer liczy wartosc 0-100 i band,
/// klient tylko prezentuje (HUD) i adaptuje audio. Progi 20/45/70 z docs/audio/03 to osobna oś
/// stanow muzyki: muzyka narasta wczesniej niz badge, dlatego progi audio sa celowo nizsze.
/// Progi bandu bierze z content bundle data/content/city-pressure-runtime.v1.json
/// (stable 0-24, elevated 25-49, critical 50-79, collapse_risk 80-100); pilnuje tego test
/// CityPressurePolicyTests.BandThresholds_MatchCityPressureRuntimeContent.
/// Bandy pokrywaja slownik city_pressure_band z data/reference/reference-data.v15.playableflow.json
/// oraz FailReason.CityPressureCollapse po stronie klienta (docs/gameplay/31).
/// </summary>
public static class CityPressurePolicy
{
    public const int ElevatedAt = 25;
    public const int CriticalAt = 50;
    public const int CollapseAt = 80;

    public const string BandStable = "pressure.stable";
    public const string BandElevated = "pressure.elevated";
    public const string BandCritical = "pressure.critical";
    public const string BandCollapse = "pressure.collapse_risk";

    /// <summary>Cisnienie z pelnego snapshotu sesji (autorytatywne zrodlo serwerowe).</summary>
    public static int Evaluate(SessionSnapshotDto snapshot, CityPressureWeights? weights = null)
    {
        if (snapshot is null)
        {
            return 0;
        }

        return Evaluate(snapshot.Incidents, snapshot.Units, snapshot.Alerts, weights ?? new CityPressureWeights());
    }

    /// <summary>
    /// skladniki: otwarte incydenty (bonus za high/critical), dostepnosc jednostek,
    /// alerty HUD z gornym limitem. Rezultat zawsze w przedziale 0-100.
    /// </summary>
    public static int Evaluate(
        IReadOnlyCollection<IncidentDto> incidents,
        IReadOnlyCollection<DispatchUnitDto> units,
        IReadOnlyCollection<HudAlertDto> alerts,
        CityPressureWeights weights)
    {
        var w = (weights ?? new CityPressureWeights()).Sanitize();
        int pressure = 0;

        foreach (var incident in incidents ?? Array.Empty<IncidentDto>())
        {
            if (!IsOpen(incident.Status))
            {
                continue;
            }

            pressure += w.PerOpenIncident;
            if (Matches(incident.Severity, "critical"))
            {
                pressure += w.PerCriticalIncident;
            }
            else if (Matches(incident.Severity, "high"))
            {
                pressure += w.PerHighIncident;
            }
        }

        var unitList = units ?? Array.Empty<DispatchUnitDto>();
        if (unitList.Count > 0)
        {
            int unavailable = 0;
            foreach (var unit in unitList)
            {
                if (!Matches(unit.Status, "available"))
                {
                    unavailable++;
                }
            }

            pressure += unavailable * w.PerUnavailableUnit;
            if (unavailable == unitList.Count)
            {
                pressure += w.NoAvailableUnits;
            }
        }

        int alertBoost = 0;
        foreach (var alert in alerts ?? Array.Empty<HudAlertDto>())
        {
            if (Matches(alert.Severity, "critical"))
            {
                alertBoost += w.PerCriticalAlert;
            }
            else if (Matches(alert.Severity, "high"))
            {
                alertBoost += w.PerHighAlert;
            }
        }

        pressure += Math.Min(alertBoost, w.AlertCap);

        return Math.Clamp(pressure, 0, 100);
    }

    /// <summary>Band progowy: &lt;20 stable, 20-44 elevated, 45-70 critical, &gt;70 collapse_risk.</summary>
    public static string BandKey(int pressure) => pressure switch
    {
        < ElevatedAt => BandStable,
        < CriticalAt => BandElevated,
        < CollapseAt => BandCritical,
        _ => BandCollapse
    };

    private static bool IsOpen(string? status) => !Matches(status, "resolved") && !Matches(status, "failed");

    private static bool Matches(string? value, string expected) => string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
}
