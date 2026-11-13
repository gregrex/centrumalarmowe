// Source of truth: docs/ui/20_MAIN_MENU_META_PROGRESS_AND_SCENE_FLOW.md, docs/ui/36_HOME_TO_MISSION_COMPLETE_FLOW.md, docs/ui/21_MENU_WIDGETS_CARDS_AND_TRANSITIONS.md, docs/ui/30_ROLE_SELECTION_BOT_FILL_PREVIEW.md
using Alarm112.Game.Scripts.Session;

namespace Alarm112.Game.Scripts.UI;

public sealed class MenuFlowControllerTests
{
    [Fact]
    public void FreshController_StartsAtHome_WithNoSlotsOrStatus()
    {
        var flow = new MenuFlowController();
        Assert.Equal("Home", flow.ActiveStateKey);
        Assert.Equal(MenuOverlay.None, flow.Overlay);
        Assert.Null(flow.StatusMessage);
        Assert.Equal(-1, flow.FtueStep);
        Assert.Equal(1, flow.SelectionIndex);
        Assert.Equal("nowogrod-evening", flow.SceneTheme);
        Assert.False(flow.IsFtueRunning);
        Assert.False(flow.BotFillActive);
        Assert.Null(flow.SelectedRole);
        Assert.Empty(flow.Slots);
    }

    [Fact]
    public void AdvanceSequence_HomeBriefingActiveShiftReport_Home_MatchesFallbackHost()
    {
        var flow = new MenuFlowController();
        flow.Advance();
        Assert.Equal(MenuFlowState.QuickPlay, flow.State);
        Assert.Equal("SZYBKI DYŻUR — wybierz rolę.", flow.StatusMessage);
        flow.Advance();
        Assert.Equal(MenuFlowState.Briefing, flow.State);
        Assert.Equal("BRIEFING: BURZLIWA NOC - WYSOKI, BURZA  •  NOC  •  OK. 14 MIN.", flow.StatusMessage);
        flow.Advance();
        Assert.Equal(MenuFlowState.ActiveShift, flow.State);
        Assert.Equal("DYŻUR AKTYWNY - presja miasta rośnie, boty wspierają pozostałe role.", flow.StatusMessage);
        flow.Advance();
        Assert.Equal(MenuFlowState.Report, flow.State);
        Assert.Equal("RAPORT: KPI 03 • ETA 02 - SUKCES.", flow.StatusMessage);
        flow.Advance();
        Assert.Equal(MenuFlowState.Home, flow.State);
        Assert.Equal("MENU: 112 CENTRUM ALARMOWE - DYZUR TESTOWY.", flow.StatusMessage);
    }

    [Fact]
    public void OverlayBlocksFlow_FtueAdvanceSteps_ThenSettingsAdvanceClosesOverlay()
    {
        var flow = new MenuFlowController();
        flow.StartFtue();
        Assert.Equal(MenuOverlay.Ftue, flow.Overlay);
        Assert.Equal(0, flow.FtueStep);
        flow.Advance();
        Assert.Equal(MenuFlowState.Home, flow.State);
        Assert.Equal(1, flow.FtueStep);
        flow.SkipOverlay();
        flow.ToggleSettings();
        Assert.Equal(MenuOverlay.Settings, flow.Overlay);
        Assert.Equal("USTAWIENIA — redukcja animacji, audio, jakość.", flow.StatusMessage);
        flow.Advance();
        Assert.Equal(MenuOverlay.None, flow.Overlay);
        Assert.Null(flow.StatusMessage);
    }

    [Fact]
    public void BackSequence_ReturnsThroughQuickPlayAndBriefing_ThenHome()
    {
        var flow = new MenuFlowController();
        flow.Advance();
        flow.Advance();
        flow.Advance();
        Assert.Equal(MenuFlowState.ActiveShift, flow.State);
        flow.Back();
        Assert.Equal(MenuFlowState.Briefing, flow.State);
        Assert.Equal("WSTECZ: BRIEFING", flow.StatusMessage);
        flow.Back();
        Assert.Equal(MenuFlowState.QuickPlay, flow.State);
        Assert.Equal("WSTECZ: QUICKPLAY", flow.StatusMessage);
        flow.Back();
        Assert.Equal(MenuFlowState.Home, flow.State);
        Assert.Equal("MENU: 112 CENTRUM ALARMOWE - DYZUR TESTOWY.", flow.StatusMessage);
    }

    [Fact]
    public void BackWhileFtueRunning_OnlySkipsOverlay_LeavingStateAtHome()
    {
        var flow = new MenuFlowController();
        flow.StartFtue();
        flow.Back();
        Assert.Equal(MenuOverlay.None, flow.Overlay);
        Assert.Equal(MenuFlowState.Home, flow.State);
    }

    [Fact]
    public void InitializeSlotsForSolo_FillsThreeBots_AndKeepsLocalPlayerOnCallOperator()
    {
        var flow = new MenuFlowController();
        flow.InitializeSlots(false);
        Assert.Equal(4, flow.Slots.Count);
        for (int index = 0; index < 4; index++)
        {
            Assert.Equal(RoleType.All[index], flow.Slots[index].RoleType);
        }
        Assert.Equal(SlotState.PlayerAssigned, flow.Slots[0].State);
        Assert.Equal("GRACZ LOKALNY", flow.Slots[0].Occupant);
        Assert.Equal(string.Empty, flow.Slots[0].BotProfile);
        Assert.Equal(SlotState.BotAssigned, flow.Slots[1].State);
        Assert.Equal("BOT-DYSPO", flow.Slots[1].BotProfile);
        Assert.Equal(SlotState.BotAssigned, flow.Slots[2].State);
        Assert.Equal("BOT-OPS", flow.Slots[2].BotProfile);
        Assert.Equal(SlotState.BotAssigned, flow.Slots[3].State);
        Assert.Equal("BOT-KRYZ", flow.Slots[3].BotProfile);
        Assert.True(flow.BotFillActive);
        Assert.Equal(RoleType.CallOperator, flow.SelectedRole);
        Assert.Equal("Tryb jednoosobowy — role wspierane przez AI boty.", flow.StatusMessage);
    }

    [Fact]
    public void StartCoop_SelectsCoopState_InitializesBotFilledSlots_AndAnnouncesFallback()
    {
        var flow = new MenuFlowController();
        flow.StartCoop();
        Assert.Equal(MenuFlowState.CoopSelect, flow.State);
        Assert.Equal(4, flow.Slots.Count);
        Assert.True(flow.BotFillActive);
        Assert.Equal("COOP — sesja czeka na graczy, fallback: AI boty.", flow.StatusMessage);
    }

    [Fact]
    public void StartQuickPlay_SelectsQuickPlayState_AndAnnouncesRoleChoice()
    {
        var flow = new MenuFlowController();
        flow.StartQuickPlay();
        Assert.Equal(MenuFlowState.QuickPlay, flow.State);
        Assert.Equal("SZYBKI DYŻUR — wybierz rolę.", flow.StatusMessage);
    }

    [Fact]
    public void StartCampaign_SelectsCampaignState_AndAnnouncesFirstMission()
    {
        var flow = new MenuFlowController();
        flow.StartCampaign();
        Assert.Equal(MenuFlowState.CampaignSelect, flow.State);
        Assert.Equal("KAMPANIA: MISJA 01 — WIECZÓR, DWA ZGŁOSZENIA.", flow.StatusMessage);
    }

    [Fact]
    public void PickRoleForNonDefaultSlot_MovesLocalPlayer_AndRefillsPreviousSlotWithBot()
    {
        var flow = new MenuFlowController();
        flow.InitializeSlots(false);
        flow.PickRole(RoleType.Dispatcher);
        Assert.Equal(RoleType.Dispatcher, flow.SelectedRole);
        Assert.Equal(SlotState.PlayerAssigned, flow.Slots[1].State);
        Assert.Equal("GRACZ LOKALNY", flow.Slots[1].Occupant);
        Assert.Equal("BOT-DYSPO", flow.Slots[1].BotProfile);
        Assert.Equal(SlotState.BotAssigned, flow.Slots[0].State);
        Assert.Equal("BOT", flow.Slots[0].Occupant);
        Assert.Equal("BOT-OPER", flow.Slots[0].BotProfile);
        Assert.Equal(SlotState.BotAssigned, flow.Slots[2].State);
        Assert.Equal(SlotState.BotAssigned, flow.Slots[3].State);
        Assert.True(flow.BotFillActive);
        Assert.Equal("Rola: Dispatcher — boty obsadzą resztę.", flow.StatusMessage);
    }

    [Fact]
    public void PickRoleUnknown_RejectsSelection_AndLeavesSelectedRoleUntouched()
    {
        var flow = new MenuFlowController();
        flow.PickRole("Ghost");
        Assert.Equal("Nieznana rola: Ghost", flow.StatusMessage);
        Assert.Null(flow.SelectedRole);
    }

    [Fact]
    public void SelectQuickPlayAndContinueSession_BothStartQuickDuty()
    {
        var flow = new MenuFlowController();
        flow.Select("quick-play");
        Assert.Equal(MenuFlowState.QuickPlay, flow.State);
        flow.GoHome();
        flow.Select("continue-session");
        Assert.Equal(MenuFlowState.QuickPlay, flow.State);
    }

    [Fact]
    public void SelectCoopParty_AndCampaignProgress_OpenMatchingSelectionStates()
    {
        var flow = new MenuFlowController();
        flow.Select("coop-party");
        Assert.Equal(MenuFlowState.CoopSelect, flow.State);
        flow.GoHome();
        flow.Select("campaign-progress");
        Assert.Equal(MenuFlowState.CampaignSelect, flow.State);
    }

    [Fact]
    public void SelectSceneTheme_TogglesEveningToNight_AndReportsUppercasedTheme()
    {
        var flow = new MenuFlowController();
        flow.Select("scene-theme");
        Assert.Equal("nowogrod-night", flow.SceneTheme);
        Assert.Equal("SCENA: NOWOGROD-NIGHT", flow.StatusMessage);
    }

    [Fact]
    public void SelectSettings_OpensSettingsOverlay()
    {
        var flow = new MenuFlowController();
        flow.Select("settings");
        Assert.Equal(MenuOverlay.Settings, flow.Overlay);
    }

    [Fact]
    public void SelectFutureModuleWidget_ReportsDeferredMvpMessage()
    {
        var flow = new MenuFlowController();
        flow.Select("daily-challenge");
        Assert.Equal("MODUŁ DOSTĘPNY OD MVP: DAILY-CHALLENGE", flow.StatusMessage);
    }

    [Fact]
    public void FtueStepsSequence_ReachesEndWithCompletionStatus()
    {
        var flow = new MenuFlowController();
        flow.StartFtue();
        Assert.Equal(0, flow.FtueStep);
        flow.NextFtueStep();
        Assert.Equal(1, flow.FtueStep);
        flow.NextFtueStep();
        Assert.Equal(2, flow.FtueStep);
        flow.NextFtueStep();
        Assert.Equal(3, flow.FtueStep);
        flow.NextFtueStep();
        Assert.Equal(4, flow.FtueStep);
        Assert.Equal(MenuOverlay.Ftue, flow.Overlay);

        flow.NextFtueStep();
        Assert.Equal(MenuOverlay.None, flow.Overlay);
        Assert.Equal(-1, flow.FtueStep);
        Assert.Equal("Samouczek zakończony.", flow.StatusMessage);
    }

    [Fact]
    public void FtueCatalog_UsesTutorialIntroAndOutroTexts()
    {
        Assert.Equal(5, MenuFlowController.FtueSteps.Count);
        Assert.Equal("Witaj w Centrum Alarmowym 112! Jesteś gotów na swój pierwszy dyżur?", MenuFlowController.FtueSteps[0]);
        Assert.Equal("1. KROK OPERATORA: Kliknij migające czerwone zgłoszenie na liście, aby odebrać telefon.", MenuFlowController.FtueSteps[1]);
        Assert.Equal("Samouczek zakończony! Życzymy udanego dyżuru.", MenuFlowController.FtueSteps[4]);
    }

    [Fact]
    public void NextFtueStepOutsideFtue_LeavesOverlayStateUntouched()
    {
        var flow = new MenuFlowController();
        flow.NextFtueStep();
        Assert.Equal(MenuOverlay.None, flow.Overlay);
        Assert.Equal(-1, flow.FtueStep);
        Assert.Null(flow.StatusMessage);
    }

    [Fact]
    public void SkipOverlayFromSettings_ClearsOverlay_AndKeepsHomeState()
    {
        var flow = new MenuFlowController();
        flow.ToggleSettings();
        Assert.Equal(MenuOverlay.Settings, flow.Overlay);
        flow.SkipOverlay();
        Assert.Equal(MenuOverlay.None, flow.Overlay);
        Assert.Equal(-1, flow.FtueStep);
        Assert.Equal(MenuFlowState.Home, flow.State);
    }

    [Fact]
    public void MoveSelection_CyclesByDeltaSign_AndIgnoresZero()
    {
        var flow = new MenuFlowController();
        Assert.Equal(1, flow.SelectionIndex);
        flow.MoveSelection(1);
        Assert.Equal(2, flow.SelectionIndex);
        flow.MoveSelection(-1);
        Assert.Equal(1, flow.SelectionIndex);
        flow.MoveSelection(-1);
        Assert.Equal(0, flow.SelectionIndex);
        flow.MoveSelection(-1);
        Assert.Equal(8, flow.SelectionIndex);
        flow.MoveSelection(1);
        Assert.Equal(0, flow.SelectionIndex);
        flow.MoveSelection(0);
        Assert.Equal(0, flow.SelectionIndex);

        var largePositive = new MenuFlowController();
        largePositive.MoveSelection(5);
        Assert.Equal(2, largePositive.SelectionIndex);

        var largeNegative = new MenuFlowController();
        largeNegative.MoveSelection(-3);
        Assert.Equal(0, largeNegative.SelectionIndex);
    }

    [Fact]
    public void HomeWidgetsCatalog_ExposesNineEntriesWithSingleCriticalCta()
    {
        var flow = new MenuFlowController();
        Assert.Equal(9, flow.Widgets.Count);
        Assert.Single(flow.Widgets, widget => widget.CriticalCta);
        Assert.Equal("quick-play", flow.Widgets[1].Id);
        Assert.True(flow.Widgets[1].CriticalCta);
        Assert.Equal("continue-session", flow.Widgets[0].Id);
    }

    [Fact]
    public void GoHome_ResetsNavigationButPreservesRoleAndBotFillContext()
    {
        var flow = new MenuFlowController();
        flow.StartQuickPlay();
        flow.Select("scene-theme");
        flow.InitializeSlots(coop: false);
        flow.PickRole(RoleType.Dispatcher);

        flow.GoHome();

        Assert.Equal(MenuFlowState.Home, flow.State);
        Assert.Equal(MenuOverlay.None, flow.Overlay);
        Assert.Equal(-1, flow.FtueStep);
        Assert.Equal(1, flow.SelectionIndex);
        Assert.Equal("MENU: 112 CENTRUM ALARMOWE - DYZUR TESTOWY.", flow.StatusMessage);
        Assert.Equal(RoleType.Dispatcher, flow.SelectedRole);
        Assert.Equal(4, flow.Slots.Count);
        Assert.True(flow.BotFillActive);
        Assert.Equal("nowogrod-night", flow.SceneTheme);
    }

    private static RoundFlowModel FinishedRound(GradingInputs inputs)
    {
        var round = new RoundFlowModel();
        round.Start("seed-raport");
        round.BeginActive();
        round.BeginRecovery();
        round.Finish(inputs);
        return round;
    }

    private static MenuFlowController ReportFlow(GradingInputs inputs)
    {
        var flow = new MenuFlowController();
        flow.BindRound(FinishedRound(inputs));
        flow.Advance();
        flow.Advance();
        flow.Advance();
        flow.Advance();
        return flow;
    }

    [Fact]
    public void Advance_ToReport_WithBoundRound_ShowsRealGradeAndOutcome()
    {
        var flow = ReportFlow(new GradingInputs(920, 4, 4, 0, 0, true, 1));

        Assert.Equal(MenuFlowState.Report, flow.State);
        Assert.Equal("RAPORT: Ocena: S - Misja wykonana.", flow.StatusMessage);
        Assert.True(flow.ReportView.IsReady);
        Assert.Contains(MissionCta.NextMission, flow.ReportView.Ctas);
        Assert.DoesNotContain(MissionCta.Retry, flow.ReportView.Ctas);
    }

    [Fact]
    public void Advance_ToReport_WithoutBoundRound_KeepsFallbackPlaceholder()
    {
        var flow = new MenuFlowController();
        flow.Advance();
        flow.Advance();
        flow.Advance();
        flow.Advance();

        Assert.Equal(MenuFlowState.Report, flow.State);
        Assert.Equal("RAPORT: KPI 03 \u2022 ETA 02 - SUKCES.", flow.StatusMessage);
        Assert.False(flow.ReportView.IsReady);
    }

    [Fact]
    public void ChooseReportCta_RetryFromFailRestartsActiveShift()
    {
        var inputs = new GradingInputs(0, 0, 3, 0, 0, false, 0) { FailBranches = new[] { FailReason.Timer } };
        var flow = ReportFlow(inputs);

        Assert.Contains(MissionCta.Retry, flow.ReportView.Ctas);
        Assert.Contains("przekroczony czas", flow.ReportView.FailureLines);
        Assert.True(flow.ChooseReportCta(MissionCta.Retry));
        Assert.Equal(MenuFlowState.ActiveShift, flow.State);
        Assert.Equal("RETRY - powtorz te same zgloszenia.", flow.StatusMessage);
    }

    [Fact]
    public void ChooseReportCta_SuccessRejectsRetry_AndKeepsReport()
    {
        var flow = ReportFlow(new GradingInputs(920, 4, 4, 0, 0, true, 1));

        Assert.False(flow.ChooseReportCta(MissionCta.Retry));
        Assert.Equal(MenuFlowState.Report, flow.State);
        Assert.True(flow.ReportView.IsReady);
    }

    [Fact]
    public void ChooseReportCta_ChangeRole_OpensRoleSelection()
    {
        var flow = ReportFlow(new GradingInputs(720, 2, 4, 1, 1, true, 0));

        Assert.Contains(MissionCta.ChangeRole, flow.ReportView.Ctas);
        Assert.True(flow.ChooseReportCta(MissionCta.ChangeRole));
        Assert.Equal(MenuFlowState.QuickPlay, flow.State);
    }

    [Fact]
    public void ChooseReportCta_OutsideReportState_IsRejected()
    {
        var flow = ReportFlow(new GradingInputs(920, 4, 4, 0, 0, true, 1));
        Assert.True(flow.ChooseReportCta(MissionCta.Home));

        Assert.Equal(MenuFlowState.Home, flow.State);
        Assert.False(flow.ChooseReportCta(MissionCta.Home));
        Assert.Equal(MenuFlowState.Home, flow.State);
    }

    [Fact]
    public void RefreshReport_PicksUpLateServerResolution()
    {
        var round = new RoundFlowModel();
        round.Start("seed-pozny");
        var flow = new MenuFlowController();
        flow.BindRound(round);
        for (var step = 0; step < 4; step++)
        {
            flow.Advance();
        }

        Assert.Equal(MenuFlowState.Report, flow.State);
        Assert.False(flow.ReportView.IsReady);
        Assert.Equal("RAPORT: KPI 03 \u2022 ETA 02 - SUKCES.", flow.StatusMessage);

        round.BeginActive();
        round.BeginRecovery();
        round.Finish(new GradingInputs(720, 2, 4, 1, 1, true, 0));
        flow.RefreshReport();

        Assert.True(flow.ReportView.IsReady);
        Assert.Contains(MissionCta.Retry, flow.ReportView.Ctas);
        Assert.Equal("RAPORT: Ocena: B - Czesciowy sukces.", flow.StatusMessage);
    }

    [Fact]
    public void RefreshReport_OutsideReportState_IsNoOp()
    {
        var outside = ReportFlow(new GradingInputs(920, 4, 4, 0, 0, true, 1));
        Assert.True(outside.ChooseReportCta(MissionCta.Home));
        var statusHome = outside.StatusMessage;

        outside.RefreshReport();

        Assert.Equal(MenuFlowState.Home, outside.State);
        Assert.Equal(statusHome, outside.StatusMessage);
    }
}
