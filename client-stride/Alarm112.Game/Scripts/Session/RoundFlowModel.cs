using System;
using System.Collections.Generic;
using System.Linq;

namespace Alarm112.Game.Scripts.Session;

// Orkiestracja petli "1 pelny dyzur" po stronie klienta (docs/gameplay/18,31; docs/ui/47,51,54,31).
// Silnikowo niezalezny. Serwer pozostaje autorytetem stanu i wyniku; ten model odzwierciedla
// fazy oraz wylicza gate (wynik/ocena/CTA) dla ekranow raportu/retry. Przejscia fazy napedzane
// session.state.changed; wynik/ocena moga byc dostarczone gotowe z serwera lub policzone lokalnie.

public enum RoundPhase
{
    Idle,
    Countdown,
    Active,
    Recovery,
    Summary,
}

public enum RoundOutcome
{
    None,
    Success,
    Partial,
    Fail,
}

public enum FailReason
{
    None,
    ObjectiveCritical,
    Timer,
    CascadingOverload,
    WrongPrioritization,
    CityPressureCollapse,
    TeamReadinessBreakdown,
}

public enum MissionCta
{
    Retry,
    RetryWithBots,
    ChangeRole,
    NextMission,
    ReturnToBriefing,
    Home,
}

public sealed record GradingInputs(
    int Score,
    int ObjectivesCompleted,
    int ObjectivesTotal,
    int Penalties,
    int UnitLosses,
    bool TimeMetricsOk,
    int ReadinessBonus,
    // Trwale naruszenia SLA w dyzurze (autorytet: serwer, docs/implementation/53). 0 = brak.
    int SlaBreaches = 0)
{
    public bool HasCriticalFail { get; init; }
    public IReadOnlyList<FailReason> FailBranches { get; init; } = Array.Empty<FailReason>();
}

public sealed record RoundGrade(char Letter, int Stars, RoundOutcome Outcome, string? RetryAdvice);

public sealed class RoundFlowModel
{
    // Progi balansu (docs/gameplay/31) z data/config/round_grading.json; bez configu = defaults MVP.
    private readonly RoundBalanceThresholds _balance;

    public RoundFlowModel(RoundBalanceThresholds? balance = null)
    {
        _balance = balance ?? RoundBalanceThresholds.Default;
    }

    /// <summary>Progi uzywane przy lokalnym liczeniu oceny (liveops: data/config/round_grading.json).</summary>
    public RoundBalanceThresholds Balance => _balance;

    private readonly List<FailReason> _failBranches = new();

    public RoundPhase Phase { get; private set; } = RoundPhase.Idle;
    public RoundOutcome Outcome { get; private set; } = RoundOutcome.None;
    public RoundGrade? Grade { get; private set; }
    public string? Seed { get; private set; }
    public bool Variant { get; private set; }

    /// <summary>Zastosowane naruszenia SLA (serwer lub fallback lokalny); napedza gwiazdki i wiersz raportu.</summary>
    public int SlaBreaches { get; private set; }

    /// <summary>Punkty kary SLA dla zamknietego dyzuru (prezentacja; odejmuje serwer).</summary>
    public int SlaPenalty => ComputeSlaPenalty(SlaBreaches, _balance);
    public IReadOnlyList<FailReason> FailBranches => _failBranches;

    /// <summary>Narracja raportu z drutu serwera (BestMoment/BiggestRisk); null gdy serwer nic nie niesie.</summary>
    public string? BestMoment { get; private set; }
    public string? BiggestRisk { get; private set; }

    public event Action<RoundPhase>? OnPhaseChanged;
    public event Action<RoundGrade>? OnResolved;

    public void Start(string seed, bool variant = false)
    {
        Phase = RoundPhase.Idle;
        Outcome = RoundOutcome.None;
        Grade = null;
        _failBranches.Clear();
        SlaBreaches = 0;
        BestMoment = null;
        BiggestRisk = null;
        Seed = seed;
        Variant = variant;
        SetPhase(RoundPhase.Countdown);
    }

    public bool BeginActive() => Advance(RoundPhase.Countdown, RoundPhase.Active);
    public bool BeginRecovery() => Advance(RoundPhase.Active, RoundPhase.Recovery);

    /// <summary>Zamkniecie rundy: wynik i ocena liczone lokalnie z danych wejscia.</summary>
    public RoundGrade Finish(GradingInputs inputs)
    {
        if (Phase != RoundPhase.Recovery && Phase != RoundPhase.Active)
            throw new InvalidOperationException($"Nie mozna zamknac rundy w fazie {Phase}.");
        foreach (var b in inputs.FailBranches)
            if (b != FailReason.None && !_failBranches.Contains(b)) _failBranches.Add(b);
        SlaBreaches = inputs.SlaBreaches < 0 ? 0 : inputs.SlaBreaches;

        var outcome = ComputeOutcome(inputs);
        var grade = ComputeGrade(inputs, outcome, _balance);
        Outcome = outcome;
        Grade = grade;
        SetPhase(RoundPhase.Summary);
        OnResolved?.Invoke(grade);
        return grade;
    }

    /// <summary>Zamkniecie rundy z gotowym wynikiem/ocena z serwera (pkt integracji).</summary>
    public RoundGrade FinishWithServerGrade(RoundGrade grade, int slaBreaches = 0,
        string? bestMoment = null, string? biggestRisk = null)
    {
        if (Phase != RoundPhase.Recovery && Phase != RoundPhase.Active)
            throw new InvalidOperationException($"Nie mozna zamknac rundy w fazie {Phase}.");
        SlaBreaches = slaBreaches < 0 ? 0 : slaBreaches;
        Outcome = grade.Outcome;
        Grade = grade;
        BestMoment = string.IsNullOrWhiteSpace(bestMoment) ? null : bestMoment.Trim();
        BiggestRisk = string.IsNullOrWhiteSpace(biggestRisk) ? null : biggestRisk.Trim();
        SetPhase(RoundPhase.Summary);
        OnResolved?.Invoke(grade);
        return grade;
    }

    /// <summary>Rejestracja galazia porazki (docs/ui/47) w trakcie rundy.</summary>
    public void RegisterFailBranch(FailReason reason)
    {
        if (reason == FailReason.None) return;
        if (!_failBranches.Contains(reason)) _failBranches.Add(reason);
    }

    public IReadOnlyList<FailReason> TopFailures(int max = 3) =>
        _failBranches.Take(max).ToList();

    public IReadOnlyList<string> RetryHints() => _failBranches.Select(DescribeFail).ToList();

    /// <summary>Dozwolone CTA w Summary wg docs/ui/51 i docs/ui/54.</summary>
    public IReadOnlyList<MissionCta> AllowedCtas()
    {
        if (Phase != RoundPhase.Summary) return Array.Empty<MissionCta>();
        return Outcome switch
        {
            RoundOutcome.Success => new[] { MissionCta.NextMission, MissionCta.Home },
            RoundOutcome.Partial => new[]
            {
                MissionCta.Retry, MissionCta.RetryWithBots, MissionCta.ChangeRole,
                MissionCta.NextMission, MissionCta.Home,
            },
            RoundOutcome.Fail => new[]
            {
                MissionCta.Retry, MissionCta.RetryWithBots, MissionCta.ChangeRole,
                MissionCta.ReturnToBriefing, MissionCta.Home,
            },
            _ => Array.Empty<MissionCta>(),
        };
    }

    /// <summary>Szybki restart do Countdown, ten sam seed lub wariant (docs/ui/54).</summary>
    public void Retry(bool useVariant)
    {
        if (Seed == null) throw new InvalidOperationException("Brak seed do ponowienia.");
        Start(Seed, useVariant);
    }

    public RoundPhase[] PhaseLine => new[]
    {
        RoundPhase.Countdown, RoundPhase.Active, RoundPhase.Recovery, RoundPhase.Summary
    };

    // ── internals ──────────────────────────────────────────────────────────

    private bool Advance(RoundPhase from, RoundPhase to)
    {
        if (Phase != from) return false;
        SetPhase(to);
        return true;
    }

    private void SetPhase(RoundPhase p)
    {
        if (Phase == p) return;
        Phase = p;
        OnPhaseChanged?.Invoke(p);
    }

    public static RoundOutcome ComputeOutcome(GradingInputs i)
    {
        bool allDone = i.ObjectivesTotal > 0 && i.ObjectivesCompleted >= i.ObjectivesTotal;
        bool noneDone = i.ObjectivesTotal == 0 || i.ObjectivesCompleted == 0;
        bool fail = i.HasCriticalFail || i.FailBranches.Count > 0 || noneDone;
        if (fail) return RoundOutcome.Fail;
        return allDone ? RoundOutcome.Success : RoundOutcome.Partial;
    }

    public static RoundGrade ComputeGrade(GradingInputs i, RoundOutcome outcome) =>
        ComputeGrade(i, outcome, RoundBalanceThresholds.Default);

    public static RoundGrade ComputeGrade(GradingInputs i, RoundOutcome outcome, RoundBalanceThresholds b)
    {
        char letter = outcome == RoundOutcome.Fail
            ? 'F'
            : i.Score >= b.GradeS ? 'S'
            : i.Score >= b.GradeA ? 'A'
            : i.Score >= b.GradeB ? 'B'
            : i.Score >= b.GradeC ? 'C' : 'D';

        int stars = 0;
        if (outcome != RoundOutcome.Fail)
        {
            bool noCrit = !i.HasCriticalFail && i.FailBranches.Count == 0;
            bool half = i.ObjectivesTotal == 0 ||
                i.ObjectivesCompleted >= (int)Math.Ceiling(i.ObjectivesTotal / 2.0);
            bool allDone = i.ObjectivesTotal > 0 && i.ObjectivesCompleted >= i.ObjectivesTotal;
            int breaches = i.SlaBreaches < 0 ? 0 : i.SlaBreaches;
            if (i.Score >= b.Star3 && noCrit && i.UnitLosses == 0 && i.ReadinessBonus > 0 && allDone && breaches == 0) stars = 3;
            else if (i.Score >= b.Star2 && half && i.TimeMetricsOk && breaches <= b.MaxBreachesTwoStars) stars = 2;
            else stars = 1;
        }

        string? advice = outcome == RoundOutcome.Fail ? BuildAdvice(i) : null;
        return new RoundGrade(letter, stars, outcome, advice);
    }

    /// <summary>
    /// Punkty kary SLA wg polityki serwera (docs/implementation/53): naruszenia x prog kary z contentu.
    /// Serwer odejmuje kare od wyniku; klient liczy ja tylko do wiersza raportu (bez podwojnego odejmowania).
    /// </summary>
    public static int ComputeSlaPenalty(int slaBreaches, RoundBalanceThresholds b) =>
        (slaBreaches < 0 ? 0 : slaBreaches) * Math.Max(0, b.SlaPenalty);

    private static string BuildAdvice(GradingInputs i)
    {
        if (i.FailBranches.Count > 0) return "Popraw: " + string.Join(", ", i.FailBranches.Select(DescribeFail));
        if (i.HasCriticalFail) return "Pilnuj incydentow krytycznych (shared action).";
        return "Odbierz i obsluz wiecej incydentow.";
    }

    private static string DescribeFail(FailReason r) => r switch
    {
        FailReason.ObjectiveCritical => "cel krytyczny nieosiagniety",
        FailReason.Timer => "przekroczony czas",
        FailReason.CascadingOverload => "przeciazenie sluzb",
        FailReason.WrongPrioritization => "zla priorytetyzacja",
        FailReason.CityPressureCollapse => "zapadnecie cisnienia miasta",
        FailReason.TeamReadinessBreakdown => "rozklad gotowosci zespolu",
        _ => "nieznany",
    };
}
