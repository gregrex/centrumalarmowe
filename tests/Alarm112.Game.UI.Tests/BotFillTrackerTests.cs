using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Contracts;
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
    public void Stabilization_WhenBotsHoldAtLeastHalfWithFloorOfTwo()
    {
        var t = new BotFillTracker(4);
        t.FillEmptyRole(RoleType.CallOperator, T0);
        Assert.False(t.IsStabilizationIndicated);

        t.FillEmptyRole(RoleType.Dispatcher, T0);
        Assert.True(t.IsStabilizationIndicated);

        t.SetExpectedRoleCount(5);
        Assert.False(t.IsStabilizationIndicated);
    }

    [Fact]
    public void SetExpectedRoleCount_ResetsThreshold()
    {
        var t = new BotFillTracker(5);
        t.FillEmptyRole(RoleType.Dispatcher, T0);
        t.FillEmptyRole(RoleType.CallOperator, T0);
        Assert.False(t.IsStabilizationIndicated);

        t.SetExpectedRoleCount(4);
        Assert.True(t.IsStabilizationIndicated);
    }

    [Fact]
    public void Upsert_RejectsEmptyRole()
    {
        var t = new BotFillTracker(4);
        Assert.Throws<ArgumentException>(() => t.FillEmptyRole("  ", T0));
    }

    [Fact]
    public void ApplyRoleSlots_ActivatesBotForBotOnlyRoles()
    {
        var t = new BotFillTracker(4);
        var slots = new List<RoleSlotDto>
        {
            new(RoleType.CallOperator, false, true, null),
            new(RoleType.Dispatcher, true, false, "p1"),
            new(RoleType.OperationsCoordinator, false, false, null),
            new(RoleType.CrisisOfficer, true, true, "p2")
        };

        var changes = t.ApplyRoleSlots(slots, T0);

        Assert.Single(changes);
        Assert.True(changes[0].Activated);
        Assert.Equal(RoleType.CallOperator, changes[0].Role);
        Assert.Equal(BotFillReason.EmptySlot, changes[0].Fill.Reason);
        Assert.Equal(1, t.ActiveBotRoleCount);
        Assert.False(t.IsBotControlled(RoleType.OperationsCoordinator));
    }

    [Fact]
    public void ApplyRoleSlots_ReleasesWhenHumanHoldsRole()
    {
        var t = new BotFillTracker(4);
        t.OnPlayerDisconnected(RoleType.Dispatcher, BotFillReason.Disconnect, "p1", T0);
        t.RecordBotAction(RoleType.Dispatcher, "dispatch_unit", "unit sent", T0.AddSeconds(2));

        var changes = t.ApplyRoleSlots(
            new List<RoleSlotDto> { new(RoleType.Dispatcher, true, false, "p1") },
            T0.AddSeconds(30));

        Assert.Single(changes);
        Assert.False(changes[0].Activated);
        Assert.Equal(BotFillReason.Disconnect, changes[0].Fill.Reason);
        Assert.False(t.IsBotControlled(RoleType.Dispatcher));
        Assert.Single(t.BotHistory(RoleType.Dispatcher));
    }

    [Fact]
    public void ApplyRoleSlots_KeepsExistingReasonAndReportsOnlyNewTakes()
    {
        var t = new BotFillTracker(4);
        t.OnPlayerDisconnected(RoleType.Dispatcher, BotFillReason.HighPing, "p7", T0);

        var repeat = t.ApplyRoleSlots(
            new List<RoleSlotDto> { new(RoleType.Dispatcher, false, true, null) },
            T0.AddMinutes(4));

        Assert.Empty(repeat);
        Assert.True(t.TryGetFill(RoleType.Dispatcher, out var fill));
        Assert.Equal(BotFillReason.HighPing, fill.Reason);
        Assert.Equal("p7", fill.ReplacedPlayer);
        Assert.Equal(T0, fill.SinceUtc);
    }

    [Fact]
    public void ApplyRoleSlots_SyncsExpectedRoleCountFromRoster()
    {
        var t = new BotFillTracker(4);
        Assert.Empty(t.ApplyRoleSlots(null, T0));
        Assert.Equal(4, t.ExpectedRoleCount);

        var changes = t.ApplyRoleSlots(new List<RoleSlotDto>
        {
            new(RoleType.CallOperator, false, true, null),
            new(RoleType.Dispatcher, false, true, null),
            new(RoleType.OperationsCoordinator, false, true, null)
        }, T0);

        Assert.Equal(3, changes.Count);
        Assert.Equal(3, t.ExpectedRoleCount);
        Assert.True(t.IsStabilizationIndicated);
    }

    [Fact]
    public void MergeServerHistory_IsIdempotentAndKeepsTheCap()
    {
        var t = new BotFillTracker(4);
        var entries = new List<BotActionLogEntry>();
        for (var i = 0; i < BotFillTracker.HistoryCapPerRole + 10; i++)
        {
            entries.Add(new BotActionLogEntry("s1", RoleType.OperationsCoordinator,
                "log", "reason " + i, T0.AddSeconds(i)));
        }

        Assert.Equal(BotFillTracker.HistoryCapPerRole + 10, t.MergeServerHistory(entries));

        var history = t.BotHistory(RoleType.OperationsCoordinator);
        Assert.Equal(BotFillTracker.HistoryCapPerRole, history.Count);
        Assert.Equal("reason 59", history[^1].Summary);
        Assert.Equal(BotFillTracker.HistoryCapPerRole, t.BotActionCount);

        var tail = entries.Skip(entries.Count - BotFillTracker.HistoryCapPerRole).ToList();
        Assert.Equal(0, t.MergeServerHistory(tail));
        Assert.Equal(0, t.MergeServerHistory(null));
        Assert.Equal(0, t.MergeServerHistory(Array.Empty<BotActionLogEntry>()));
    }

    [Fact]
    public void MergeServerHistory_BlankReasonBecomesNoSummary()
    {
        var t = new BotFillTracker(4);
        Assert.Equal(1, t.MergeServerHistory(new[]
        {
            new BotActionLogEntry("s1", RoleType.Dispatcher, "log", "   ", T0)
        }));

        Assert.Null(t.BotHistory(RoleType.Dispatcher)[0].Summary);
        Assert.Equal(0, t.MergeServerHistory(new[]
        {
            new BotActionLogEntry("s1", RoleType.Dispatcher, "log", "   ", T0)
        }));
    }

    [Fact]
    public void Reset_ClearsFillsAndAuditButKeepsTheThreshold()
    {
        var t = new BotFillTracker(4);
        t.FillEmptyRole(RoleType.CrisisOfficer, T0);
        t.RecordBotAction(RoleType.CrisisOfficer, "log", "entry", T0);
        Assert.Equal(1, t.BotActionCount);

        t.Reset();

        Assert.Equal(0, t.ActiveBotRoleCount);
        Assert.Equal(0, t.BotActionCount);
        Assert.Empty(t.ActiveFills);
        Assert.Null(t.LatestBotAction());
        Assert.Null(t.NewestFill());
        Assert.Equal(4, t.ExpectedRoleCount);
    }

    [Fact]
    public void LatestBotActionAndNewestFill_PickTheNewestAcrossRoles()
    {
        var t = new BotFillTracker(4);
        t.OnPlayerDisconnected(RoleType.CallOperator, BotFillReason.Disconnect, "p1", T0);
        t.OnPlayerDisconnected(RoleType.Dispatcher, BotFillReason.Afk, "p2", T0.AddMinutes(2));
        t.RecordBotAction(RoleType.CallOperator, "log", "earlier", T0.AddSeconds(10));
        t.RecordBotAction(RoleType.Dispatcher, "dispatch_unit", "later", T0.AddMinutes(3));

        Assert.Equal("dispatch_unit", t.LatestBotAction()?.ActionType);
        Assert.Equal(RoleType.Dispatcher, t.NewestFill()?.Role);

        Assert.True(t.OnPlayerRejoined(RoleType.Dispatcher));
        Assert.Equal(RoleType.CallOperator, t.NewestFill()?.Role);
    }
}
