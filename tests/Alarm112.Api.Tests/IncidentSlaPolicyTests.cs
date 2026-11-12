using System.Text.Json;
using Alarm112.Application.Services;
using Alarm112.Contracts;

namespace Alarm112.Api.Tests;

/// <summary>
/// SLA incydentu odpowiada serwer (docs/implementation/52, docs/data/02, docs/gameplay/37).
/// Progi z data/config/incident_sla_rules.json (test parytetu na koncu); klient ma tylko rezerve offline.
/// Pilnosc liczy sie severity-first, a dopiero potem wiekiem zgloszenia.
/// </summary>
public sealed class IncidentSlaPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SecondsFor_MapsEverySeverityToItsOwnThreshold()
    {
        var rules = new IncidentSlaRules();

        Assert.Equal(75, rules.SecondsFor("critical"));
        Assert.Equal(150, rules.SecondsFor("High"));
        Assert.Equal(240, rules.SecondsFor("medium"));
        Assert.Equal(300, rules.SecondsFor("normal"));
        Assert.Equal(300, rules.SecondsFor(null));
    }

    [Fact]
    public void Sanitize_ClampsAbsurdLiveopsValues()
    {
        var rules = new IncidentSlaRules(
            CriticalSeconds: 1,
            HighSeconds: IncidentSlaRules.MaxSeconds + 500,
            MediumSeconds: -5,
            LowSeconds: 0).Sanitize();

        Assert.Equal(IncidentSlaRules.MinSeconds, rules.CriticalSeconds);
        Assert.Equal(IncidentSlaRules.MaxSeconds, rules.HighSeconds);
        Assert.Equal(IncidentSlaRules.MinSeconds, rules.MediumSeconds);
        Assert.Equal(IncidentSlaRules.MinSeconds, rules.LowSeconds);
    }

    [Fact]
    public void FromRows_MissingRows_FallBackToMvpDefaults()
    {
        var rules = IncidentSlaPolicy.FromRows(new[] { new IncidentSlaRuleRow(IncidentSlaPolicy.IdHigh, 120) });

        Assert.Equal(120, rules.HighSeconds);
        Assert.Equal(75, rules.CriticalSeconds);
        Assert.Equal(240, rules.MediumSeconds);
        Assert.Equal(300, rules.LowSeconds);
    }

    [Fact]
    public void FromRows_AcceptsMixedCaseIds_AndClampsValues()
    {
        var rules = IncidentSlaPolicy.FromRows(new[]
        {
            new IncidentSlaRuleRow("  ", 7),
            new IncidentSlaRuleRow("sla.nieznany", 999),
            new IncidentSlaRuleRow("Sla.Critical", 10)
        });

        Assert.Equal(IncidentSlaRules.MinSeconds, rules.CriticalSeconds);
        Assert.Equal(new IncidentSlaRules().HighSeconds, rules.HighSeconds);
    }

    [Fact]
    public void Evaluate_NoOpenIncidents_ReportsEmptyState()
    {
        var state = IncidentSlaPolicy.Evaluate(new[]
        {
            Incident("inc.a", "critical", "resolved", Now.AddMinutes(-5)),
            Incident("inc.b", "normal", "FAILED", Now.AddMinutes(-2))
        }, rules: null, nowUtc: Now);

        Assert.Equal(IncidentSlaState.Empty, state);
        Assert.Null(state.SecondsRemaining);
        Assert.False(state.Overdue);
    }

    [Fact]
    public void Evaluate_NullIncidents_ReportsEmptyState()
    {
        var state = IncidentSlaPolicy.Evaluate((IReadOnlyCollection<IncidentDto>?)null, rules: null, nowUtc: Now);

        Assert.Equal(IncidentSlaState.Empty, state);
    }

    [Fact]
    public void Evaluate_PicksMostUrgentOpenIncident_NotTheOldest()
    {
        var state = IncidentSlaPolicy.Evaluate(new[]
        {
            Incident("inc.powolne", "low", "active", Now.AddSeconds(-600)),
            Incident("inc.srednie", "medium", "active", Now.AddSeconds(-30)),
            Incident("inc.pilne", "critical", "active", Now.AddSeconds(-30)),
            Incident("inc.koniec", "critical", "resolved", Now.AddSeconds(-500))
        }, rules: null, nowUtc: Now);

        Assert.Equal("inc.pilne", state.IncidentId);
        Assert.Equal("critical", state.Severity);
        Assert.Equal(75, state.SlaSeconds);
        Assert.Equal(45, state.SecondsRemaining);
        Assert.False(state.Overdue);
    }

    [Fact]
    public void Evaluate_SameSeverity_OldestOpenIncidentWins()
    {
        var state = IncidentSlaPolicy.Evaluate(new[]
        {
            Incident("inc.nowe", "high", "active", Now.AddSeconds(-20)),
            Incident("inc.stare", "high", "dispatched", Now.AddSeconds(-90)),
            Incident("inc.bez-czasu", "high", "active", null)
        }, rules: null, nowUtc: Now);

        Assert.Equal("inc.stare", state.IncidentId);
        Assert.Equal(60, state.SecondsRemaining);
    }

    [Fact]
    public void Evaluate_ExactlyAtThreshold_IsOverdue()
    {
        var state = IncidentSlaPolicy.Evaluate(
            new[] { Incident("inc.a", "critical", "active", Now.AddSeconds(-75)) },
            rules: null,
            nowUtc: Now);

        Assert.Equal(0, state.SecondsRemaining);
        Assert.True(state.Overdue);
    }

    [Fact]
    public void Evaluate_AfterThreshold_KeepsCountingNegativeRemaining()
    {
        var state = IncidentSlaPolicy.Evaluate(
            new[] { Incident("inc.a", "critical", "active", Now.AddSeconds(-120)) },
            rules: null,
            nowUtc: Now);

        Assert.Equal(-45, state.SecondsRemaining);
        Assert.True(state.Overdue);
    }

    [Fact]
    public void Evaluate_MissingOpenedAt_IsNeverOverdue()
    {
        var state = IncidentSlaPolicy.Evaluate(
            new[] { Incident("inc.a", "high", "active", null) },
            rules: null,
            nowUtc: Now);

        Assert.Equal(150, state.SlaSeconds);
        Assert.Equal(150, state.SecondsRemaining);
        Assert.False(state.Overdue);
    }

    [Fact]
    public void Evaluate_UsesLiveopsThresholds_FromConfiguredRules()
    {
        var rules = IncidentSlaPolicy.FromRows(new[]
        {
            new IncidentSlaRuleRow(IncidentSlaPolicy.IdCritical, 30),
            new IncidentSlaRuleRow(IncidentSlaPolicy.IdHigh, 400),
            new IncidentSlaRuleRow(IncidentSlaPolicy.IdMedium, 240),
            new IncidentSlaRuleRow(IncidentSlaPolicy.IdLow, 300)
        });

        var state = IncidentSlaPolicy.Evaluate(
            new[] { Incident("inc.a", "critical", "active", Now.AddSeconds(-45)) },
            rules,
            Now);

        Assert.Equal(30, state.SlaSeconds);
        Assert.Equal(-15, state.SecondsRemaining);
        Assert.True(state.Overdue);
    }

    [Fact]
    public void Evaluate_SessionSnapshot_UsesAuthoritativeIncidents()
    {
        var snapshot = new SessionSnapshotDto(
            "session.sla.001",
            "SLA-01",
            "Active",
            new[] { new RoleSlotDto("role.operator", true, false, "player.a") },
            new[]
            {
                Incident("inc.spocone", "normal", "active", Now.AddSeconds(-900)),
                Incident("inc.gorace", "critical", "dispatched", Now.AddSeconds(-60))
            },
            Array.Empty<DispatchUnitDto>(),
            Array.Empty<HudAlertDto>());

        var state = IncidentSlaPolicy.Evaluate(snapshot, rules: null, nowUtc: Now);

        Assert.Equal("inc.gorace", state.IncidentId);
        Assert.Equal(15, state.SecondsRemaining);
    }

    [Fact]
    public void ConfigFile_ThresholdsStayInSyncWithCodeDefaults()
    {
        var root = FindSolutionRoot() ?? throw new InvalidOperationException("Solution root was not found.");
        var path = Path.Combine(root, "data", "config", "incident_sla_rules.json");
        Assert.True(File.Exists(path), "Brak pliku data/config/incident_sla_rules.json (progi SLA per severity).");

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var defaults = new IncidentSlaRules();
        var seen = new List<string>();

        foreach (var row in document.RootElement.GetProperty("slaRules").EnumerateArray())
        {
            var id = row.GetProperty("id").GetString() ?? string.Empty;
            var value = row.GetProperty("value").GetInt32();
            seen.Add(id);

            int expected;
            if (id.Equals(IncidentSlaPolicy.IdCritical, StringComparison.OrdinalIgnoreCase)) expected = defaults.CriticalSeconds;
            else if (id.Equals(IncidentSlaPolicy.IdHigh, StringComparison.OrdinalIgnoreCase)) expected = defaults.HighSeconds;
            else if (id.Equals(IncidentSlaPolicy.IdMedium, StringComparison.OrdinalIgnoreCase)) expected = defaults.MediumSeconds;
            else if (id.Equals(IncidentSlaPolicy.IdLow, StringComparison.OrdinalIgnoreCase)) expected = defaults.LowSeconds;
            else throw new InvalidOperationException("Nieznany wiersz SLA w konfiguracji: " + id);

            Assert.Equal(expected, value);

            var min = row.GetProperty("min").GetInt32();
            var max = row.GetProperty("max").GetInt32();
            Assert.InRange(value, min, max);
            Assert.InRange(min, IncidentSlaRules.MinSeconds, IncidentSlaRules.MaxSeconds);
            Assert.InRange(max, IncidentSlaRules.MinSeconds, IncidentSlaRules.MaxSeconds);
        }

        Assert.Equal(
            new[] { IncidentSlaPolicy.IdCritical, IncidentSlaPolicy.IdHigh, IncidentSlaPolicy.IdMedium, IncidentSlaPolicy.IdLow }.Order(StringComparer.OrdinalIgnoreCase),
            seen.Order(StringComparer.OrdinalIgnoreCase));
    }

    private static IncidentDto Incident(string id, string severity, string status, DateTimeOffset? openedAtUtc) =>
        new(id, "Incident " + id, "fire", severity, "zone.central", status, openedAtUtc);

    private static string? FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Alarm112.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        return null;
    }

    [Fact]
    public void EvaluateMarks_MarksOnlyOpenIncidentsPastTheirThreshold()
    {
        var rules = new IncidentSlaRules();
        var incidents = new[]
        {
            new IncidentDto("inc.crit.late", "Late", "medical", "critical", "zone.central", "active", Now.AddSeconds(-75)),
            new IncidentDto("inc.crit.ontime", "OnTime", "medical", "critical", "zone.central", "active", Now.AddSeconds(-74)),
            new IncidentDto("inc.low.late", "LateLow", "police", "low", "zone.west", "active", Now.AddSeconds(-299)),
            new IncidentDto("inc.done", "Done", "fire", "critical", "zone.east", "resolved", Now.AddSeconds(-500)),
            new IncidentDto("inc.legacy", "Legacy", "fire", "critical", "zone.north", "active")
        };

        var marked = IncidentSlaPolicy.EvaluateMarks(incidents, rules, Now);

        Assert.Equal(5, marked.Count);
        Assert.Equal(Now, marked[0].SlaBreachedAtUtc.GetValueOrDefault());
        Assert.Null(marked[1].SlaBreachedAtUtc);
        Assert.Null(marked[2].SlaBreachedAtUtc);
        Assert.Null(marked[3].SlaBreachedAtUtc);
        Assert.Null(marked[4].SlaBreachedAtUtc);
    }

    [Fact]
    public void EvaluateMarks_BreachMarkIsPermanent_EvenAfterResolution()
    {
        var rules = new IncidentSlaRules();
        var breached = new IncidentDto("inc.hot", "Hot", "medical", "critical", "zone.central", "active", Now.AddSeconds(-300), Now);

        var again = IncidentSlaPolicy.EvaluateMarks(new[] { breached with { Status = "resolved" } }, rules, Now.AddHours(1));

        Assert.Equal(Now, again[0].SlaBreachedAtUtc.GetValueOrDefault());
        Assert.Equal(1, IncidentSlaPolicy.CountBreaches(again));
    }

    [Fact]
    public void EvaluateMarks_NoIncidents_ReturnsEmptyAndCountsZero()
    {
        Assert.Empty(IncidentSlaPolicy.EvaluateMarks(Array.Empty<IncidentDto>(), null, Now));
        Assert.Equal(0, IncidentSlaPolicy.CountBreaches(null));
    }

}
