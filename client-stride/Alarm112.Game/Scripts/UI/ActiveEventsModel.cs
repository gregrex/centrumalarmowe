// Engine-free projekcja aktywnych zdarzen na panel HUD (docs/ui/00 "Panel aktywnych
// zdarzen", docs/implementation/64_ACTIVE_EVENTS_PANEL.md).
//
// Autorytetem jest serwer: SessionSnapshotDto.Incidents (GET /api/v1/sessions/{id}) plus drut
// round.state z IncidentSlaPolicy (docs/implementation/52, 53). Klient NIE tworzy zdarzen i nie
// zmienia ich statusu - tylko uklada otwarte zgloszenia do raila i liczy lokalny licznik jako
// rezerwe miedzy pullami. Trwale naruszenie SLA uznajemy wyłącznie po znaku serwera.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Progi odpowiedzi per severity na kliencie. Wartosci domyslne sa lustrzane z
/// IncidentSlaRules (src/Alarm112.Application/Services/IncidentSlaPolicy.cs), a serwer
/// nadpisuje prog drutem round.state (SlaSeverity + SlaSeconds). Brak drutu = fail-safe MVP.
/// </summary>
public sealed record ActiveEventThresholds(
    int CriticalSeconds = 75,
    int HighSeconds = 150,
    int MediumSeconds = 240,
    int LowSeconds = 300)
{
    public const int MinSeconds = 15;
    public const int MaxSeconds = 1800;

    /// <summary>Odcina wartosci spoza zdrowego zakresu, zeby zly liveops nie zepsul hudu.</summary>
    public ActiveEventThresholds Sanitize() => new(Limit(CriticalSeconds), Limit(HighSeconds), Limit(MediumSeconds), Limit(LowSeconds));

    /// <summary>Prog dla severity (case-insensitive); nieznana wartosc = prog najlozniejszy.</summary>
    public int SecondsFor(string? severity) => (severity ?? string.Empty).ToLowerInvariant() switch
    {
        "critical" => CriticalSeconds,
        "high" => HighSeconds,
        "medium" => MediumSeconds,
        _ => LowSeconds,
    };

    /// <summary>Przejmuje prog podany drutem dla danego severity; wartosc &lt; 1 = brak zmiany.</summary>
    public ActiveEventThresholds AdoptFromWire(string? severity, int? seconds)
    {
        if (seconds is not >= 1)
        {
            return this;
        }

        var value = Limit(seconds.Value);
        return (severity ?? string.Empty).ToLowerInvariant() switch
        {
            "critical" => this with { CriticalSeconds = value },
            "high" => this with { HighSeconds = value },
            "medium" => this with { MediumSeconds = value },
            "low" => this with { LowSeconds = value },
            _ => this,
        };
    }

    private static int Limit(int value) => value < MinSeconds ? MinSeconds : value > MaxSeconds ? MaxSeconds : value;
}

/// <summary>Wiersz raila: jedno otwarte zgloszenie wraz z policzonym licznikiem SLA.</summary>
public sealed record ActiveEventRow(
    string IncidentId,
    string Title,
    string Severity,
    string Zone,
    string Status,
    int SecondsRemaining,
    bool IsOverdueLocal,
    bool IsBreachedByServer)
{
    public bool IsCritical => string.Equals(Severity, "critical", StringComparison.OrdinalIgnoreCase);

    /// <summary>Po terminie: liczy sie znak serwera (autorytet) albo lokalna rezerwa miedzy pullami.</summary>
    public bool IsLate => IsBreachedByServer || IsOverdueLocal;

    /// <summary>Krotka etykieta pilnosci do renderu (bez slow po polsku z diakrytykami - rail bywa ASCII).</summary>
    public string SeverityLabel => (Severity ?? string.Empty).ToLowerInvariant() switch
    {
        "critical" => "KRYT",
        "high" => "WYS",
        "medium" => "SR",
        "low" => "NIS",
        _ => "NIS",
    };

    /// <summary>Licznik w formacie mm:ss; po terminie pokazuje 0:00, a status osobno (IsLate).</summary>
    public string ClockText => FormatClock(SecondsRemaining < 0 ? 0 : SecondsRemaining);

    public string Label => SeverityLabel + "  " + Title + "  " + ClockText + (IsLate ? "  PO TERMINIE" : string.Empty);

    /// <summary>Drugi wiersz karty: strefa + licznik + znak po terminie (autorytet: incident ze snapshotu).</summary>
    public string DetailText => (string.IsNullOrWhiteSpace(Zone) ? "STREFA ?" : Zone.Trim().ToUpperInvariant()) +
        "  " + (IsLate ? "SLA PRZEKROCZONE" : "SLA " + ClockText);

    private static string FormatClock(int totalSeconds) =>
        (totalSeconds / 60).ToString("0", CultureInfo.InvariantCulture) + ":" +
        (totalSeconds % 60).ToString("00", CultureInfo.InvariantCulture);
}

/// <summary>
/// Rail aktywnych zdarzen: pilnosc najpierw severity (critical &gt; high &gt; medium &gt; low),
/// przy rownych najstarsze OpenedAtUtc - dokladnie jak IncidentSlaPolicy po stronie serwera.
/// Zgloszenie zamkniete (resolved/failed) znika z raila, bo serwer przestaje je liczyc.
/// </summary>
public sealed class ActiveEventsBoard
{
    /// <summary>Max rzutow w railu pionowego telefonu; wiecej zgloszen = licznik w naglowku.</summary>
    public const int MaxRows = 3;

    private readonly List<ActiveEventRow> _rows = new();

    public IReadOnlyList<ActiveEventRow> Rows => _rows;

    /// <summary>Liczba otwartych zgloszen w sesji (nie tylko tych widocznych w railu).</summary>
    public int OpenCount { get; private set; }

    public int CriticalCount { get; private set; }

    /// <summary>Trwale naruszenia oznaczone przez serwer (SlaBreachedAtUtc) - autorytet raportu.</summary>
    public int BreachedByServer { get; private set; }

    /// <summary>Po terminie: znak serwera plus lokalna rezerwa; licznik HUD, nie ocena raportu.</summary>
    public int LateCount { get; private set; }

    /// <summary>True gdy przyszedl jakikolwiek snapshot sesji - render wie, czy rysowac rail realny.</summary>
    public bool HasSnapshot { get; private set; }

    public string SummaryText => OpenCount + " AKTYWNE  " + CriticalCount + " KRYT" + (LateCount > 0 ? "  " + LateCount + " PO TERMINIE" : string.Empty);

    /// <summary>Przelicza rail ze snapshotu. Wolane w watku gry, po odebraniu odpowiedzi HTTP.</summary>
    public void Apply(IReadOnlyCollection<IncidentDto>? incidents, ActiveEventThresholds? thresholds, DateTimeOffset nowUtc)
    {
        var rules = (thresholds ?? new ActiveEventThresholds()).Sanitize();
        HasSnapshot = true;

        var open = (incidents ?? Array.Empty<IncidentDto>())
            .Where(incident => incident is not null && IsOpen(incident))
            .OrderByDescending(UrgencyRank)
            .ThenBy(incident => incident.OpenedAtUtc ?? DateTimeOffset.MaxValue)
            .ThenBy(incident => incident.IncidentId, StringComparer.Ordinal)
            .ToList();

        OpenCount = open.Count;
        CriticalCount = open.Count(incident => string.Equals(incident.Severity, "critical", StringComparison.OrdinalIgnoreCase));
        BreachedByServer = open.Count(incident => incident.SlaBreachedAtUtc is not null);

        _rows.Clear();
        LateCount = 0;
        foreach (var incident in open)
        {
            var row = Project(incident, rules, nowUtc);
            if (row.IsLate)
            {
                LateCount++;
            }

            if (_rows.Count < MaxRows)
            {
                _rows.Add(row);
            }
        }
    }

    public void Reset()
    {
        _rows.Clear();
        OpenCount = 0;
        CriticalCount = 0;
        BreachedByServer = 0;
        LateCount = 0;
        HasSnapshot = false;
    }

    private static ActiveEventRow Project(IncidentDto incident, ActiveEventThresholds rules, DateTimeOffset nowUtc)
    {
        var slaSeconds = rules.SecondsFor(incident.Severity);
        if (incident.OpenedAtUtc is not { } openedAt)
        {
            // Stary snapshot bez czasu otwarcia: nie jest po terminie (fail-safe jak po stronie serwera).
            return new ActiveEventRow(incident.IncidentId, DisplayTitle(incident), incident.Severity, incident.Zone,
                incident.Status, slaSeconds, false, incident.SlaBreachedAtUtc is not null);
        }

        var ageSeconds = (int)Math.Floor((nowUtc - openedAt).TotalSeconds);
        var remaining = slaSeconds - ageSeconds;
        return new ActiveEventRow(incident.IncidentId, DisplayTitle(incident), incident.Severity, incident.Zone,
            incident.Status, remaining, remaining <= 0, incident.SlaBreachedAtUtc is not null);
    }

    private static string DisplayTitle(IncidentDto incident) =>
        string.IsNullOrWhiteSpace(incident.Title) ? incident.IncidentId : incident.Title.Trim();

    private static int UrgencyRank(IncidentDto incident) => (incident.Severity ?? string.Empty).ToLowerInvariant() switch
    {
        "critical" => 3,
        "high" => 2,
        "medium" => 1,
        _ => 0,
    };

    // Ta sama zasada "otwarte" co IncidentSlaPolicy i RoundRuntimeService: resolved/failed wychodzi.
    private static bool IsOpen(IncidentDto incident) =>
        !string.Equals(incident.Status, "resolved", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(incident.Status, "failed", StringComparison.OrdinalIgnoreCase);
}
