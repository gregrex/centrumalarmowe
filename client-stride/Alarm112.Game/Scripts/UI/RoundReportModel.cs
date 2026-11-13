using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Game.Scripts.Session;

namespace Alarm112.Game.Scripts.UI;

// Silnikowo niezalezny view model ekranu raportu (docs/ui/47, docs/ui/51, docs/ui/54).
// Mapuje RoundFlowModel (ocena, wynik, CTA, galazie porazki) na gotowe wiersze UI.
// Render (Stride/C# UI) jest cienka warstwa; autorytetem tresci raportu jest ta klasa.
// Serwer pozostaje autorytetem wyniku - model tylko prezentuje to, co dostal od RoundFlowModel.
public sealed class RoundReportModel
{
    public const string Title = "Raport z dyzuru";

    public string GradeLabel { get; private set; } = "";
    public string StarsText { get; private set; } = "";
    public string OutcomeLabel { get; private set; } = "";
    public string Advice { get; private set; } = "";
    public IReadOnlyList<string> FailureLines { get; private set; } = Array.Empty<string>();

    /// <summary>Wiersze statystyk SLA (licznik naruszen, punkty kary, bramka gwiazdek) - docs/implementation/53.</summary>
    public IReadOnlyList<string> MetricLines { get; private set; } = Array.Empty<string>();

    /// <summary>Wiersze narracyjne raportu (BestMoment/BiggestRisk z drutu serwera); puste gdy serwer nic nie niesie.</summary>
    public IReadOnlyList<string> HighlightLines { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> CtaLabels { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<MissionCta> Ctas { get; private set; } = Array.Empty<MissionCta>();
    public bool IsReady { get; private set; }

    /// <summary>Buduje wiersze raportu z RoundFlowModel. Poza Summary model nie jest gotowy.</summary>
    public void Build(RoundFlowModel flow)
    {
        if (flow == null) throw new ArgumentNullException(nameof(flow));

        if (flow.Phase != RoundPhase.Summary)
        {
            Reset();
            return;
        }

        var grade = flow.Grade;
        if (grade == null)
        {
            Reset();
            return;
        }

        GradeLabel = "Ocena: " + grade.Letter;
        StarsText = FormatStars(grade.Stars);
        OutcomeLabel = OutcomeText(flow.Outcome);
        FailureLines = flow.RetryHints().Take(3).ToList();
        MetricLines = SlaLines(flow);
        HighlightLines = NarrativeLines(flow);
        Ctas = flow.AllowedCtas();
        CtaLabels = Ctas.Select(Label).ToList();
        Advice = AdviceText(flow, grade);
        IsReady = true;
    }

    private void Reset()
    {
        GradeLabel = "";
        StarsText = "";
        OutcomeLabel = "";
        Advice = "";
        FailureLines = Array.Empty<string>();
        MetricLines = Array.Empty<string>();
        HighlightLines = Array.Empty<string>();
        CtaLabels = Array.Empty<string>();
        Ctas = Array.Empty<MissionCta>();
        IsReady = false;
    }

    public static string FormatStars(int stars)
    {
        int filled = Math.Clamp(stars, 0, 3);
        return new string('\u2605', filled) + new string('\u2606', 3 - filled);
    }

    public static string OutcomeText(RoundOutcome outcome) => outcome switch
    {
        RoundOutcome.Success => "Misja wykonana",
        RoundOutcome.Partial => "Czesciowy sukces",
        RoundOutcome.Fail => "Misja nieudana",
        _ => "Brak wyniku",
    };

    public static string Label(MissionCta cta) => cta switch
    {
        MissionCta.Retry => "Powtorz misje",
        MissionCta.RetryWithBots => "Powtorz z botami",
        MissionCta.ChangeRole => "Zmien role",
        MissionCta.NextMission => "Nastepna misja",
        MissionCta.ReturnToBriefing => "Wroc do briefingu",
        MissionCta.Home => "Menu glowne",
        _ => "",
    };

    /// <summary>
    /// Wiersze SLA raportu: licznik naruszen + punkty kary (kare odejmuje serwer) + bramka gwiazdek.
    /// Limit naruszen do 2 gwiazdek i prog kary to content (data/config/round_grading.json).
    /// </summary>
    private static IReadOnlyList<string> SlaLines(RoundFlowModel flow)
    {
        int breaches = Math.Max(0, flow.SlaBreaches);
        var lines = new List<string>();
        if (breaches == 0)
        {
            lines.Add("SLA: 0 naruszen - pelne punkty");
            return lines;
        }

        int penalty = RoundFlowModel.ComputeSlaPenalty(breaches, flow.Balance);
        lines.Add("SLA: " + breaches + " " + BreachWord(breaches) + " (-" + penalty + " pkt)");
        int limit = flow.Balance.MaxBreachesTwoStars;
        lines.Add(breaches <= limit
            ? "Limit SLA " + limit + " zachowany - max 2 gwiazdki"
            : "Limit SLA " + limit + " przekroczony - 1 gwiazdka");
        return lines;
    }

    /// <summary>Wiersze narracyjne z pól BestMoment/BiggestRisk; etykiety HUD bez diakrytykow.</summary>
    private static IReadOnlyList<string> NarrativeLines(RoundFlowModel flow)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(flow.BestMoment))
            lines.Add("NAJLEPSZY MOMENT: " + flow.BestMoment!.Trim());
        if (!string.IsNullOrWhiteSpace(flow.BiggestRisk))
            lines.Add("NAJWEKSZE RYZYKO: " + flow.BiggestRisk!.Trim());
        return lines;
    }

    /// <summary>Odmiana liczebnikowa UI: 1 naruszenie, 2-4 naruszenia, pozostale naruszen.</summary>
    public static string BreachWord(int breaches)
    {
        int abs = Math.Abs(breaches);
        if (abs == 1) return "naruszenie";
        int mod10 = abs % 10;
        int mod100 = abs % 100;
        if (mod10 >= 2 && mod10 <= 4 && mod100 is < 12 or > 14) return "naruszenia";
        return "naruszen";
    }

    private static string AdviceText(RoundFlowModel flow, RoundGrade grade)
    {
        if (flow.Outcome == RoundOutcome.Fail)
            return grade.RetryAdvice ?? "Centrum nie dalo rady - sprobuj ponownie.";
        if (flow.Outcome == RoundOutcome.Partial)
            return "Ogarnij brakujace zgloszenia i pilnuj priorytetow.";
        return "Bez zmian - powtorz wariant dla lepszego wyniku.";
    }
}
