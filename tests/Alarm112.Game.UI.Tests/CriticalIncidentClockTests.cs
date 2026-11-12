// Rezerwa offline SLA dla otwartych criticali (docs/gameplay/09, docs/implementation/51).
// Drut round.state niesie SLA policzone przez serwer (docs/implementation/52); ten zegar\n// pilnuje reconnectu i trybu offline, a prog criticala przejmuje z drutu (AdoptServerSla).
using Alarm112.Game.Scripts.Session;

namespace Alarm112.Game.UI.Tests;

public class CriticalIncidentClockTests
{
    private static DateTime T0 => new DateTime(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Track_CriticalBelowSla_IsNotOverdue()
    {
        var clock = new CriticalIncidentClock();
        clock.Track("inc1", "Critical", T0);

        Assert.Equal(1, clock.OpenCriticalCount);
        Assert.False(clock.IsOverdue(T0.AddSeconds(CriticalIncidentClock.DefaultSlaSeconds - 1)));
    }

    [Fact]
    public void Track_CriticalAtSla_IsOverdue()
    {
        var clock = new CriticalIncidentClock();
        clock.Track("inc1", "Critical", T0);

        Assert.True(clock.IsOverdue(T0.AddSeconds(CriticalIncidentClock.DefaultSlaSeconds)));
    }

    [Fact]
    public void Track_PriorityIsCaseInsensitive_AndKeepsFirstOpenTime()
    {
        var clock = new CriticalIncidentClock();
        clock.Track("inc1", "critical", T0);
        clock.Track("inc1", "CRITICAL", T0.AddMinutes(10));

        Assert.Equal(1, clock.OpenCriticalCount);
        Assert.True(clock.IsOverdue(T0.AddSeconds(CriticalIncidentClock.DefaultSlaSeconds)));
    }

    [Fact]
    public void Track_NonCritical_IsIgnored()
    {
        var clock = new CriticalIncidentClock();
        clock.Track("inc1", "High", T0);

        Assert.Equal(0, clock.OpenCriticalCount);
        Assert.False(clock.IsOverdue(T0.AddSeconds(600)));
    }

    [Fact]
    public void Track_DowngradeToNonCritical_ClearsClock()
    {
        var clock = new CriticalIncidentClock();
        clock.Track("inc1", "Critical", T0);
        clock.Track("inc1", "Low", T0.AddSeconds(10));

        Assert.Equal(0, clock.OpenCriticalCount);
    }

    [Fact]
    public void Close_RemovesIncident_ResetClearsAll()
    {
        var clock = new CriticalIncidentClock();
        clock.Track("inc1", "Critical", T0);
        clock.Track("inc2", "Critical", T0);

        clock.Close("inc1");
        Assert.Equal(1, clock.OpenCriticalCount);

        clock.Reset();
        Assert.Equal(0, clock.OpenCriticalCount);
        Assert.False(clock.IsOverdue(T0.AddSeconds(600)));
    }

    [Fact]
    public void CustomSla_IsHonoured_InvalidSlaFallsBackToDefault()
    {
        var shortClock = new CriticalIncidentClock(5);
        shortClock.Track("inc1", "Critical", T0);
        Assert.True(shortClock.IsOverdue(T0.AddSeconds(5)));

        var clamped = new CriticalIncidentClock(0);
        clamped.Track("inc1", "Critical", T0);
        Assert.False(clamped.IsOverdue(T0.AddSeconds(CriticalIncidentClock.DefaultSlaSeconds - 1)));
        Assert.True(clamped.IsOverdue(T0.AddSeconds(CriticalIncidentClock.DefaultSlaSeconds)));
    }

    [Fact]
    public void Track_MissingId_IsNoOp()
    {
        var clock = new CriticalIncidentClock();
        clock.Track(null, "Critical", T0);
        clock.Track("   ", "Critical", T0);

        Assert.Equal(0, clock.OpenCriticalCount);
    }

    [Fact]
    public void AdoptServerSla_ServerThreshold_OverridesLocalThreshold()
    {
        var clock = new CriticalIncidentClock();
        clock.Track("inc1", "Critical", T0);
        clock.AdoptServerSla(30);

        Assert.Equal(30, clock.ServerSlaSeconds.GetValueOrDefault());
        Assert.Equal(30, clock.EffectiveSlaSeconds);
        Assert.False(clock.IsOverdue(T0.AddSeconds(29)));
        Assert.True(clock.IsOverdue(T0.AddSeconds(30)));
    }

    [Fact]
    public void AdoptServerSla_MissingOrNonPositive_ReturnsToLocalThreshold()
    {
        var clock = new CriticalIncidentClock(60);
        clock.AdoptServerSla(30);
        clock.AdoptServerSla(null);
        Assert.Equal(60, clock.EffectiveSlaSeconds);
        clock.AdoptServerSla(0);
        Assert.Equal(60, clock.EffectiveSlaSeconds);
        Assert.Null(clock.ServerSlaSeconds);
    }

    [Fact]
    public void AdoptServerSla_DoesNotTouchOpenIncidents()
    {
        var clock = new CriticalIncidentClock();
        clock.AdoptServerSla(75);
        Assert.Equal(0, clock.OpenCriticalCount);

        clock.Track("inc1", "Critical", T0);
        clock.AdoptServerSla(90);
        Assert.Equal(1, clock.OpenCriticalCount);
    }
}
