using System;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.Session;

// Bridge odwzorowujacy autorytatywne DTO serwera (RoundStateDto / SessionReportDto)
// na lokalna petle dyzuru (RoundFlowModel) oraz feed celow (ObjectiveTracker).
// Silnikowo niezalezny i bez zaleznosci od Alarm112.Contracts — swietnie testowalny.
// Serwer pozostaje autorytetem: tu tylko odzwierciedlamy stan (reg. AGENTS.md: nie wymyslamy wire).
//
// Zrodla prawdy:
// - faz rundy: data/reference/reference-data.v8.rounds.json (round.phase.*), docs/data/14
// - ocena: SessionReportDto.Grade = pojedyncza litera (VerticalSliceFactory "A"), docs/ui/51
// - wspolne akcje jako sygnal cisnienia: docs/ui/39 (feed), docs/gameplay (shared actions)

/// <summary>Klientowy widok RoundStateDto bez zaleznosci od typow serwera.</summary>
public sealed record RoundWireSnapshot(
    string RoundId,
    int Tick,
    int ElapsedSeconds,
    string PhaseKey,
    int ActiveHumanPlayers,
    int ActiveBotPlayers,
    int OpenIncidents,
    int SharedActionsPending,
    int SharedActionsAwaitingAck = 0,
    // Cisnienie miasta: autorytet serwera (CityPressurePolicy), klient tylko prezentuje + audio.
    int CityPressure = 0,
    string CityPressureBand = "pressure.stable",
    // SLA najpilniejszego otwartego zgloszenia. Autorytet: serwer (IncidentSlaPolicy), docs/implementation/52.
    // Brak wartosci (null) = stary snapshot albo tryb offline - wtedy pilnuje wlasny CriticalIncidentClock.
    string? SlaIncidentId = null,
    string? SlaSeverity = null,
    int? SlaSeconds = null,
    int? SlaSecondsRemaining = null,
    bool SlaOverdue = false,
    // Liczba trwalych naruszen SLA w dyzurze (serwer, IncidentSlaPolicy.EvaluateMarks, docs/implementation/53).
    int SlaBreaches = 0);

/// <summary>Klientowy widok SessionReportDto (ocena + liczniki) bez zaleznosci od typow serwera.</summary>
public sealed record RoundReportWire(
    string Grade,
    int PressurePeak,
    int MetricsCount,
    int BotTakeovers,
    // Trwale naruszenia SLA z metryk raportu (metric.incidents.sla_breaches, docs/implementation/53).
    int SlaBreaches = 0,
    // Narracja raportu z serwera (SessionReportDto.BestMoment/BiggestRisk); prezentacja, nie autorytet wyniku.
    string? BestMoment = null,
    string? BiggestRisk = null);

public static class RoundWireMap
{
    /// <summary>Kanoniczny slownik faz rundy -> faza petli klienta (reference-data.v8, docs/data/14).</summary>
    public static RoundPhase PhaseFromKey(string? key) => key switch
    {
        "round.phase.alert-window" => RoundPhase.Countdown,
        "round.phase.dispatch-window" => RoundPhase.Active,
        "round.phase.resolve-window" => RoundPhase.Recovery,
        "round.phase.report" => RoundPhase.Summary,
        _ => RoundPhase.Idle,
    };

    /// <summary>
    /// Serwer niesie tylko litere oceny; gwiazdki i wynik (outcome) to polityka prezentacji
    /// klienta wg docs/ui/51 (brak tych pol na drucie). Akceptuje "A" oraz "grade.a".
    /// </summary>
    public static RoundGrade GradeFromReport(RoundReportWire report)
    {
        var letter = NormalizeLetter(report.Grade);
        var outcome = letter switch
        {
            'S' => RoundOutcome.Success,
            'F' => RoundOutcome.Fail,
            _ => RoundOutcome.Partial,
        };
        int stars = letter switch
        {
            'S' => 3,
            'A' => 2,
            'B' => 2,
            'C' => 1,
            'D' => 1,
            _ => 0,
        };
        var advice = outcome == RoundOutcome.Fail
            ? "Przejrzyj raport: popraw priorytetyzacje i pilnuj wspolnych akcji."
            : null;
        return new RoundGrade(letter, stars, outcome, advice);
    }

    private static char NormalizeLetter(string? grade)
    {
        if (string.IsNullOrWhiteSpace(grade)) return 'F';
        var s = grade.Trim();
        if (s.Length == 1) return char.ToUpperInvariant(s[0]);
        var dot = s.LastIndexOf('.');
        if (dot >= 0 && dot + 1 < s.Length)
            return char.ToUpperInvariant(s[dot + 1]);
        return char.ToUpperInvariant(s[0]);
    }
}

/// <summary>
/// Stanowy most: napedza RoundFlowModel + ObjectiveTracker z kolejnych RoundStateDto/raportu.
/// Idempotententny: powtorki tej samej fazy/licznikow nie generuja przejsc nor duplikacji feedu.
/// </summary>
public sealed class RoundWireBridge
{
    private readonly RoundFlowModel _round;
    private readonly ObjectiveTracker _objectives;
    private int _lastPending = -1;
    private int _lastPressureRank = -1;
    private int _cityPressure;
    private string _pressureBand = "pressure.stable";
    private bool _lastSlaOverdue;
    private int _lastSlaBreaches;
    private bool _started;

    public RoundWireBridge(RoundFlowModel round, ObjectiveTracker objectives)
    {
        _round = round ?? throw new ArgumentNullException(nameof(round));
        _objectives = objectives ?? throw new ArgumentNullException(nameof(objectives));
    }

    public RoundPhase Phase => _round.Phase;
    public bool HasStarted => _started;

    /// <summary>Ostatnio zastosowane cisnienie miasta/band z drutu (do HUD i audio).</summary>
    public int CityPressure => _cityPressure;
    public string PressureBand => _pressureBand;

    /// <summary>SLA najpilniejszego otwartego zgloszenia prosto z drutu; null = serwer jeszcze nie liczyl.</summary>
    public string? SlaIncidentId { get; private set; }
    public string? SlaSeverity { get; private set; }
    public int? SlaSeconds { get; private set; }
    public int? SlaSecondsRemaining { get; private set; }
    public bool SlaOverdue { get; private set; }

    /// <summary>Liczba naruszen SLA w dyzurze prosto z drutu (autorytet serwera, docs/implementation/53).</summary>
    public int SlaBreaches { get; private set; }

    /// <summary>True gdy drut niesie policzone SLA - wowczas klient nie liczy samodzielnie.</summary>
    public bool HasSla => SlaSecondsRemaining.HasValue;

    /// <summary>Range bandu cisnienia: 0 stable, 1 elevated, 2 critical, 3 collapse_risk.</summary>
    private static int PressureRank(string? band) => band switch
    {
        "pressure.elevated" => 1,
        "pressure.critical" => 2,
        "pressure.collapse_risk" => 3,
        _ => 0,
    };

    /// <summary>Stosuje kolejna probe stanu rundy; zwraca fazy, w ktorych nastapila zmiana.</summary>
    public IReadOnlyList<RoundPhase> ApplyRoundState(RoundWireSnapshot snap, DateTime atUtc)
    {
        if (snap is null) throw new ArgumentNullException(nameof(snap));
        var changed = new List<RoundPhase>();
        var key = snap.PhaseKey ?? string.Empty;
        var target = RoundWireMap.PhaseFromKey(key);

        // "report" z round-state nie niesie jeszcze oceny — trzymaj Recovery; zamyka ApplyReport.
        if (target == RoundPhase.Summary) target = RoundPhase.Recovery;

        if (!_started && target != RoundPhase.Idle)
        {
            var seed = string.IsNullOrWhiteSpace(snap.RoundId) ? "round" : snap.RoundId;
            _round.Start(seed);
            _started = true;
            changed.Add(RoundPhase.Countdown);
        }

        while (_round.Phase < target)
        {
            if (_round.Phase == RoundPhase.Countdown)
            {
                if (!_round.BeginActive()) break;
            }
            else if (_round.Phase == RoundPhase.Active)
            {
                if (!_round.BeginRecovery()) break;
            }
            else
            {
                break;
            }
            changed.Add(_round.Phase);
        }

        int pendingSignal = snap.SharedActionsPending + snap.SharedActionsAwaitingAck;
        if (_lastPending == 0 && pendingSignal > 0)
        {
            _objectives.Push(FeedKind.TeamWarning,
                "Wymagana wspolna akcja w sesji.",
                ObjectivePriority.Critical, atUtc, "shared-actions");
        }
        else if (_lastPending > 0 && pendingSignal == 0)
        {
            _objectives.Push(FeedKind.TeamWarning,
                "Wspolne akcje obsluzone.",
                ObjectivePriority.Low, atUtc, "shared-actions");
        }

        // Feed cisnienia miasta: alarm przy wejsciu w band krytyczny, info przy wyjsciu.
        int pressureRank = PressureRank(snap.CityPressureBand);
        if (_lastPressureRank < 2 && pressureRank >= 2)
        {
            _objectives.Push(FeedKind.TeamWarning,
                "Cisnienie miasta krytyczne — " + snap.CityPressure + "%.",
                ObjectivePriority.Critical, atUtc, "city-pressure");
        }
        else if (_lastPressureRank >= 2 && pressureRank < 2)
        {
            _objectives.Push(FeedKind.TeamWarning,
                "Cisnienie miasta spada — " + snap.CityPressure + "%.",
                ObjectivePriority.Low, atUtc, "city-pressure");
        }

        // Feed SLA: alarm gdy najpilniejsze zgloszenie wychodzi poza termin, info gdy wchodzi z powrotem.
        bool slaOverdue = snap.SlaOverdue && snap.SlaSecondsRemaining.HasValue;
        if (!_lastSlaOverdue && slaOverdue)
        {
            _objectives.Push(FeedKind.TeamWarning,
                "Termin SLA minal - " + (string.IsNullOrWhiteSpace(snap.SlaSeverity) ? "zgloszenie" : snap.SlaSeverity) +
                " " + snap.SlaIncidentId + ".",
                ObjectivePriority.Critical, atUtc, "incident-sla");
        }
        else if (_lastSlaOverdue && !slaOverdue)
        {
            _objectives.Push(FeedKind.TeamWarning,
                snap.SlaSecondsRemaining.HasValue
                    ? "Najpilniejsze zgloszenie znow w terminie SLA."
                    : "Wszystkie zgloszenia obsluzone - licznik SLA stanal.",
                ObjectivePriority.Low, atUtc, "incident-sla");
        }

        // Feed naruszen SLA: przyrost licznika = kolejne zgloszenie po terminie (trwaly slad, raport punktuje).
        if (snap.SlaBreaches > _lastSlaBreaches)
        {
            _objectives.Push(FeedKind.TeamWarning,
                "Naruszenie SLA - " + snap.SlaBreaches + " w dyzurze. Raport koncowy to punktuje.",
                ObjectivePriority.Critical, atUtc, "incident-sla-breach");
        }

        _lastPressureRank = pressureRank;
        _cityPressure = snap.CityPressure;
        _pressureBand = string.IsNullOrWhiteSpace(snap.CityPressureBand) ? "pressure.stable" : snap.CityPressureBand;
        SlaIncidentId = snap.SlaIncidentId;
        SlaSeverity = snap.SlaSeverity;
        SlaSeconds = snap.SlaSeconds;
        SlaSecondsRemaining = snap.SlaSecondsRemaining;
        SlaOverdue = slaOverdue;
        _lastSlaOverdue = slaOverdue;
        SlaBreaches = snap.SlaBreaches < 0 ? 0 : snap.SlaBreaches;
        _lastSlaBreaches = SlaBreaches;
        _lastPending = pendingSignal;
        return changed;
    }

    /// <summary>Zamyka runde gotowa ocena z raportu; zwraca null jesli nie mozna jeszcze zamknac.</summary>
    public RoundGrade? ApplyReport(RoundReportWire report, DateTime atUtc)
    {
        if (report is null) throw new ArgumentNullException(nameof(report));
        if (_round.Phase == RoundPhase.Summary) return null;
        if (_round.Phase != RoundPhase.Active && _round.Phase != RoundPhase.Recovery) return null;

        var grade = RoundWireMap.GradeFromReport(report);
        _round.FinishWithServerGrade(grade, report.SlaBreaches, report.BestMoment, report.BiggestRisk);
        _objectives.Push(FeedKind.MissionCompleteGate,
            "Koniec dyzuru — ocena " + grade.Letter + ", przejecia BOT: " + report.BotTakeovers + ".",
            ObjectivePriority.High, atUtc, "report");
        return grade;
    }
}

/// <summary>Polityka tempa pull'a stanu/raportu rundy (engine-free, testowalne).</summary>
public static class RoundPullPlanner
{
    public const double RoundStateSeconds = 2.0;
    public const double RoundStateFallbackSeconds = 6.0;

    /// <summary>Raport pullujemy dopiero gdy faza doszla do Recovery/Summary i jeszcze nie pobrano.</summary>
    public static bool ShouldPullReport(RoundPhase? phase, bool alreadyPulled) =>
        !alreadyPulled && (phase is RoundPhase.Recovery or RoundPhase.Summary);

    /// <summary>Push round.state = primary (serwer nadaje co ~3s). PULL /round-state pelni role fallbacku:
    /// bootstrap (brak stanu), reconnect i utrata grupy, gdy ostatnio zastosowany stan nie jest swiezy.</summary>
    public static bool ShouldPullRoundState(DateTimeOffset lastRoundStateAt, DateTimeOffset now, double fallbackSeconds)
    {
        if (lastRoundStateAt == default)
            return true;
        var window = TimeSpan.FromSeconds(Math.Max(1.0, fallbackSeconds));
        return now - lastRoundStateAt >= window;
    }
}
