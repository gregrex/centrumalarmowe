using Alarm112.Application.Models;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// MVP: serwer liczy ocenę raportu z telemetrii zapisanego snapshotu (incydenty + jednostki)
/// przy użyciu progów z round_grading.json. Reguły oceny i gwiazdek odzwierciedlają
/// klienta RoundFlowModel.ComputeGrade. Fail-safe: brak lub niespoójny config => defaulty.
/// </summary>
internal static class SessionReportGrader
{
    public const int DefaultGradeS = 900;
    public const int DefaultGradeA = 800;
    public const int DefaultGradeB = 700;
    public const int DefaultGradeC = 600;
    public const int DefaultStar3 = 900;
    public const int DefaultStar2 = 700;
    public const int DefaultSlaPenalty = 40;
    public const int DefaultMaxBreachesForTwoStars = 2;
    public const int MaxBreachesForTwoStarsCeiling = 10;
    public const int MaxSlaPenalty = 200;

    // Wagi MVP (docs/gameplay/31, wejścia gradacji): przejście pełne, eskalacja częściowa,
    // incydent otwarty niski, porażka zero. Wynik skalowany do 0..1000; kara za utratę jednostki.
    private const int ResolvedPoints = 100;
    private const int EscalatedPoints = 50;
    private const int OpenPoints = 30;
    private const int MaxPointsPerIncident = 100;
    private const int UnitLossPenalty = 60;

    private static readonly string[] LostUnitStatuses = { "lost", "destroyed", "disabled", "offline", "down", "wrecked" };

    /// <summary>Uzupełnia progi z configu; niespoójne lub nieobecne pola wracają do defaultów.</summary>
    internal static GradingThresholds ResolveThresholds(RoundGradingConfigJson? config)
    {
        int s = DefaultGradeS;
        int a = DefaultGradeA;
        int b = DefaultGradeB;
        int c = DefaultGradeC;
        if (config?.Grades is { } grades && IsCoherent(grades.S, grades.A, grades.B, grades.C))
        {
            s = grades.S;
            a = grades.A;
            b = grades.B;
            c = grades.C;
        }

        int star3 = DefaultStar3;
        int star2 = DefaultStar2;
        if (config?.Stars is { } stars && stars.Three > 0 && stars.Three >= stars.Two && stars.Two >= 0)
        {
            star3 = stars.Three;
            star2 = stars.Two;
        }

        int slaPenalty = DefaultSlaPenalty;
        if (config?.SlaPenalty is { } penalty && penalty >= 0)
        {
            slaPenalty = Math.Min(penalty, MaxSlaPenalty);
        }

        // Tolerancja naruszen SLA dla dwoch gwiazdek (docs/implementation/53); 0 = doslowne "utrzymane SLA" z docs/gameplay/29.
        int maxBreaches = DefaultMaxBreachesForTwoStars;
        if (config?.SlaMaxBreachesTwoStars is { } allowed && allowed >= 0)
        {
            maxBreaches = Math.Min(allowed, MaxBreachesForTwoStarsCeiling);
        }

        return new GradingThresholds(s, a, b, c, star3, star2, slaPenalty, maxBreaches);
    }

    /// <summary>Liczy literę oceny, gwiazdki i wynik na podstawie telemetrii incydentów/jednostek.</summary>
    internal static ServerReportGrade Grade(
        IReadOnlyCollection<IncidentDto> incidents,
        IReadOnlyCollection<DispatchUnitDto> units,
        GradingThresholds thresholds)
    {
        var resolved = incidents.Count(i => StatusEquals(i.Status, "resolved"));
        var failed = incidents.Count(i => StatusEquals(i.Status, "failed"));
        var escalated = incidents.Count(i => StatusEquals(i.Status, "escalated"));
        int total = incidents.Count;
        int open = total - resolved - failed - escalated;
        int unitLosses = units.Count(u => IsLostUnit(u.Status));
        int slaBreaches = IncidentSlaPolicy.CountBreaches(incidents);

        int score = ComputeScore(total, resolved, escalated, open, unitLosses, slaBreaches, thresholds.SlaPenalty);
        bool isFail = failed > 0 || total == 0 || resolved == 0;

        string letter = isFail
            ? "F"
            : score >= thresholds.GradeS ? "S"
            : score >= thresholds.GradeA ? "A"
            : score >= thresholds.GradeB ? "B"
            : score >= thresholds.GradeC ? "C" : "D";

        int stars = ComputeStars(score, total, resolved, failed, escalated, unitLosses, slaBreaches, thresholds);
        return new ServerReportGrade(letter, stars, score, resolved, failed, escalated, open, unitLosses, slaBreaches);
    }

    private static int ComputeScore(int total, int resolved, int escalated, int open, int unitLosses, int slaBreaches, int slaPenalty)
    {
        if (total <= 0)
            return 0;
        int points = resolved * ResolvedPoints + escalated * EscalatedPoints + open * OpenPoints;
        int maxPoints = total * MaxPointsPerIncident;
        int baseScore = (int)Math.Round((double)points / maxPoints * 1000.0);
        return Math.Clamp(baseScore - unitLosses * UnitLossPenalty - slaBreaches * slaPenalty, 0, 1000);
    }

    private static int ComputeStars(int score, int total, int resolved, int failed, int escalated, int unitLosses, int slaBreaches, GradingThresholds thresholds)
    {
        // ReadinessBonus MVP = brak strat jednostek; TimeMetricsOk MVP = naruszenia SLA w progu (docs/implementation/53).
        bool noCrit = failed == 0 && escalated == 0;
        bool half = total == 0 || resolved >= (int)Math.Ceiling(total / 2.0);
        bool allDone = total > 0 && resolved >= total;
        if (score >= thresholds.Star3 && noCrit && unitLosses == 0 && allDone && slaBreaches == 0)
            return 3;
        if (score >= thresholds.Star2 && half && slaBreaches <= thresholds.MaxBreachesForTwoStars)
            return 2;
        return 1;
    }

    private static bool IsCoherent(int s, int a, int b, int c) => s >= a && a >= b && b >= c && c >= 0;

    private static bool StatusEquals(string status, string expected) =>
        string.Equals(status, expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsLostUnit(string status) =>
        LostUnitStatuses.Any(state => string.Equals(status, state, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Progi ocen/gwiazdek (MVP, fail-safe defaulty) dla gradacji raportu po stronie serwera.</summary>
internal sealed record GradingThresholds(
    int GradeS,
    int GradeA,
    int GradeB,
    int GradeC,
    int Star3,
    int Star2,
    int SlaPenalty = SessionReportGrader.DefaultSlaPenalty,
    int MaxBreachesForTwoStars = SessionReportGrader.DefaultMaxBreachesForTwoStars);

/// <summary>Wynik gradacji serwera: litera, gwiazdki, wynik oraz policzone telemetrie incydentów i jednostek.</summary>
internal sealed record ServerReportGrade(
    string Letter,
    int Stars,
    int Score,
    int Resolved,
    int Failed,
    int Escalated,
    int Open,
    int UnitLosses,
    int SlaBreaches);
