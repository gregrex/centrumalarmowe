using System;
using System.Linq;
using Alarm112.Game.Scripts.Session;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.Tests;

public class BotFillTrackerTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FillEmptyRole_ActivatesBot_WithEmptySlotReason()
    {
        var t = new BotFillTracker(4);
        var fill = t.FillEmptyRole(RoleType.CallOperator, T0);

        Assert.True(t.IsBotControlled(RoleType.CallOperator));
        Assert.Equal(BotFillReason.EmptySlot, fill.Reason);
        Assert.Equal(RoleType.CallOperator, fill.Role);
        Assert.Equal(1, t.ActiveBotRoleCount);
    }

    [Fact]
    public void DisconnectTakeover_KeepsEarliestSinceOnRepeats()
    {
        var t = new BotFillTracker(4);
        var first = t.OnPlayerDisconnected(RoleType.Dispatcher, BotFillReason.Disconnect, "p1", T0);
        var later = t.OnPlayerDisconnected(RoleType.Dispatcher, BotFillReason.Afk, "p1", T0.AddMinutes(3));

        Assert.Equal(T0, first.SinceUtc);
        Assert.Equal(T0, later.SinceUtc);
        Assert.Equal(BotFillReason.Afk, later.Reason);
        Assert.Equal("p1", later.ReplacedPlayer);
    }

    [Fact]
    public void Reclaim_ReleasesRoleButKeepsAuditTrail()
    {
        var t = new BotFillTracker(4);
        t.OnPlayerDisconnected(RoleType.CrisisOfficer, BotFillReason.Disconnect, "p9", T0);
        t.RecordBotAction(RoleType.CrisisOfficer, "dispatch_unit", "wysłał zastęp", T0.AddSeconds(5));

        Assert.True(t.OnPlayerRejoined(RoleType.CrisisOfficer));
        Assert.False(t.IsBotControlled(RoleType.CrisisOfficer));
        Assert.Single(t.BotHistory(RoleType.CrisisOfficer));
        Assert.False(t.OnPlayerRejoined(RoleType.CrisisOfficer));
    }

    [Fact]
    public void BotHistory_IsCappedPerRole()
    {
        var t = new BotFillTracker(4);
        for (int i = 0; i < BotFillTracker.HistoryCapPerRole + 10; i++)
            t.RecordBotAction(RoleType.OperationsCoordinator, "log", "e" + i, T0.AddSeconds(i));

        var history = t.BotHistory(RoleType.OperationsCoordinator);
        Assert.Equal(BotFillTracker.HistoryCapPerRole, history.Count);
        Assert.Equal("e59", history[^1].Summary);
    }

    [Fact]
    public void Stabilization_WhenBotsHoldMoreThanHalf()
    {
        var t = new BotFillTracker(4);
        t.FillEmptyRole(RoleType.CallOperator, T0);
        t.FillEmptyRole(RoleType.Dispatcher, T0);
        Assert.False(t.IsStabilizationIndicated);

        t.FillEmptyRole(RoleType.CrisisOfficer, T0);
        Assert.True(t.IsStabilizationIndicated);
    }

    [Fact]
    public void SetExpectedRoleCount_ResetsThreshold()
    {
        var t = new BotFillTracker(4);
        t.FillEmptyRole(RoleType.Dispatcher, T0);
        Assert.False(t.IsStabilizationIndicated);

        t.SetExpectedRoleCount(1);
        Assert.True(t.IsStabilizationIndicated);
    }

    [Fact]
    public void Upsert_RejectsEmptyRole()
    {
        var t = new BotFillTracker(4);
        Assert.Throws<ArgumentException>(() => t.FillEmptyRole("  ", T0));
    }
}
