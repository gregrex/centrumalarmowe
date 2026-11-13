// The renderer draws these rects and the hit test reads them, so a layout that leaves the canvas,
// overlaps two controls, or drops below the finger minimum becomes an untappable button on a phone
// (docs/ui/20_UI_HUD.md, docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md).
using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class UiScreenLayoutTests
{
    private static UiHitMap Map(params UiTarget[] targets)
    {
        var map = new UiHitMap();
        map.Rebuild(targets);
        return map;
    }

    private static IEnumerable<UiTarget> EveryTarget()
    {
        foreach (var target in UiScreenLayout.HomeTargets())
            yield return target;
        foreach (var target in UiScreenLayout.ReportTargets())
            yield return target;
        yield return UiScreenLayout.BriefingStartCard();
        yield return UiScreenLayout.SettingsReducedMotionRow();
        yield return UiScreenLayout.SettingsMuteChip();
        yield return UiScreenLayout.SettingsVolumeTrack();
        yield return UiScreenLayout.SettingsCloseCard();
        yield return UiScreenLayout.FtueNextCard();
        yield return UiScreenLayout.FtueSkipCard();
        yield return UiScreenLayout.LobbyCreateCard();
        yield return UiScreenLayout.LobbyReadyCard();
        yield return UiScreenLayout.LobbyStartCard();
        yield return UiScreenLayout.LobbyLeaveCard();
        for (var index = 0; index < 3; index++)
            yield return UiScreenLayout.DispatchUnitRow(index, "unit-" + index);
        for (var index = 0; index < 3; index++)
            yield return UiScreenLayout.DispatchTargetRow(index, "target-" + index);
        for (var index = 0; index < DispatchActions.Kinds.Length; index++)
            yield return UiScreenLayout.DispatchActionCard(index, DispatchActions.Kinds[index].WireCode());
        yield return UiScreenLayout.DispatchSendCard();
        for (var index = 0; index < RoleType.All.Count; index++)
            yield return UiScreenLayout.RoleChip(index, RoleType.All[index]);
    }

    [Fact]
    public void HomeTargets_AreTheTwoCardsTheCtaAndEveryWidgetRow()
    {
        Assert.Equal(3 + MenuFlowController.HomeWidgets.Count, UiScreenLayout.HomeTargets().Count);
    }

    [Fact]
    public void EveryInteractiveTarget_StaysInsideTheDesignCanvas()
    {
        foreach (var target in EveryTarget())
        {
            Assert.True(target.X >= 0f, target.Id + " left");
            Assert.True(target.Y >= 0f, target.Id + " top");
            Assert.True(target.X + target.W <= ViewportScaleModel.DesignWidth, target.Id + " right");
            Assert.True(target.Y + target.H <= ViewportScaleModel.DesignHeight, target.Id + " bottom");
        }
    }

    [Fact]
    public void EveryInteractiveTarget_GrowsToTheFingerMinimum()
    {
        var map = new UiHitMap();
        foreach (var target in EveryTarget())
        {
            var bounds = map.ExpandedBounds(target);
            Assert.True(bounds.Right - bounds.Left >= map.MinTapSize, target.Id + " width");
            Assert.True(bounds.Bottom - bounds.Top >= map.MinTapSize, target.Id + " height");
        }
    }

    [Fact]
    public void TargetIds_AreUniqueAcrossEveryScreen()
    {
        var ids = EveryTarget().Select(target => target.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void ReportCtaRow_FillsTheRowAndNeverOverlaps()
    {
        var ctas = UiScreenLayout.ReportTargets();
        var width = UiScreenLayout.ReportCtaWidth();

        Assert.Equal(3, ctas.Count);
        Assert.Equal(968f, width * 3f + 2f * UiScreenLayout.ReportCtaGap, 3);
        for (var index = 1; index < ctas.Count; index++)
            Assert.True(ctas[index].X - ctas[index - 1].X - width >= UiScreenLayout.ReportCtaGap, ctas[index].Id);
        Assert.Equal(56f + 3f * width + 2f * UiScreenLayout.ReportCtaGap, ctas[2].X + ctas[2].W, 3);
    }

    [Fact]
    public void ReportCtaActions_MapToTheThreeReportChoices()
    {
        Assert.Equal(
            new[] { UiAction.ReportHome, UiAction.ReportRetry, UiAction.ReportNextMission },
            UiScreenLayout.ReportTargets().Select(target => target.Action).ToArray());
    }

    [Fact]
    public void RoleChips_FitTheBottomRailWithoutOverlapping()
    {
        var width = UiScreenLayout.RoleChipWidth();
        for (var index = 0; index < RoleType.All.Count; index++)
        {
            var chip = UiScreenLayout.RoleChip(index, RoleType.All[index]);
            Assert.Equal(width, chip.W, 3);
            Assert.True(chip.X + chip.W <= ViewportScaleModel.DesignWidth, chip.Id);
            Assert.True(chip.Y + chip.H <= ViewportScaleModel.DesignHeight, chip.Id);
            if (index > 0)
                Assert.True(chip.X - UiScreenLayout.RoleChip(index - 1, RoleType.All[index - 1]).X - width >= UiScreenLayout.RoleChipGap, chip.Id);
        }
    }

    [Fact]
    public void RoleChipPayloads_AreTheConfiguredRoles()
    {
        for (var index = 0; index < RoleType.All.Count; index++)
            Assert.Equal(RoleType.All[index], UiScreenLayout.RoleChip(index, RoleType.All[index]).Payload);
    }

    [Fact]
    public void RoleChips_CarveOutTheBottomRailOfTheActiveShift()
    {
        var band = UiScreenLayout.ActiveShiftBottomBandHeight();
        var railTop = UiScreenLayout.ActiveShiftBottomY();

        Assert.InRange(band, 114f, 156f);
        Assert.Equal(ViewportScaleModel.DesignHeight - band, railTop, 3);
        Assert.True(railTop <= UiScreenLayout.RoleChip(0, RoleType.All[0]).Y, "rail top");
        Assert.True(UiScreenLayout.RoleChip(0, RoleType.All[0]).Y + UiScreenLayout.RoleChipHeight <= ViewportScaleModel.DesignHeight, "chip bottom");
    }

    [Fact]
    public void SettingsRows_StayInsideTheSettingsPanel()
    {
        var rows = new[]
        {
            UiScreenLayout.SettingsReducedMotionRow(),
            UiScreenLayout.SettingsMuteChip(),
            UiScreenLayout.SettingsVolumeTrack(),
            UiScreenLayout.SettingsCloseCard(),
        };

        foreach (var row in rows)
        {
            Assert.True(row.X >= 120f && row.X + row.W <= 960f, row.Id + " horizontal");
            Assert.True(row.Y >= 420f && row.Y + row.H <= 1320f, row.Id + " vertical");
        }
    }

    [Fact]
    public void MuteChipAndVolumeTrack_DoNotStealEachOtherSTaps()
    {
        var mute = UiScreenLayout.SettingsMuteChip();
        var track = UiScreenLayout.SettingsVolumeTrack();

        Assert.True(track.X - (mute.X + mute.W) >= UiScreenLayout.RoleChipGap, "gap");
        Assert.Equal(UiAction.VolumeSlider, track.Action);
        Assert.Equal("volume", track.Payload);
    }

    [Fact]
    public void FtueRows_HitTheNearestCard_SoTheSharedBandIsDeterministic()
    {
        var map = Map(UiScreenLayout.FtueNextCard(), UiScreenLayout.FtueSkipCard());

        Assert.Equal("ftue-next", map.HitTest(540f, 1230f)?.Id);
        Assert.Equal("ftue-skip", map.HitTest(540f, 1237f)?.Id);
        Assert.Equal("ftue-next", map.HitTest(540f, 1170f)?.Id);
    }

    [Fact]
    public void HomeWidgetRows_ShareOneColumnAndASingleTapBand()
    {
        var first = UiScreenLayout.HomeWidgetRow(0);
        var second = UiScreenLayout.HomeWidgetRow(1);

        Assert.Equal(first.X, second.X, 3);
        Assert.Equal(first.W, second.W, 3);
        Assert.True(second.Y - first.Y >= first.H, "vertical gap");
        Assert.Equal(MenuFlowController.HomeWidgets[0].Id, first.Payload);
    }

    [Fact]
    public void HomeAndBriefingCallsToAction_AreFingerSizedWithoutGrowth()
    {
        var cta = UiScreenLayout.HomeCta();
        var start = UiScreenLayout.BriefingStartCard();

        Assert.True(cta.W >= 96f && cta.H >= 96f, "home cta");
        Assert.True(start.W >= 96f && start.H >= 96f, "briefing cta");
        Assert.Equal(UiAction.Advance, start.Action);
        Assert.Equal(UiAction.Advance, cta.Action);
    }

    [Fact]
    public void HomeStackOrder_StaysCta_Cards_WidgetRows()
    {
        var targets = UiScreenLayout.HomeTargets();

        Assert.True(targets[0].Y < targets[1].Y, "cta above cards");
        Assert.True(UiScreenLayout.HomeWidgetRowY(0) > UiScreenLayout.HomeCenterCard().Y + UiScreenLayout.HomeCenterCard().H, "rows below cards");
    }

    [Fact]
    public void LobbyCards_StayInsideTheBanner_AndNeverOverlap()
    {
        var cards = new[]
        {
            UiScreenLayout.LobbyReadyCard(),
            UiScreenLayout.LobbyStartCard(),
            UiScreenLayout.LobbyLeaveCard(),
        };

        foreach (var card in cards)
        {
            Assert.True(card.Y >= UiScreenLayout.LobbyBannerY, card.Id + " top");
            Assert.True(card.Y + card.H <= UiScreenLayout.LobbyBannerY + UiScreenLayout.LobbyBannerHeight, card.Id + " bottom");
            Assert.True(card.X >= UiScreenLayout.LobbyBannerX, card.Id + " left");
            Assert.True(card.X + card.W <= UiScreenLayout.LobbyBannerX + UiScreenLayout.LobbyBannerWidth, card.Id + " right");
        }

        Assert.True(UiScreenLayout.LobbyStartCard().X >= UiScreenLayout.LobbyReadyCard().X + UiScreenLayout.LobbyReadyCard().W, "start after ready");
        Assert.True(UiScreenLayout.LobbyLeaveCard().X >= UiScreenLayout.LobbyStartCard().X + UiScreenLayout.LobbyStartCard().W, "leave after start");
        Assert.Equal(
            new[] { UiAction.LobbyReady, UiAction.LobbyStart, UiAction.LobbyLeave },
            cards.Select(card => card.Action).ToArray());
    }

    [Fact]
    public void LobbySlotRow_StaysInsideTheBanner_AboveTheButtons()
    {
        for (var index = 0; index < RoleType.All.Count; index++)
        {
            var x = UiScreenLayout.LobbySlotPositionX(index);
            Assert.True(x >= UiScreenLayout.LobbyBannerX, "slot left " + index);
            Assert.True(x + UiScreenLayout.LobbySlotWidth <= UiScreenLayout.LobbyBannerX + UiScreenLayout.LobbyBannerWidth, "slot right " + index);
        }

        Assert.Equal(UiScreenLayout.LobbySlotX, UiScreenLayout.LobbySlotPositionX(0), 3);
        Assert.True(UiScreenLayout.LobbySlotStatusY + UiScreenLayout.LobbySlotStatusHeight <= UiScreenLayout.LobbyButtonY, "status above buttons");
        Assert.True(UiScreenLayout.LobbySlotY + UiScreenLayout.LobbySlotHeight <= UiScreenLayout.LobbySlotStatusY, "occupant above status");
        Assert.True(UiScreenLayout.LobbyKeyHintsY >= UiScreenLayout.LobbyBannerY, "hints inside the banner");
        Assert.True(UiScreenLayout.LobbyKeyHintsY + 26f <= UiScreenLayout.LobbyBannerY + UiScreenLayout.LobbyBannerHeight, "hints inside the banner bottom");
    }
    [Fact]
    public void DispatchRail_CardsStayOnCanvas_AndStackWithoutGaps()
    {
        for (var index = 0; index < 3; index++)
        {
            var unit = UiScreenLayout.DispatchUnitRow(index, "unit-" + index);
            var target = UiScreenLayout.DispatchTargetRow(index, "inc-" + index);
            var action = UiScreenLayout.DispatchActionCard(index, "a" + index);
            Assert.True(unit.Y + unit.H <= UiScreenLayout.DispatchTargetRowY(0), "unit row above targets");
            Assert.True(target.Y + target.H <= UiScreenLayout.DispatchActionRowY(0), "target row above actions");
            Assert.True(action.Y + action.H <= UiScreenLayout.DispatchDetailY(), "actions above the detail band");
            Assert.Equal(UiScreenLayout.DispatchPanelWidth(), unit.W, 3);
            Assert.Equal(UiScreenLayout.DispatchPanelWidth(), target.W, 3);
            Assert.Equal(UiScreenLayout.DispatchPanelWidth(), action.W, 3);
        }

        var send = UiScreenLayout.DispatchSendCard();
        Assert.True(send.Y + send.H <= ViewportScaleModel.DesignHeight, "send inside the canvas bottom");
        Assert.True(UiScreenLayout.DispatchSendY() >= UiScreenLayout.DispatchDetailY(), "send under the detail band");
        Assert.Equal(UiAction.DispatchSend, send.Action);
        Assert.Equal(UiScreenLayout.DispatchRailX() + UiScreenLayout.DispatchRailInset, send.X, 3);

        Assert.Equal(UiScreenLayout.DispatchUnitRowY(0) + UiScreenLayout.DispatchUnitPitch, UiScreenLayout.DispatchUnitRowY(1), 3);
        Assert.Equal(UiScreenLayout.DispatchTargetRowY(0) + UiScreenLayout.DispatchTargetPitch, UiScreenLayout.DispatchTargetRowY(1), 3);
        Assert.Equal(UiScreenLayout.DispatchActionRowY(0) + UiScreenLayout.DispatchActionPitch, UiScreenLayout.DispatchActionRowY(1), 3);
    }

    [Fact]
    public void DispatchRail_PayloadsCarryIdsAndCodes_SoTapsMatchTheModel()
    {
        Assert.Equal("u1", UiScreenLayout.DispatchUnitRow(0, "u1").Payload);
        Assert.Equal("i7", UiScreenLayout.DispatchTargetRow(2, "i7").Payload);
        Assert.Equal("reinforce", UiScreenLayout.DispatchActionCard(2, "reinforce").Payload);
        Assert.Equal(string.Empty, UiScreenLayout.DispatchSendCard().Payload ?? string.Empty);

        Assert.Equal(UiAction.DispatchPickUnit, UiScreenLayout.DispatchUnitRow(0, "u1").Action);
        Assert.Equal(UiAction.DispatchPickIncident, UiScreenLayout.DispatchTargetRow(0, "i1").Action);
        Assert.Equal(UiAction.DispatchPickAction, UiScreenLayout.DispatchActionCard(0, "assign").Action);
    }

    [Fact]
    public void IntakeRail_StacksWithoutGaps_AndClearsTheCanvasBottom()
    {
        Assert.Equal(220f, UiScreenLayout.ActiveShiftLeftRailWidth(), 3);
        Assert.Equal(UiScreenLayout.ActiveShiftLeftRailWidth() - 2f * UiScreenLayout.IntakeRailInset,
            UiScreenLayout.IntakePanelWidth(), 3);
        Assert.True(UiScreenLayout.IntakePanelTop() > UiScreenLayout.ActiveShiftRailTop(), "intake under the top bar");

        for (var index = 0; index < UiScreenLayout.IntakeCardSlots; index++)
        {
            var row = UiScreenLayout.IntakeCardRow(index, "inc-" + index);
            Assert.Equal(UiScreenLayout.IntakeRailX() + UiScreenLayout.IntakeRailInset, row.X, 3);
            Assert.Equal(UiScreenLayout.IntakePanelWidth(), row.W, 3);
            Assert.True(row.Y + row.H <= UiScreenLayout.IntakeActionY(), "cards above the escalate card");
        }

        var action = UiScreenLayout.IntakeActionCard("escalate");
        var send = UiScreenLayout.IntakeSendCard();
        Assert.Equal(UiScreenLayout.IntakePanelWidth(), action.W, 3);
        Assert.Equal(UiScreenLayout.IntakePanelWidth(), send.W, 3);
        Assert.True(action.Y + action.H <= UiScreenLayout.IntakeDetailY(), "action above the detail band");
        Assert.True(UiScreenLayout.IntakeDetailY() <= send.Y, "detail band above the send card");
        Assert.True(send.Y + send.H <= ViewportScaleModel.DesignHeight - 120f, "send clears the key hints");

        Assert.Equal(UiScreenLayout.IntakeCardRowY(0) + UiScreenLayout.IntakeCardPitch, UiScreenLayout.IntakeCardRowY(1), 3);
        Assert.Equal(UiScreenLayout.IntakePanelTop() + 112f, UiScreenLayout.IntakeCardRowY(0), 3);
        Assert.Equal(UiScreenLayout.IntakePanelTop() + 56f, UiScreenLayout.IntakeFilterY(), 3);
        Assert.True(UiScreenLayout.IntakeFilterY() + UiScreenLayout.IntakeFilterHeight <= UiScreenLayout.IntakeCardRowY(0), "filter above the first card");
        Assert.True(UiScreenLayout.IntakeCardRowY(UiScreenLayout.IntakeCardSlots - 1) + UiScreenLayout.IntakeCardHeight <= UiScreenLayout.IntakeActionY(), "last card above the escalate card");
    }

    [Fact]
    public void IntakeRail_PayloadsCarryIdsAndCodes_SoTapsMatchTheModel()
    {
        Assert.Equal("intake-card-0", UiScreenLayout.IntakeCardRow(0, "u1").Id);
        Assert.Equal("intake-card-2", UiScreenLayout.IntakeCardRow(2, "u2").Id);
        Assert.Equal("intake-action", UiScreenLayout.IntakeActionCard("escalate").Id);
        Assert.Equal("intake-send", UiScreenLayout.IntakeSendCard().Id);

        Assert.Equal("inc-7", UiScreenLayout.IntakeCardRow(2, "inc-7").Payload);
        Assert.Equal("escalate", UiScreenLayout.IntakeActionCard("escalate").Payload);
        Assert.Equal(string.Empty, UiScreenLayout.IntakeSendCard().Payload ?? string.Empty);

        Assert.Equal(UiAction.IntakePickCard, UiScreenLayout.IntakeCardRow(0, "u1").Action);
        Assert.Equal(UiAction.IntakePickAction, UiScreenLayout.IntakeActionCard("escalate").Action);
        Assert.Equal(UiAction.IntakeSend, UiScreenLayout.IntakeSendCard().Action);
    }


}
