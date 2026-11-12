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
/// Wiersz bandu cisnienia z data/content/city-pressure-runtime.v1.json (id, min, max).
/// Serwer sklada z nich progi HUDa, a klient dostaje gotowy band w RoundStateDto,
/// dzieki czemu render nie ma wlasnych progow (docs/gameplay/37, docs/implementation/56).
/// </summary>
public sealed record CityPressureBandRow(string Id, int Min, int Max);

/// <summary>
/// Progi bandu HUDa: stable ponizej ElevatedAt, elevated ponizej CriticalAt, critical ponizej
/// CollapseAt, od CollapseAt collapse_risk. Wartosci produkcyjne ida z content bundle
/// data/content/city-pressure-runtime.v1.json (IContentBundleLoader.LoadContentAsync);
/// defaulty 25/50/80 to jego lustro, a pilnuje tego test
/// CityPressurePolicyTests.BandThresholds_MatchCityPressureRuntimeContent.
/// Brak lub uszkodzony content = defaulty MVP (fail-safe, zgodne z AGENTS.md).
/// </summary>
public sealed record CityPressureBandThresholds(int ElevatedAt = 25, int CriticalAt = 50, int CollapseAt = 80)
{
    public const int MaxPressure = 100;

    /// <summary>Odcina wartosci spoza 1..100; progi nierosnace = powrot do defaultow MVP.</summary>
    public CityPressureBandThresholds Sanitize()
    {
        int elevated = Limit(ElevatedAt);
        int critical = Limit(CriticalAt);
        int collapse = Limit(CollapseAt);
        if (elevated < 1 || critical <= elevated || collapse <= critical)
        {
            return new CityPressureBandThresholds();
        }

        return new CityPressureBandThresholds(elevated, critical, collapse);
    }

    /// <summary>Sklada progi z tabeli bandow content bundle; brak wiersza = default MVP dla tego bandu.</summary>
    public static CityPressureBandThresholds FromBands(IEnumerable<CityPressureBandRow>? bands)
    {
        int? elevated = null;
        int? critical = null;
        int? collapse = null;

        foreach (var band in bands ?? Enumerable.Empty<CityPressureBandRow>())
        {
            if (band is null || string.IsNullOrWhiteSpace(band.Id))
            {
                continue;
            }

            switch (band.Id.Trim().ToLowerInvariant())
            {
                case "elevated":
                    elevated = band.Min;
                    break;
                case "critical":
                    critical = band.Min;
                    break;
                case "collapse_risk":
                    collapse = band.Min;
                    break;
            }
        }

        var defaults = new CityPressureBandThresholds();
        return new CityPressureBandThresholds(
            elevated ?? defaults.ElevatedAt,
            critical ?? defaults.CriticalAt,
            collapse ?? defaults.CollapseAt).Sanitize();
    }

    private static int Limit(int value) => value < 1 ? 0 : value > MaxPressure ? MaxPressure : value;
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

    /// <summary>
    /// Band progowy dla cisnienia 0-100: stable pod ElevatedAt, elevated pod CriticalAt,
    /// critical pod CollapseAt, od CollapseAt collapse_risk. Progi ida z content bundle
    /// (CityPressureBandThresholds.FromBands); defaulty 25/50/80 to lustro city-pressure-runtime.v1.json.
    /// </summary>
    public static string BandKey(int pressure, CityPressureBandThresholds? thresholds = null)
    {
        var t = (thresholds ?? new CityPressureBandThresholds()).Sanitize();
        int value = Math.Clamp(pressure, 0, CityPressureBandThresholds.MaxPressure);
        if (value < t.ElevatedAt)
        {
            return BandStable;
        }

        if (value < t.CriticalAt)
        {
            return BandElevated;
        }

        if (value < t.CollapseAt)
        {
            return BandCritical;
        }

        return BandCollapse;
    }

    private static bool IsOpen(string? status) => !Matches(status, "resolved") && !Matches(status, "failed");

    private static bool Matches(string? value, string expected) => string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
}
