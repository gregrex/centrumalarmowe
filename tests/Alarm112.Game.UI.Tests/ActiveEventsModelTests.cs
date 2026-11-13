// Testy raila aktywnych zdarzen: projekcja snapshotu sesji na panel HUD (docs/ui/00,
// docs/implementation/64_ACTIVE_EVENTS_PANEL.md). Sort i progi sa lustrzane z IncidentSlaPolicy.
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

public class ActiveEventsModelTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    private static IncidentDto Open(string id, string severity, int ageSeconds = 0, bool breached = false) =>
        new(id, "Zgloszenie " + id, "medyczne", severity, "Centrum", "open",
            BaseUtc.AddSeconds(-ageSeconds), breached ? BaseUtc.AddSeconds(-ageSeconds - 1) : default(DateTimeOffset?));

    [Fact]
    public void Thresholds_DefaultsMirrorServerSlaPolicy()
    {
        var rules = new ActiveEventThresholds();

        Assert.Equal(75, rules.CriticalSeconds);
        Assert.Equal(150, rules.HighSeconds);
        Assert.Equal(240, rules.MediumSeconds);
        Assert.Equal(300, rules.LowSeconds);
    }

    [Fact]
    public void Thresholds_Sanitize_ClampsToHealthyRange()
    {
        var rules = new ActiveEventThresholds(1, 5000, 0, 100000).Sanitize();

        Assert.Equal(ActiveEventThresholds.MinSeconds, rules.CriticalSeconds);
        Assert.Equal(ActiveEventThresholds.MaxSeconds, rules.HighSeconds);
        Assert.Equal(ActiveEventThresholds.MinSeconds, rules.MediumSeconds);
        Assert.Equal(ActiveEventThresholds.MaxSeconds, rules.LowSeconds);
    }

    [Fact]
    public void Thresholds_SecondsFor_IsCaseInsensitiveAndFallsBackToLow()
    {
        var rules = new ActiveEventThresholds();

        Assert.Equal(75, rules.SecondsFor("CRITICAL"));
        Assert.Equal(150, rules.SecondsFor("High"));
        Assert.Equal(300, rules.SecondsFor("unknown"));
        Assert.Equal(300, rules.SecondsFor(null));
    }

    [Fact]
    public void Thresholds_AdoptFromWire_OverridesOnlyThatSeverity()
    {
        var rules = new ActiveEventThresholds().AdoptFromWire("high", 90);

        Assert.Equal(90, rules.HighSeconds);
        Assert.Equal(75, rules.CriticalSeconds);
    }

    [Fact]
    public void Thresholds_AdoptFromWire_NonPositiveOrUnknownSeverity_KeepsValues()
    {
        var rules = new ActiveEventThresholds();

        Assert.Equal(75, rules.AdoptFromWire("critical", 0).CriticalSeconds);
        Assert.Equal(75, rules.AdoptFromWire("critical", null).CriticalSeconds);
        Assert.Equal(75, rules.AdoptFromWire("ghost", 40).CriticalSeconds);
        Assert.Equal(ActiveEventThresholds.MaxSeconds, rules.AdoptFromWire("critical", 99999).CriticalSeconds);
    }

    [Fact]
    public void Board_Apply_SortsBySeverityThenAgeThenId()
    {
        var board = new ActiveEventsBoard();
        var incidents = new List<IncidentDto>
        {
            Open("b-low", "low", 10),
            Open("a-high-old", "high", 40),
            Open("c-critical", "critical", 5),
            Open("d-high-new", "high", 5),
        };

        board.Apply(incidents, new ActiveEventThresholds(), BaseUtc);

        Assert.Equal(new[] { "c-critical", "a-high-old", "d-high-new" }, board.Rows.Select(row => row.IncidentId).ToArray());
        Assert.Equal(4, board.OpenCount);
    }

    [Fact]
    public void Board_Apply_ResolvedAndFailedLeaveTheRail()
    {
        var board = new ActiveEventsBoard();
        var incidents = new List<IncidentDto>
        {
            Open("keep", "high"),
            new("done", "Resolved", "medyczne", "critical", "Centrum", "resolved", BaseUtc.AddSeconds(-5), null),
            new("lost", "Failed", "medyczne", "critical", "Centrum", "FAILED", BaseUtc.AddSeconds(-5), null),
        };

        board.Apply(incidents, new ActiveEventThresholds(), BaseUtc);

        Assert.Equal(1, board.OpenCount);
        Assert.Equal(new[] { "keep" }, board.Rows.Select(row => row.IncidentId).ToArray());
        Assert.Equal(0, board.CriticalCount);
    }

    [Fact]
    public void Board_Apply_NullIncidentsStillConfirmsSnapshot()
    {
        var board = new ActiveEventsBoard();

        board.Apply(null, null, BaseUtc);

        Assert.True(board.HasSnapshot);
        Assert.Equal(0, board.OpenCount);
        Assert.Empty(board.Rows);
    }

    [Fact]
    public void Board_Apply_RowsAreCappedButCountersCountAllOpen()
    {
        var board = new ActiveEventsBoard();
        var incidents = Enumerable.Range(1, 5).Select(index => Open("id" + index, "critical", 200)).ToList();

        board.Apply(incidents, new ActiveEventThresholds(), BaseUtc);

        Assert.Equal(ActiveEventsBoard.MaxRows, board.Rows.Count);
        Assert.Equal(5, board.OpenCount);
        Assert.Equal(5, board.CriticalCount);
        Assert.Equal(5, board.LateCount);
    }

    [Fact]
    public void Board_Apply_MissingOpenedAtIsNeverLate()
    {
        var board = new ActiveEventsBoard();
        var noTime = new IncidentDto("fresh", "Brak czasu", "medyczne", "critical", "Centrum", "open", null, null);

        board.Apply(new[] { noTime }, new ActiveEventThresholds(), BaseUtc.AddYears(5));

        Assert.Equal(0, board.LateCount);
        Assert.Equal(75, board.Rows[0].SecondsRemaining);
        Assert.False(board.Rows[0].IsLate);
    }

    [Fact]
    public void Board_Apply_ServerBreachFlagMakesRowLateEvenWithFreshClock()
    {
        var board = new ActiveEventsBoard();

        board.Apply(new[] { Open("stamped", "low", 0, breached: true) }, new ActiveEventThresholds(), BaseUtc);

        var row = board.Rows[0];
        Assert.True(row.IsBreachedByServer);
        Assert.True(row.IsLate);
        Assert.Equal(1, board.BreachedByServer);
        Assert.Equal(1, board.LateCount);
        Assert.Contains("PO TERMINIE", row.Label);
    }

    [Fact]
    public void Board_Apply_LocalOverdueUsesThresholdForSeverity()
    {
        var board = new ActiveEventsBoard();

        board.Apply(new[] { Open("old", "critical", 100) }, new ActiveEventThresholds(), BaseUtc);

        Assert.True(board.Rows[0].IsOverdueLocal);
        Assert.Equal("0:00", board.Rows[0].ClockText);
        Assert.Equal(1, board.LateCount);
        Assert.Equal(0, board.BreachedByServer);
    }

    [Fact]
    public void Board_Apply_AdoptsWireThresholdsForTheClock()
    {
        var board = new ActiveEventsBoard();

        board.Apply(new[] { Open("slow", "critical", 100) }, new ActiveEventThresholds(CriticalSeconds: 600), BaseUtc);

        Assert.Equal("8:20", board.Rows[0].ClockText);
        Assert.False(board.Rows[0].IsLate);
    }

    [Fact]
    public void Row_LabelAndDetailText_AreRailFriendly()
    {
        var row = new ActiveEventRow("i1", "Wypadek na ulicy", "critical", "Centrum", "open", 75, false, false);

        Assert.Equal("KRYT  Wypadek na ulicy  1:15", row.Label);
        Assert.Equal("CENTRUM  SLA 1:15", row.DetailText);
        Assert.True(row.IsCritical);
    }

    [Fact]
    public void Row_MissingZoneFallsBackToQuestion()
    {
        var row = new ActiveEventRow("i2", "  ", "low", "   ", "open", 30, false, true);

        Assert.StartsWith("STREFA ?", row.DetailText);
        Assert.Contains("SLA PRZEKROCZONE", row.DetailText);
        Assert.Equal("NIS", row.SeverityLabel);
    }

    [Fact]
    public void Row_SeverityLabelsMapEveryLevel()
    {
        Assert.Equal("WYS", new ActiveEventRow("a", "t", "high", "z", "open", 1, false, false).SeverityLabel);
        Assert.Equal("SR", new ActiveEventRow("b", "t", "Medium", "z", "open", 1, false, false).SeverityLabel);
        Assert.Equal("NIS", new ActiveEventRow("c", "t", "dziwne", "z", "open", 1, false, false).SeverityLabel);
    }

    [Fact]
    public void Row_BlankTitleFallsBackToIncidentId()
    {
        var board = new ActiveEventsBoard();
        var blank = new IncidentDto("id-42", "   ", "medyczne", "low", "Centrum", "open", BaseUtc, null);

        board.Apply(new[] { blank }, new ActiveEventThresholds(), BaseUtc);

        Assert.Contains("id-42", board.Rows[0].Label);
    }

    [Fact]
    public void Board_SummaryTextOmitsLateSegmentWhenNothingIsLate()
    {
        var board = new ActiveEventsBoard();
        board.Apply(new[] { Open("calm", "low", 5) }, new ActiveEventThresholds(), BaseUtc);

        Assert.Equal("1 AKTYWNE  0 KRYT", board.SummaryText);
    }

    [Fact]
    public void Board_SummaryTextShowsLateCounter()
    {
        var board = new ActiveEventsBoard();
        board.Apply(new[] { Open("late", "critical", 300) }, new ActiveEventThresholds(), BaseUtc);

        Assert.Equal("1 AKTYWNE  1 KRYT  1 PO TERMINIE", board.SummaryText);
    }

    [Fact]
    public void Board_ResetClearsRailAndSnapshotFlag()
    {
        var board = new ActiveEventsBoard();
        board.Apply(new[] { Open("one", "high", 400, breached: true) }, new ActiveEventThresholds(), BaseUtc);

        board.Reset();

        Assert.False(board.HasSnapshot);
        Assert.Empty(board.Rows);
        Assert.Equal(0, board.OpenCount);
        Assert.Equal(0, board.LateCount);
        Assert.Equal(0, board.BreachedByServer);
    }
}

