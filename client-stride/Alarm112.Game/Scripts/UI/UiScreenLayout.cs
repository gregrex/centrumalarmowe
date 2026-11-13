// Layout of every tappable element in design space (1080 x 1800, docs/ui/20, docs/ui/21).
//
// The Stride renderer draws these rects and the hit test reads the same numbers, so pointer input
// cannot drift from what is on screen. Non-interactive decoration stays in the renderer; only
// elements that fire a UiAction are declared here (docs/implementation/57).
using System;
using System.Globalization;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

public static class UiScreenLayout
{
    /// <summary>Gap and size of the four role chips in the ActiveShift bottom rail (docs/ui/30).</summary>
    public const float RoleChipGap = 24f;
    public const float RoleChipHeight = 84f;

    /// <summary>Report CTA row: the single placeholder card is split into three finger-sized CTAs (docs/ui/54).</summary>
    public const float ReportCtaY = 1360f;
    public const float ReportCtaHeight = 160f;
    public const float ReportCtaGap = 16f;

    public static UiTarget HomeCta() =>
        new("home-cta", UiAction.Advance, 56f, 360f, 968f, 168f);

    public static UiTarget HomeCenterCard() =>
        new("home-center-card", UiAction.SelectWidget, 56f, 560f, 472f, 140f, "quick-play");

    public static UiTarget HomeCoopCard() =>
        new("home-coop-card", UiAction.SelectWidget, 552f, 560f, 472f, 140f, "coop-party");

    /// <summary>Widget rows share one column so a thumb never has to hunt for the tap band.</summary>
    public static float HomeWidgetRowY(int index) => 748f + index * 78f;

    public static UiTarget HomeWidgetRow(int index) =>
        new(
            "home-widget-" + index.ToString(CultureInfo.InvariantCulture),
            UiAction.SelectWidget,
            56f,
            HomeWidgetRowY(index),
            968f,
            64f,
            WidgetIdAt(index));

    public static IReadOnlyList<UiTarget> HomeTargets()
    {
        var targets = new List<UiTarget> { HomeCta(), HomeCenterCard(), HomeCoopCard() };
        for (var index = 0; index < MenuFlowController.HomeWidgets.Count; index++)
        {
            targets.Add(HomeWidgetRow(index));
        }

        return targets;
    }

    /// <summary>Briefing CTA: the card that used to need Enter (docs/ui/20 pointer input).</summary>
    public static UiTarget BriefingStartCard() =>
        new("briefing-start", UiAction.Advance, 96f, 1330f, 888f, 160f);

    /// <summary>QuickPlay is the role-selection screen of the slice (docs/ui/30): the four role
    /// chips stay tappable (PickRole) and this CTA starts the duty, mirroring keyboard Advance
    /// (docs/ui/20). Draw and hit test read these same numbers (docs/implementation/57).</summary>
    public const float QuickPlayStartY = 1380f;
    public const float QuickPlayStartHeight = 120f;
    public static UiTarget QuickPlayStartCard() =>
        new("quickplay-start", UiAction.Advance, 96f, QuickPlayStartY, 888f, QuickPlayStartHeight);

    public static IReadOnlyList<UiTarget> ReportTargets()
    {
        var width = ReportCtaWidth();
        return new List<UiTarget>
        {
            new("report-home", UiAction.ReportHome, 56f, ReportCtaY, width, ReportCtaHeight),
            new("report-retry", UiAction.ReportRetry, 56f + width + ReportCtaGap, ReportCtaY, width, ReportCtaHeight),
            new("report-next", UiAction.ReportNextMission, 56f + 2f * (width + ReportCtaGap), ReportCtaY, width, ReportCtaHeight),
        };
    }

    public static float ReportCtaWidth() =>
        (968f - 2f * ReportCtaGap) / 3f;

    /// <summary>ActiveShift bottom rail: the four role chips are tappable so a missing coop player
    /// can be replaced by a thumb, not only by a keyboard (docs/ui/30, AGENTS.md rule 8).</summary>
    public static float ActiveShiftBottomBandHeight() =>
        Math.Clamp(ViewportScaleModel.DesignHeight * 0.15f, 114f, 156f);

    public static float ActiveShiftBottomY() =>
        ViewportScaleModel.DesignHeight - ActiveShiftBottomBandHeight();

    public static float RoleChipWidth() =>
        RoleChipWidth(RoleType.All.Count);

    public static float RoleChipWidth(int chipCount) =>
        (ViewportScaleModel.DesignWidth - (chipCount + 1) * RoleChipGap) / Math.Max(1, chipCount);

    public static UiTarget RoleChip(int index, string roleType)
    {
        var width = RoleChipWidth();
        return new(
            "role-chip-" + index.ToString(CultureInfo.InvariantCulture),
            UiAction.PickRole,
            RoleChipGap + index * (width + RoleChipGap),
            ActiveShiftBottomY() + 24f,
            width,
            RoleChipHeight,
            roleType);
    }

    /// <summary>Settings overlay: reduced motion, mute, the volume slider and the close card.
    /// The panel itself is (120,420,840,900); every row stays inside it.</summary>
    public static UiTarget SettingsReducedMotionRow() =>
        new("settings-reduced-motion", UiAction.ToggleReducedMotion, 160f, 556f, 760f, 56f);

    public static UiTarget SettingsMuteChip() =>
        new("settings-mute", UiAction.ToggleMute, 160f, 676f, 240f, 56f);

    public static UiTarget SettingsVolumeTrack() =>
        new("settings-volume", UiAction.VolumeSlider, 424f, 676f, 496f, 56f, "volume");

    public static UiTarget SettingsCloseCard() =>
        new("settings-close", UiAction.ToggleSettings, 160f, 1160f, 760f, 72f);

    /// <summary>FTUE overlay: tap to continue or skip, matching the Enter and Escape keys (docs/ui/56).</summary>
    public static UiTarget FtueNextCard() =>
        new("ftue-next", UiAction.Advance, 160f, 1160f, 760f, 72f);

    public static UiTarget FtueSkipCard() =>
        new("ftue-skip", UiAction.GoHome, 160f, 1240f, 760f, 64f);

    /// <summary>Boot splash is dismissed by any tap, so its hit target covers the whole viewport
    /// and is added last: a tap can never reach the Home widgets drawn underneath (docs/implementation/71).</summary>
    public static UiTarget SplashDismissTarget() =>
        new("splash-dismiss", UiAction.Advance, 0f, 0f, ViewportScaleModel.DesignWidth, ViewportScaleModel.DesignHeight);

    /// <summary>Coop lobby banner on CoopSelect: join code, roster, ready counter and the lobby CTAs.
    /// The Draw pass and the hit test read these numbers, so a tap can never miss what is drawn
    /// (docs/implementation/61_LOBBY_READY_PRESENCE.md).</summary>
    public const float LobbyBannerX = 120f;
    public const float LobbyBannerWidth = 840f;
    public const float LobbyBannerY = 1424f;
    public const float LobbyBannerHeight = 256f;
    public const float LobbyCodeX = 152f;
    public const float LobbyCodeY = 1438f;
    public const float LobbyBadgeX = 700f;
    public const float LobbyBadgeY = 1444f;
    public const float LobbyReadyCounterY = 1500f;
    public const float LobbySlotX = 152f;
    public const float LobbySlotY = 1536f;
    public const float LobbySlotPitch = 200f;
    public const float LobbySlotWidth = 192f;
    public const float LobbySlotHeight = 28f;
    public const float LobbySlotStatusY = 1566f;
    public const float LobbySlotStatusHeight = 24f;
    public const float LobbyButtonY = 1590f;
    public const float LobbyButtonHeight = 52f;
    public const float LobbyKeyHintsY = 1650f;

    /// <summary>CoopSelect with no lobby yet: one card, so the finger does the same job as the C key.</summary>
    public static UiTarget LobbyCreateCard() =>
        new("lobby-create", UiAction.LobbyCreate, 152f, 1438f, 480f, 88f);

    public static UiTarget LobbyReadyCard() =>
        new("lobby-ready", UiAction.LobbyReady, 152f, LobbyButtonY, 280f, LobbyButtonHeight);

    public static UiTarget LobbyStartCard() =>
        new("lobby-start", UiAction.LobbyStart, 452f, LobbyButtonY, 280f, LobbyButtonHeight);

    public static UiTarget LobbyLeaveCard() =>
        new("lobby-leave", UiAction.LobbyLeave, 752f, LobbyButtonY, 188f, LobbyButtonHeight);

    public static float LobbySlotPositionX(int index) =>
        LobbySlotX + index * LobbySlotPitch;
    /// <summary>ActiveShift rails: top band and rail top are shared by the Draw pass and the hit
    /// test, so the dispatch panel cannot drift from the top bar it sits under (docs/ui/30).
    /// </summary>
    public static float ActiveShiftTopHeight() =>
        Math.Clamp(ViewportScaleModel.DesignHeight * 0.09f, 62f, 88f);

    public static float ActiveShiftRailTop() =>
        ActiveShiftTopHeight() + 4f;

    /// <summary>Dispatch panel on the right rail of ActiveShift: units, targets, actions and the
    /// send card. The renderer draws and the hit test reads these same numbers
    /// (docs/implementation/65_DISPATCH_PANEL.md).</summary>
    public const float DispatchRailWidth = 240f;
    public const float DispatchRailInset = 16f;
    public const float DispatchUnitPitch = 140f;
    public const float DispatchUnitHeight = 128f;
    public const float DispatchTargetPitch = 110f;
    public const float DispatchTargetHeight = 96f;
    public const float DispatchActionPitch = 74f;
    public const float DispatchActionHeight = 64f;
    public const float DispatchSendHeight = 96f;

    public static float DispatchRailX() =>
        ViewportScaleModel.DesignWidth - DispatchRailWidth;

    public static float DispatchPanelWidth() =>
        DispatchRailWidth - 2f * DispatchRailInset;

    public static float DispatchUnitRowY(int index) =>
        ActiveShiftRailTop() + 118f + index * DispatchUnitPitch;

    public static float DispatchTargetRowY(int index) =>
        ActiveShiftRailTop() + 586f + index * DispatchTargetPitch;

    public static float DispatchActionRowY(int index) =>
        ActiveShiftRailTop() + 962f + index * DispatchActionPitch;

    public static float DispatchDetailY() =>
        ActiveShiftRailTop() + 1272f;

    public static float DispatchSendY() =>
        ActiveShiftRailTop() + 1310f;

    /// <summary>Unit card: the id travels as the payload, so a tap selects the same unit the
    /// rail shows and never a second copy of the roster.</summary>
    public static UiTarget DispatchUnitRow(int index, string unitId) =>
        new(
            "dispatch-unit-" + index.ToString(CultureInfo.InvariantCulture),
            UiAction.DispatchPickUnit,
            DispatchRailX() + DispatchRailInset,
            DispatchUnitRowY(index),
            DispatchPanelWidth(),
            DispatchUnitHeight,
            unitId);

    public static UiTarget DispatchTargetRow(int index, string incidentId) =>
        new(
            "dispatch-target-" + index.ToString(CultureInfo.InvariantCulture),
            UiAction.DispatchPickIncident,
            DispatchRailX() + DispatchRailInset,
            DispatchTargetRowY(index),
            DispatchPanelWidth(),
            DispatchTargetHeight,
            incidentId);

    public static UiTarget DispatchActionCard(int index, string wireCode) =>
        new(
            "dispatch-action-" + index.ToString(CultureInfo.InvariantCulture),
            UiAction.DispatchPickAction,
            DispatchRailX() + DispatchRailInset,
            DispatchActionRowY(index),
            DispatchPanelWidth(),
            DispatchActionHeight,
            wireCode);

    public static UiTarget DispatchSendCard() =>
        new("dispatch-send", UiAction.DispatchSend, DispatchRailX() + DispatchRailInset, DispatchSendY(), DispatchPanelWidth(), DispatchSendHeight);


    /// <summary>Width of the left rail in ActiveShift. DrawActiveShift and the hit test read
    /// this single number, so the intake panel cannot drift from the events rail above it.</summary>
    public static float ActiveShiftLeftRailWidth() =>
        Math.Clamp(ViewportScaleModel.DesignWidth * 0.20f, 220f, 330f);

    /// <summary>Intake panel (operator HUD) on the left rail of ActiveShift, under the events rail.
    /// Cards, the escalate action and the send card share these numbers between the draw pass and
    /// the hit test (docs/implementation/66_OPERATOR_INTAKE_PANEL.md).</summary>
    public const float IntakeRailInset = 16f;
    public const int IntakeCardSlots = 3;
    public const float IntakeCardPitch = 120f;
    public const float IntakeCardHeight = 108f;
    public const float IntakeFilterHeight = 44f;
    public const float IntakeActionHeight = 64f;
    public const float IntakeSendHeight = 96f;

    /// <summary>Offset from the rail top; keeps the panel clear of the three event rows above it.</summary>
    public const float IntakePanelOffset = 700f;

    public static float IntakeRailX() =>
        0f;

    public static float IntakePanelWidth() =>
        ActiveShiftLeftRailWidth() - 2f * IntakeRailInset;

    public static float IntakePanelTop() =>
        ActiveShiftRailTop() + IntakePanelOffset;

    /// <summary>Category filter row sits between the panel header and the first card, so the
    /// cards and the escalate card both move down by the same offset.</summary>
    public static float IntakeFilterY() =>
        IntakePanelTop() + 56f;

    public static float IntakeCardRowY(int index) =>
        IntakePanelTop() + 112f + index * IntakeCardPitch;

    public static float IntakeActionY() =>
        IntakePanelTop() + 112f + IntakeCardSlots * IntakeCardPitch;

    public static float IntakeDetailY() =>
        IntakeActionY() + IntakeActionHeight + 8f;

    public static float IntakeSendY() =>
        IntakeDetailY() + 16f;

    /// <summary>Card row: the incident id travels as the payload, so a tap selects exactly the card
    /// the rail shows instead of a second copy of the queue.</summary>
    public static UiTarget IntakeCardRow(int index, string incidentId) =>
        new(
            "intake-card-" + index.ToString(CultureInfo.InvariantCulture),
            UiAction.IntakePickCard,
            IntakeRailX() + IntakeRailInset,
            IntakeCardRowY(index),
            IntakePanelWidth(),
            IntakeCardHeight,
            incidentId);

    public static UiTarget IntakeActionCard(string wireCode) =>
        new("intake-action", UiAction.IntakePickAction, IntakeRailX() + IntakeRailInset, IntakeActionY(), IntakePanelWidth(), IntakeActionHeight, wireCode);

    public static UiTarget IntakeSendCard() =>
        new("intake-send", UiAction.IntakeSend, IntakeRailX() + IntakeRailInset, IntakeSendY(), IntakePanelWidth(), IntakeSendHeight);

    /// <summary>Filter chip: one tap cycles ALL -> first category -> next -> ALL, so the operator
    /// never needs a dropdown on a phone screen (docs/implementation/67).</summary>
    public static UiTarget IntakeFilterCard() =>
        new("intake-filter", UiAction.IntakeCycleFilter, IntakeRailX() + IntakeRailInset, IntakeFilterY(), IntakePanelWidth(), IntakeFilterHeight);
    private static string WidgetIdAt(int index)
    {
        if (index < 0 || index >= MenuFlowController.HomeWidgets.Count)
            throw new ArgumentOutOfRangeException(nameof(index));

        return MenuFlowController.HomeWidgets[index].Id;
    }

}
