using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Progi SLA odpowiedzi per severity. Zrodlo: docs/data/02 (response SLA per severity),
/// docs/gameplay/37 (eskalacja i presja) oraz data/config/incident_sla_rules.json (liveops).
/// Brak lub uszkodzony plik = powazne defaults MVP (fail-safe, zgodne z AGENTS.md).
/// Próg "low" jest tez fallbackiem dla severity poza slownikiem, zeby zla wartosc nie zerowala licznika.
/// </summary>
public sealed record IncidentSlaRules(
    int CriticalSeconds = 75,
    int HighSeconds = 150,
    int MediumSeconds = 240,
    int LowSeconds = 300)
{
    public const int MinSeconds = 15;
    public const int MaxSeconds = 1800;

    /// <summary>Odcina wartosci spoza zdrowego zakresu z liveops, zeby konfiguracja nie lamala hudu.</summary>
    public IncidentSlaRules Sanitize() => new(
        Limit(CriticalSeconds),
        Limit(HighSeconds),
        Limit(MediumSeconds),
        Limit(LowSeconds));

    /// <summary>Prog dla severity (case-insensitive); nieznana wartosc = prog najlozniejszy.</summary>
    public int SecondsFor(string? severity) => (severity ?? string.Empty).ToLowerInvariant() switch
    {
        "critical" => CriticalSeconds,
        "high" => HighSeconds,
        "medium" => MediumSeconds,
        _ => LowSeconds
    };

    private static int Limit(int value) => value < MinSeconds ? MinSeconds : value > MaxSeconds ? MaxSeconds : value;
}

/// <summary>
/// Wiersz tabeli SLA z data/config/incident_sla_rules.json w minimalnym formacie z docs/data/02
/// (id, name, category, value, min, max, default, scenario_override_allowed, notes).
/// Serwer konsumuje id + value; reszta jest dla liveops/admina.
/// </summary>
public sealed record IncidentSlaRuleRow(string Id, int Value);

/// <summary>
/// Stan SLA najpilniejszego otwartego zgloszenia w sesji. Brak otwartych = Empty (brak licznika),
/// dzieki czemu HUD nie pokazuje "0 s" gdy miasto jest ciche.
/// </summary>
public sealed record IncidentSlaState(
    string? IncidentId,
    string? Severity,
    int? SlaSeconds,
    int? SecondsRemaining,
    bool Overdue)
{
    public static IncidentSlaState Empty { get; } = new(null, null, null, null, false);
}

/// <summary>
/// Autorytet SLA na runtime rundy: serwer liczy pozostaly czas najpilniejszego otwartego zgloszenia,
/// klient tylko prezentuje (HUD) i ma rezerwe offline (CriticalIncidentClock, docs/implementation/52).
/// Pilnosc: najpierw severity (critical &gt; high &gt; medium &gt; low), przy rownych - najstarsze OpenedAtUtc.
/// Przekroczenie = wiek &gt;= prog; zgloszenie bez OpenedAtUtc nie jest po terminie (stare snapshoty).
/// </summary>
public static class IncidentSlaPolicy
{
    public const string IdCritical = "sla.critical";
    public const string IdHigh = "sla.high";
    public const string IdMedium = "sla.medium";
    public const string IdLow = "sla.low";

    /// <summary>SLA z pelnego snapshotu sesji (autorytatywne zrodlo serwerowe).</summary>
    public static IncidentSlaState Evaluate(SessionSnapshotDto snapshot, IncidentSlaRules? rules, DateTimeOffset nowUtc)
    {
        if (snapshot is null)
        {
            return IncidentSlaState.Empty;
        }

        return Evaluate(snapshot.Incidents, rules, nowUtc);
    }

    public static IncidentSlaState Evaluate(
        IReadOnlyCollection<IncidentDto>? incidents,
        IncidentSlaRules? rules,
        DateTimeOffset nowUtc)
    {
        var r = (rules ?? new IncidentSlaRules()).Sanitize();
        if (incidents is null)
        {
            return IncidentSlaState.Empty;
        }

        var top = incidents
            .Where(IsOpenIncident)
            .OrderByDescending(UrgencyRank)
            .ThenBy(incident => incident.OpenedAtUtc ?? DateTimeOffset.MaxValue)
            .FirstOrDefault();

        if (top is null)
        {
            return IncidentSlaState.Empty;
        }

        int slaSeconds = r.SecondsFor(top.Severity);
        if (top.OpenedAtUtc is not { } openedAt)
        {
            return new IncidentSlaState(top.IncidentId, top.Severity, slaSeconds, slaSeconds, false);
        }

        int ageSeconds = (int)Math.Floor((nowUtc - openedAt).TotalSeconds);
        return new IncidentSlaState(top.IncidentId, top.Severity, slaSeconds, slaSeconds - ageSeconds, slaSeconds - ageSeconds <= 0);
    }

    /// <summary>
    /// Nadaje trwaly znak naruszenia SLA otwartym zgloszeniom, ktorych wiek osiagnal prog severity
    /// (docs/implementation/53). Pozniejsze rozwiazanie nie kasuje naruszenia - raport ocenia fakty.
    /// Zgloszenia ze znakiem oraz bez OpenedAtUtc pozostaja bez zmian (stare snapshoty, fail-safe).
    /// </summary>
    public static IReadOnlyList<IncidentDto> EvaluateMarks(
        IReadOnlyCollection<IncidentDto>? incidents,
        IncidentSlaRules? rules,
        DateTimeOffset nowUtc)
    {
        if (incidents is null || incidents.Count == 0)
        {
            return Array.Empty<IncidentDto>();
        }

        var r = (rules ?? new IncidentSlaRules()).Sanitize();
        var marked = new List<IncidentDto>(incidents.Count);
        foreach (var incident in incidents)
        {
            if (incident is null)
            {
                continue;
            }

            if (incident.SlaBreachedAtUtc is not null || !IsOpenIncident(incident) || incident.OpenedAtUtc is not { } openedAt)
            {
                marked.Add(incident);
                continue;
            }

            int ageSeconds = (int)Math.Floor((nowUtc - openedAt).TotalSeconds);
            marked.Add(ageSeconds >= r.SecondsFor(incident.Severity) ? incident with { SlaBreachedAtUtc = nowUtc } : incident);
        }

        return marked;
    }

    /// <summary>Liczba zgloszen oznaczonych znakiem naruszenia SLA (autorytet: EvaluateMarks).</summary>
    public static int CountBreaches(IReadOnlyCollection<IncidentDto>? incidents) =>
        incidents is null ? 0 : incidents.Count(incident => incident is not null && incident.SlaBreachedAtUtc is not null);

    /// <summary>Składa progi z wierszy tabeli liveops; brak wiersza = default MVP dla tego severity.</summary>
    public static IncidentSlaRules FromRows(IEnumerable<IncidentSlaRuleRow>? rows)
    {
        int? critical = null;
        int? high = null;
        int? medium = null;
        int? low = null;

        foreach (var row in rows ?? Enumerable.Empty<IncidentSlaRuleRow>())
        {
            if (row is null || string.IsNullOrWhiteSpace(row.Id))
            {
                continue;
            }

            switch (row.Id.Trim().ToLowerInvariant())
            {
                case IdCritical:
                    critical = row.Value;
                    break;
                case IdHigh:
                    high = row.Value;
                    break;
                case IdMedium:
                    medium = row.Value;
                    break;
                case IdLow:
                    low = row.Value;
                    break;
            }
        }

        var defaults = new IncidentSlaRules();
        return new IncidentSlaRules(
            critical ?? defaults.CriticalSeconds,
            high ?? defaults.HighSeconds,
            medium ?? defaults.MediumSeconds,
            low ?? defaults.LowSeconds).Sanitize();
    }

    private static int UrgencyRank(IncidentDto incident) => (incident.Severity ?? string.Empty).ToLowerInvariant() switch
    {
        "critical" => 3,
        "high" => 2,
        "medium" => 1,
        _ => 0
    };

    // Otwarty = nie zamkniety ani nieprzegrany (ta sama zasada co RoundRuntimeService przy cisnieniu miasta).
    private static bool IsOpenIncident(IncidentDto incident) =>
        !StatusEquals(incident.Status, "resolved") && !StatusEquals(incident.Status, "failed");

    private static bool StatusEquals(string? status, string expected) => string.Equals(status, expected, StringComparison.OrdinalIgnoreCase);
}
