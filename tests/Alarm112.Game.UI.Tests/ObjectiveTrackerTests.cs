using System;
using System.Linq;
using Alarm112.Game.Scripts.Session;
using Xunit;

namespace Alarm112.Game.Tests;

public class ObjectiveTrackerTests
{
    private static readonly DateTime T0 = new(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Add_StartsLocked_AndRejectsDuplicates()
    {
        var t = new ObjectiveTracker();
        var o = t.Add("o1", "OBJ.O1", ObjectivePriority.High);
        Assert.Equal(ObjectiveStatus.Locked, o.Status);
        Assert.Throws<InvalidOperationException>(() => t.Add("o1", "X", ObjectivePriority.Low));
        Assert.Throws<ArgumentException>(() => t.Add("   ", "X", ObjectivePriority.Low));
    }

    [Fact]
    public void Unlock_Activates_ThenAdvanceCompletes()
    {
        var t = new ObjectiveTracker();
        t.Add("o1", "OBJ", ObjectivePriority.Medium);
        Assert.True(t.Unlock("o1"));
        Assert.Equal(ObjectiveStatus.Active, t.Find("o1")!.Status);
        Assert.True(t.Advance("o1", 0.4f));
        Assert.Equal(0.4f, t.Find("o1")!.Progress);
        Assert.True(t.Advance("o1", 0.6f));
        Assert.Equal(ObjectiveStatus.Completed, t.Find("o1")!.Status);
        Assert.Equal(1f, t.Find("o1")!.Progress);
    }

    [Fact]
    public void AtRisk_ThenAdvance_ReturnsToActive()
    {
        var t = new ObjectiveTracker();
        t.Add("o1", "OBJ", ObjectivePriority.High);
        t.Unlock("o1");
        Assert.True(t.MarkAtRisk("o1"));
        Assert.Equal(ObjectiveStatus.AtRisk, t.Find("o1")!.Status);
        Assert.True(t.Advance("o1", 0.2f));
        Assert.Equal(ObjectiveStatus.Active, t.Find("o1")!.Status);
    }

    [Fact]
    public void Fail_MarksFailed_PushesCritical_AndSetsFailure()
    {
        var t = new ObjectiveTracker();
        t.Add("o1", "OBJ", ObjectivePriority.Critical);
        t.Unlock("o1");
        Assert.True(t.Fail("o1"));
        Assert.Equal(ObjectiveStatus.Failed, t.Find("o1")!.Status);
        Assert.True(t.HasFailure);
        Assert.Contains(t.Feed, e => e.Kind == FeedKind.ObjectiveFailed && e.IsCritical);
    }

    [Fact]
    public void MissionGate_FiresTrue_WhenAllCompleted()
    {
        var t = new ObjectiveTracker();
        t.Add("a", "A", ObjectivePriority.High);
        t.Add("b", "B", ObjectivePriority.High);
        var gates = new System.Collections.Generic.List<bool>();
        t.OnMissionGate += v => gates.Add(v);

        t.Unlock("a"); t.Unlock("b");
        t.Complete("a");
        Assert.DoesNotContain(true, gates);   // nie wszystkie jeszcze
        t.Complete("b");
        Assert.Contains(true, gates);
        Assert.True(t.IsMissionComplete);
    }

    [Fact]
    public void Feed_GroupsConsecutiveLowPriority()
    {
        var t = new ObjectiveTracker();
        t.Push(FeedKind.TeamWarning, "w1", ObjectivePriority.Low, T0);
        t.Push(FeedKind.TeamWarning, "w2", ObjectivePriority.Low, T0.AddSeconds(1));
        t.Push(FeedKind.TeamWarning, "w3", ObjectivePriority.Low, T0.AddSeconds(2));
        Assert.Single(t.Feed);
        Assert.Equal(3, t.Feed[0].Count);
        Assert.Equal("w3", t.Feed[0].Message);
    }

    [Fact]
    public void Feed_NonLowBetweenLow_BreaksGrouping()
    {
        var t = new ObjectiveTracker();
        t.Push(FeedKind.TeamWarning, "w1", ObjectivePriority.Low, T0);
        t.Push(FeedKind.ObjectiveAdvanced, "h", ObjectivePriority.High, T0);
        t.Push(FeedKind.TeamWarning, "w2", ObjectivePriority.Low, T0);
        Assert.Equal(3, t.Feed.Count);
    }

    [Fact]
    public void VisibleFeed_TrimsToEight_DroppingOldestNonCritical()
    {
        var t = new ObjectiveTracker();
        for (int i = 0; i < 12; i++)
            t.Push(i % 2 == 0 ? FeedKind.DispatchIssued : FeedKind.DispatchSuccess, "m" + i,
                ObjectivePriority.High, T0);
        var visible = t.VisibleFeed(T0);
        Assert.Equal(ObjectiveTracker.MaxFeedEntries, visible.Count);
        Assert.Equal("m4", visible[0].Message);
        Assert.Equal("m11", visible[^1].Message);
    }

    [Fact]
    public void VisibleFeed_PinsRecentCriticalEntry()
    {
        var t = new ObjectiveTracker();
        t.Push(FeedKind.MissionCompleteGate, "GATE", ObjectivePriority.Critical, T0);
        for (int i = 0; i < 9; i++)
            t.Push(i % 2 == 0 ? FeedKind.DispatchIssued : FeedKind.DispatchSuccess, "h" + i,
                ObjectivePriority.High, T0);
        var visible = t.VisibleFeed(T0.AddSeconds(1));
        Assert.Equal(ObjectiveTracker.MaxFeedEntries, visible.Count);
        Assert.Equal(FeedKind.MissionCompleteGate, visible[0].Kind);
    }

    [Fact]
    public void Reset_ClearsObjectivesAndFeed()
    {
        var t = new ObjectiveTracker();
        t.Add("o", "O", ObjectivePriority.Low);
        t.Push(FeedKind.TeamWarning, "w", ObjectivePriority.High, T0);
        t.Reset();
        Assert.Empty(t.Objectives);
        Assert.Empty(t.Feed);
    }
}
