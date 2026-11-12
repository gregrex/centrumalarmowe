using System.Text.Json;
using Alarm112.Application.Services;
using Alarm112.Contracts;

namespace Alarm112.Api.Tests;

/// <summary>
/// Polityka cisnienia miasta = autorytet serwera (docs/gameplay/37, docs/gameplay/09).
/// Slownik bandow: city_pressure_band z data/reference/reference-data.v15.playableflow.json.
/// Progi bandu: data/content/city-pressure-runtime.v1.json (test parytetu ponizej).
/// Progi muzyki adaptacyjnej (docs/audio/03) to osobna oś - muzyka narasta wczesniej celowo.
/// city_pressure_band z data/reference/reference-data.v15.playableflow.json.
/// </summary>
public sealed class CityPressurePolicyTests
{
    [Fact]
    public void Evaluate_EmptyInputs_ReportsZeroStable()
    {
        var pressure = CityPressurePolicy.Evaluate(
            Array.Empty<IncidentDto>(),
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>(),
            new CityPressureWeights());

        Assert.Equal(0, pressure);
        Assert.Equal("pressure.stable", CityPressurePolicy.BandKey(pressure));
    }

    [Fact]
    public void Evaluate_MoreParallelCalls_RaisePressure()
    {
        var one = EvaluateWith(incidents: new[]
        {
            Incident("inc.a", "normal", "active")
        });
        var three = EvaluateWith(incidents: new[]
        {
            Incident("inc.a", "normal", "active"),
            Incident("inc.b", "normal", "dispatched"),
            Incident("inc.c", "normal", "active")
        });

        Assert.True(three > one);
    }

    [Fact]
    public void Evaluate_CriticalIncidentsWeighMoreThanHigh()
    {
        var high = EvaluateWith(incidents: new[] { Incident("inc.a", "high", "active") });
        var critical = EvaluateWith(incidents: new[] { Incident("inc.a", "critical", "active") });

        Assert.True(critical > high);
    }

    [Fact]
    public void Evaluate_ResolvedAndFailedCalls_DoNotRaisePressure()
    {
        var pressure = EvaluateWith(incidents: new[]
        {
            Incident("inc.a", "critical", "resolved"),
            Incident("inc.b", "critical", "failed")
        });

        Assert.Equal(0, pressure);
    }

    [Fact]
    public void Evaluate_FleetWithoutAvailableUnits_AddsBoost()
    {
        var incidents = new[] { Incident("inc.a", "critical", "active") };
        var freeFleet = EvaluateWith(incidents: incidents, units: new[]
        {
            new DispatchUnitDto("unit.fire.01", "fire", "available", "station.fire.1"),
            new DispatchUnitDto("unit.police.01", "police", "available", "district.central")
        });
        var busyFleet = EvaluateWith(incidents: incidents, units: new[]
        {
            new DispatchUnitDto("unit.fire.01", "fire", "engaged", "zone.central"),
            new DispatchUnitDto("unit.police.01", "police", "returning", "zone.north")
        });

        Assert.True(busyFleet > freeFleet);
        Assert.Equal(incidents.Sum(_ => 15), freeFleet);
    }

    [Fact]
    public void Evaluate_EmptyUnitList_IsNotTreatedAsResourceCollapse()
    {
        var withUnits = EvaluateWith(
            incidents: new[] { Incident("inc.a", "critical", "active") },
            units: new[] { new DispatchUnitDto("unit.fire.01", "fire", "available", "station.fire.1") });
        var withoutUnits = EvaluateWith(incidents: new[] { Incident("inc.a", "critical", "active") });

        Assert.Equal(withoutUnits, withUnits);
    }

    [Fact]
    public void Evaluate_AlertBoost_IsCappedByConfiguredLimit()
    {
        var alerts = new[]
        {
            new HudAlertDto("alert.1", "Media spike", "critical"),
            new HudAlertDto("alert.2", "Blackout zone", "critical"),
            new HudAlertDto("alert.3", "Traffic collapse", "critical")
        };
        var withAlerts = EvaluateWith(incidents: new[] { Incident("inc.a", "normal", "active") }, alerts: alerts);
        var withoutAlerts = EvaluateWith(incidents: new[] { Incident("inc.a", "normal", "active") });

        Assert.True(withAlerts > withoutAlerts);
        Assert.Equal(withoutAlerts + 12, withAlerts);
    }

    [Fact]
    public void Evaluate_ExtremeLoad_ClampsToHundred()
    {
        var many = Enumerable.Range(1, 14)
            .Select(index => Incident("inc." + index, "critical", "active"))
            .ToArray();

        var pressure = EvaluateWith(incidents: many);

        Assert.Equal(100, pressure);
        Assert.Equal("pressure.collapse_risk", CityPressurePolicy.BandKey(pressure));
    }

    [Fact]
    public void BandKey_MapsThresholdsToReferenceBands()
    {
        Assert.Equal("pressure.stable", CityPressurePolicy.BandKey(0));
        Assert.Equal("pressure.stable", CityPressurePolicy.BandKey(24));
        Assert.Equal("pressure.elevated", CityPressurePolicy.BandKey(25));
        Assert.Equal("pressure.elevated", CityPressurePolicy.BandKey(49));
        Assert.Equal("pressure.critical", CityPressurePolicy.BandKey(50));
        Assert.Equal("pressure.critical", CityPressurePolicy.BandKey(79));
        Assert.Equal("pressure.collapse_risk", CityPressurePolicy.BandKey(80));
        Assert.Equal("pressure.collapse_risk", CityPressurePolicy.BandKey(100));
    }

    [Fact]
    public void Sanitize_CutsNegativeAndAbsurdWeights()
    {
        var weights = new CityPressureWeights(
            PerOpenIncident: -5,
            PerHighIncident: 999,
            PerCriticalIncident: 9,
            NoAvailableUnits: 18,
            PerUnavailableUnit: 2,
            PerCriticalAlert: 5,
            PerHighAlert: 3,
            AlertCap: 12).Sanitize();

        Assert.Equal(0, weights.PerOpenIncident);
        Assert.Equal(40, weights.PerHighIncident);
    }

    [Fact]
    public void SnapshotOverload_RaisesBandFromStableToCollapseRisk()
    {
        var quiet = new SessionSnapshotDto(
            "session.q", "Q", "Active",
            Array.Empty<RoleSlotDto>(),
            Array.Empty<IncidentDto>(),
            new[] { new DispatchUnitDto("unit.fire.01", "fire", "available", "station.fire.1") },
            Array.Empty<HudAlertDto>());
        var overload = new SessionSnapshotDto(
            "session.o", "O", "Active",
            Array.Empty<RoleSlotDto>(),
            Enumerable.Range(1, 8).Select(index => Incident("inc." + index, "critical", index % 2 == 0 ? "dispatched" : "active")).ToArray(),
            new[]
            {
                new DispatchUnitDto("unit.fire.01", "fire", "engaged", "zone.central"),
                new DispatchUnitDto("unit.ambulance.01", "medical", "engaged", "zone.north")
            },
            new[] { new HudAlertDto("alert.1", "Media spike", "critical") });

        var quietPressure = CityPressurePolicy.Evaluate(quiet);
        var overloadPressure = CityPressurePolicy.Evaluate(overload);

        Assert.Equal("pressure.stable", CityPressurePolicy.BandKey(quietPressure));
        Assert.Equal("pressure.collapse_risk", CityPressurePolicy.BandKey(overloadPressure));
    }

    [Fact]
    public async Task ConfigFile_WeightsStayInSyncWithCodeDefaults()
    {
        var root = FindSolutionRoot() ?? throw new InvalidOperationException("Solution root was not found.");
        var path = Path.Combine(root, "data", "config", "city_pressure_rules.json");
        Assert.True(File.Exists(path), "Brak pliku data/config/city_pressure_rules.json (liveops skladnikow cisnienia).");

        await using var stream = File.OpenRead(path);
        using var document = await JsonDocument.ParseAsync(stream);
        var rules = document.RootElement.GetProperty("cityPressure");
        var defaults = new CityPressureWeights();

        Assert.Equal(defaults.PerOpenIncident, rules.GetProperty("perOpenIncident").GetInt32());
        Assert.Equal(defaults.PerHighIncident, rules.GetProperty("perHighIncident").GetInt32());
        Assert.Equal(defaults.PerCriticalIncident, rules.GetProperty("perCriticalIncident").GetInt32());
        Assert.Equal(defaults.NoAvailableUnits, rules.GetProperty("noAvailableUnits").GetInt32());
        Assert.Equal(defaults.PerUnavailableUnit, rules.GetProperty("perUnavailableUnit").GetInt32());
        Assert.Equal(defaults.PerCriticalAlert, rules.GetProperty("perCriticalAlert").GetInt32());
        Assert.Equal(defaults.PerHighAlert, rules.GetProperty("perHighAlert").GetInt32());
        Assert.Equal(defaults.AlertCap, rules.GetProperty("alertCap").GetInt32());
    }

    [Fact]
    public void BandThresholds_MatchCityPressureRuntimeContent()
    {
        var path = Path.Combine(FindSolutionRoot(), "data", "content", "city-pressure-runtime.v1.json");
        Assert.True(File.Exists(path), "brak content bundle cisnienia miasta: " + path);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var table = new List<(int Min, int Max, string Key)>();
        var rows = new List<CityPressureBandRow>();
        foreach (var band in document.RootElement.GetProperty("bands").EnumerateArray())
        {
            int min = band.GetProperty("min").GetInt32();
            int max = band.GetProperty("max").GetInt32();
            string id = band.GetProperty("id").GetString() ?? string.Empty;
            table.Add((min, max, "pressure." + id));
            rows.Add(new CityPressureBandRow(id, min, max));
        }

        Assert.Equal(4, table.Count);
        var thresholds = CityPressureBandThresholds.FromBands(rows);
        for (var pressure = 0; pressure <= 100; pressure++)
        {
            var match = table.Single(entry => pressure >= entry.Min && pressure <= entry.Max);
            Assert.Equal(match.Key, CityPressurePolicy.BandKey(pressure, thresholds));
        }
    }

    [Fact]
    public void BandThresholds_CodeDefaultsMirrorContentBundle()
    {
        var content = CityPressureBandThresholds.FromBands(new[]
        {
            new CityPressureBandRow("stable", 0, 24),
            new CityPressureBandRow("elevated", 25, 49),
            new CityPressureBandRow("critical", 50, 79),
            new CityPressureBandRow("collapse_risk", 80, 100)
        });
        var defaults = new CityPressureBandThresholds();

        Assert.Equal(defaults.ElevatedAt, content.ElevatedAt);
        Assert.Equal(defaults.CriticalAt, content.CriticalAt);
        Assert.Equal(defaults.CollapseAt, content.CollapseAt);
        Assert.Equal("pressure.elevated", CityPressurePolicy.BandKey(25));
        Assert.Equal("pressure.collapse_risk", CityPressurePolicy.BandKey(80));
    }

    [Fact]
    public void BandThresholds_LiveopsContentMovesBandBorders()
    {
        var thresholds = CityPressureBandThresholds.FromBands(new[]
        {
            new CityPressureBandRow("stable", 0, 39),
            new CityPressureBandRow("elevated", 40, 59),
            new CityPressureBandRow("critical", 60, 89),
            new CityPressureBandRow("collapse_risk", 90, 100)
        });

        Assert.Equal("pressure.stable", CityPressurePolicy.BandKey(39, thresholds));
        Assert.Equal("pressure.elevated", CityPressurePolicy.BandKey(40, thresholds));
        Assert.Equal("pressure.elevated", CityPressurePolicy.BandKey(59, thresholds));
        Assert.Equal("pressure.critical", CityPressurePolicy.BandKey(60, thresholds));
        Assert.Equal("pressure.critical", CityPressurePolicy.BandKey(89, thresholds));
        Assert.Equal("pressure.collapse_risk", CityPressurePolicy.BandKey(90, thresholds));
    }

    [Fact]
    public void BandThresholds_PartialOrBrokenContentFallsBackToMvpDefaults()
    {
        var partial = CityPressureBandThresholds.FromBands(new[] { new CityPressureBandRow("elevated", 30, 49) });
        Assert.Equal(30, partial.ElevatedAt);
        Assert.Equal(50, partial.CriticalAt);
        Assert.Equal(80, partial.CollapseAt);

        var broken = CityPressureBandThresholds.FromBands(new[]
        {
            new CityPressureBandRow("elevated", 60, 79),
            new CityPressureBandRow("critical", 40, 59),
            new CityPressureBandRow("collapse_risk", 90, 100)
        });
        Assert.Equal(25, broken.ElevatedAt);
        Assert.Equal(50, broken.CriticalAt);
        Assert.Equal(80, broken.CollapseAt);

        Assert.Equal(25, new CityPressureBandThresholds(-10, 50, 400).Sanitize().ElevatedAt);
        Assert.Equal(25, CityPressureBandThresholds.FromBands(null).ElevatedAt);
    }

    [Fact]
    public void BandKey_ClampsPressureOutsideZeroHundred()
    {
        Assert.Equal("pressure.stable", CityPressurePolicy.BandKey(-5));
        Assert.Equal("pressure.collapse_risk", CityPressurePolicy.BandKey(150));
    }

    private static IncidentDto Incident(string id, string severity, string status) =>
        new(id, "Incident " + id, "fire", severity, "zone.central", status);

    private static int EvaluateWith(
        IncidentDto[]? incidents = null,
        DispatchUnitDto[]? units = null,
        HudAlertDto[]? alerts = null) =>
        CityPressurePolicy.Evaluate(
            incidents ?? Array.Empty<IncidentDto>(),
            units ?? Array.Empty<DispatchUnitDto>(),
            alerts ?? Array.Empty<HudAlertDto>(),
            new CityPressureWeights());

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
