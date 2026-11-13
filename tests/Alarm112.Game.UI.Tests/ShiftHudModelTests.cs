// Tests for the engine-free active-shift HUD state (docs/ui/22, docs/ui/44).
namespace Alarm112.Game.Scripts.UI;

public class ShiftHudModelTests
{
    [Fact]
    public void NewModel_DefaultsToCallOperator()
    {
        var hud = new ShiftHudModel();

        Assert.Equal(RoleType.CallOperator, hud.Role);
        Assert.False(hud.IsToastVisible);
        Assert.False(hud.IsConnected);
    }

    [Fact]
    public void SetRole_PanelLookupIsOrdinalIgnoreCase()
    {
        var hud = new ShiftHudModel();

        hud.SetRole("Dispatcher");

        Assert.True(hud.IsPanelVisible("dispatcher"));
        Assert.False(hud.IsPanelVisible("ghost"));
    }

    [Fact]
    public void SetRole_NullOrEmpty_FallsBackToCallOperator()
    {
        var hud = new ShiftHudModel();

        hud.SetRole(null!);
        Assert.Equal(RoleType.CallOperator, hud.Role);

        hud.SetRole("Dispatcher");
        hud.SetRole(string.Empty);
        Assert.Equal(RoleType.CallOperator, hud.Role);
    }

    [Fact]
    public void SetIncidents_PositiveValue_ShowsInCounterText()
    {
        var hud = new ShiftHudModel();

        hud.SetIncidents(2);

        Assert.Equal(2, hud.ActiveIncidents);
        Assert.Equal("Zdarzenia: 2", hud.IncidentCounterText);
    }

    [Fact]
    public void SetIncidents_NegativeValue_ClampsToZero()
    {
        var hud = new ShiftHudModel();

        hud.SetIncidents(-5);

        Assert.Equal(0, hud.ActiveIncidents);
        Assert.Equal("Zdarzenia: 0", hud.IncidentCounterText);
    }

    [Fact]
    public void ShowToast_ValidMessage_StartsFullDuration()
    {
        var hud = new ShiftHudModel();

        hud.ShowToast("Jednostka w drodze");

        Assert.True(hud.IsToastVisible);
        Assert.Equal(ShiftHudModel.ToastDurationMs, hud.ToastRemainingMs);
    }

    [Fact]
    public void ShowToast_EmptyMessage_DoesNothing()
    {
        var hud = new ShiftHudModel();

        hud.ShowToast(string.Empty);

        Assert.False(hud.IsToastVisible);
        Assert.Equal(0, hud.ToastRemainingMs);
    }

    [Fact]
    public void Tick_PartialElapsed_KeepsToastVisible()
    {
        var hud = new ShiftHudModel();
        hud.ShowToast("Eskalacja");

        hud.Tick(1000);

        Assert.True(hud.IsToastVisible);
        Assert.Equal(2000, hud.ToastRemainingMs);
    }

    [Fact]
    public void Tick_FullDuration_ClearsToast()
    {
        var hud = new ShiftHudModel();
        hud.ShowToast("Eskalacja");

        hud.Tick(ShiftHudModel.ToastDurationMs);

        Assert.False(hud.IsToastVisible);
        Assert.Null(hud.ToastText);
        Assert.Equal(0, hud.ToastRemainingMs);
    }

    [Fact]
    public void Tick_WithoutToast_IsNoOp()
    {
        var hud = new ShiftHudModel();

        hud.Tick(1000);

        Assert.Equal(0, hud.ToastRemainingMs);
        Assert.False(hud.IsToastVisible);
    }

    [Fact]
    public void SetConnected_TogglesConnectionFlag()
    {
        var hud = new ShiftHudModel();

        hud.SetConnected(true);
        Assert.True(hud.IsConnected);

        hud.SetConnected(false);
        Assert.False(hud.IsConnected);
    }

    [Fact]
    public void NewModel_CityPressureBadgeDefaultsToStableZero()
    {
        Assert.Equal("MIASTO: STABILNE 0%", new ShiftHudModel().CityPressureText);
    }

    [Fact]
    public void SetCityPressure_KnownBands_MapToPolishBadges()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(12, "pressure.stable");
        Assert.Equal("MIASTO: STABILNE 12%", hud.CityPressureText);

        hud.SetCityPressure(33, "pressure.elevated");
        Assert.Equal("MIASTO: PODWYZSZONE 33%", hud.CityPressureText);

        hud.SetCityPressure(58, "pressure.critical");
        Assert.Equal("MIASTO: KRYTYCZNE 58%", hud.CityPressureText);

        hud.SetCityPressure(88, "pressure.collapse_risk");
        Assert.Equal("MIASTO: KRYSYS 88%", hud.CityPressureText);
    }

    [Fact]
    public void SetCityPressure_UnknownBand_FallsBackToStableLabel()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(27, "pressure.ghost");

        Assert.Equal("pressure.ghost", hud.CityPressureBand);
        Assert.Equal("STABILNE", hud.CityPressureLabel);
    }

    [Fact]
    public void SetCityPressure_MissingBand_FallsBackToStableBand()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(10, null);

        Assert.Equal("pressure.stable", hud.CityPressureBand);
        Assert.Equal("MIASTO: STABILNE 10%", hud.CityPressureText);
    }

    [Fact]
    public void SetCityPressure_Value_ClampedToZeroHundred()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(-5, "pressure.critical");
        Assert.Equal(0, hud.CityPressure);

        hud.SetCityPressure(140, "pressure.critical");
        Assert.Equal(100, hud.CityPressure);
        Assert.Equal("MIASTO: KRYTYCZNE 100%", hud.CityPressureText);
    }

    [Fact]
    public void NewModel_IncidentSlaBadgeShowsBrak()
    {
        var hud = new ShiftHudModel();

        Assert.Null(hud.SlaSecondsRemaining);
        Assert.False(hud.SlaOverdue);
        Assert.Equal("SLA: BRAK", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_CountdownFormatsAsClock()
    {
        var hud = new ShiftHudModel();

        hud.SetIncidentSla(45, false, "critical");
        Assert.Equal("SLA 0:45", hud.SlaText);
        Assert.Equal("critical", hud.SlaSeverity);
        Assert.False(hud.SlaOverdue);

        hud.SetIncidentSla(65, false, "high");
        Assert.Equal("SLA 1:05", hud.SlaText);
        Assert.Equal("high", hud.SlaSeverity);
    }

    [Fact]
    public void SetIncidentSla_Overdue_ShowsOutOfTermBadge()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(0, true, null);

        Assert.True(hud.SlaOverdue);
        Assert.Null(hud.SlaSeverity);
        Assert.Equal("SLA: PO TERMINIE", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_NegativeRemaining_ClampsToZero()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(-20, true, "high");

        Assert.Equal(0, hud.SlaSecondsRemaining.GetValueOrDefault());
        Assert.True(hud.SlaOverdue);
    }

    [Fact]
    public void SetIncidentSla_OverdueWithoutCountdown_Ignored()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(null, true, "high");

        Assert.False(hud.SlaOverdue);
        Assert.Null(hud.SlaSecondsRemaining);
        Assert.Equal("SLA: BRAK", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_BreachCount_AppendsBadgeToSlaText()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(47, false, "critical", 2);

        Assert.Equal(2, hud.SlaBreaches);
        Assert.Equal("SLA 0:47 x2", hud.SlaText);

        hud.SetIncidentSla(-8, true, "critical", 3);
        Assert.Equal("SLA: PO TERMINIE x3", hud.SlaText);

        hud.SetIncidentSla(null, false, null, 0);
        Assert.Equal(0, hud.SlaBreaches);
        Assert.Equal("SLA: BRAK", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_NegativeBreachCount_ClampsToZero()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(30, false, "high", -5);

        Assert.Equal(0, hud.SlaBreaches);
        Assert.Equal("SLA 0:30", hud.SlaText);
    }

    [Fact]
    public void SharedActions_AreHidden_UntilTheQueueHasSomething()
    {
        var hud = new ShiftHudModel();

        Assert.False(hud.SharedActionsVisible);
        Assert.Equal(0, hud.SharedActionsPending);
        Assert.Equal(0, hud.SharedActionsAwaitingAck);

        hud.SetSharedActions(0, 0);
        Assert.False(hud.SharedActionsVisible);
    }

    [Fact]
    public void SharedActions_SignalWhenThePlayerMustAck()
    {
        var hud = new ShiftHudModel();
        hud.SetSharedActions(2, 1);

        Assert.True(hud.SharedActionsVisible);
        Assert.Equal(2, hud.SharedActionsPending);
        Assert.Equal(1, hud.SharedActionsAwaitingAck);
        Assert.Equal("WSPÓLNA AKCJA: DO POTWIERDZENIA 1", hud.SharedActionsText);
    }

    [Fact]
    public void SharedActions_ShowThe_TeamCounter_WhileWaitingForOthers()
    {
        var hud = new ShiftHudModel();
        hud.SetSharedActions(3, 0);

        Assert.True(hud.SharedActionsVisible);
        Assert.Equal("WSPÓLNE AKCJE W TOKU: 3", hud.SharedActionsText);
    }

    [Fact]
    public void SharedActions_Clamp_NegativeCounters_AndOvercountedAcks()
    {
        var hud = new ShiftHudModel();
        hud.SetSharedActions(-4, -2);
        Assert.False(hud.SharedActionsVisible);

        hud.SetSharedActions(3, 9);
        Assert.Equal(3, hud.SharedActionsPending);
        Assert.Equal(3, hud.SharedActionsAwaitingAck);
    }

    [Fact]
    public void BotFill_ShowThe_Counter_WithReasonAndAuditTrail()
    {
        var hud = new ShiftHudModel();
        hud.SetBotFill(new ShiftBotFillSnapshot(2, 4, false, 3, "Dispatcher", "Disconnect", "dispatch_unit"));

        Assert.True(hud.BotFillVisible);
        Assert.Equal(2, hud.BotControlledRoles);
        Assert.Equal("BOTY 2/4  •  AI UZUPEŁNIA ZESPÓŁ", hud.BotFillText);
        Assert.Equal("Dispatcher: gracz odłączony  •  AKCJE AI: 3  •  OSTATNIA: dispatch_unit",
            hud.BotDetailText);
    }

    [Fact]
    public void BotFill_Clamp_NegativeAndOvercountedValues()
    {
        var hud = new ShiftHudModel();
        hud.SetBotFill(new ShiftBotFillSnapshot(9, 4, true, -3, null, "Afk", null));

        Assert.Equal(4, hud.BotTotalRoles);
        Assert.Equal(4, hud.BotControlledRoles);
        Assert.Equal(0, hud.BotActionEntries);
        Assert.True(hud.BotStabilization);
        Assert.Equal("BOTY 4/4  •  STABILIZACJA DYŻURU", hud.BotFillText);
        Assert.Equal("AI: gracz AFK  •  AKCJE AI: 0", hud.BotDetailText);
    }

    [Fact]
    public void BotFill_UnknownReasonKey_FallsBackToNeutralLabel()
    {
        var hud = new ShiftHudModel();
        hud.SetBotFill(new ShiftBotFillSnapshot(1, 4, false, 0, "CallOperator", "Mystery", null));

        Assert.Null(hud.BotReasonLabel);
        Assert.Equal("CallOperator: uzupełnienie składu  •  AKCJE AI: 0", hud.BotDetailText);

        hud.SetBotFill(new ShiftBotFillSnapshot(1, 4, false, 0, "CallOperator", "EmptySlot", null));
        Assert.Equal("wakat", hud.BotReasonLabel);
        hud.SetBotFill(new ShiftBotFillSnapshot(1, 4, false, 0, "CallOperator", "HighPing", null));
        Assert.Equal("wysokie opóżnienie", hud.BotReasonLabel);
        hud.SetBotFill(new ShiftBotFillSnapshot(1, 4, false, 0, "CallOperator", "ManualTest", null));
        Assert.Equal("test ręczny", hud.BotReasonLabel);
    }

    [Fact]
    public void BotFill_NullSnapshot_HidesTheBadge()
    {
        var hud = new ShiftHudModel();
        hud.SetBotFill(new ShiftBotFillSnapshot(2, 4, true, 5, "Dispatcher", "Disconnect", "log"));
        Assert.True(hud.BotFillVisible);

        hud.SetBotFill(null);

        Assert.False(hud.BotFillVisible);
        Assert.Equal(0, hud.BotControlledRoles);
        Assert.Equal(0, hud.BotTotalRoles);
        Assert.False(hud.BotStabilization);
        Assert.Equal(0, hud.BotActionEntries);
        Assert.Null(hud.BotLeadRole);
    }

    [Fact]
    public void ActiveEvents_NullSnapshot_HidesTheRail()
    {
        var hud = new ShiftHudModel();
        hud.SetActiveEvents(new ShiftActiveEventsSnapshot(2, 1, 1, 1, true, new[] { ActiveRow("i1", "critical"), ActiveRow("i2", "low") }));
        Assert.True(hud.ActiveEventsVisible);

        hud.SetActiveEvents(null);

        Assert.False(hud.ActiveEventsVisible);
        Assert.False(hud.HasActiveEventsSnapshot);
        Assert.Equal(0, hud.ActiveEventsOpen);
        Assert.Empty(hud.ActiveEventRows);
    }

    [Fact]
    public void ActiveEvents_SnapshotFeedsRailAndSummary()
    {
        var hud = new ShiftHudModel();
        hud.SetActiveEvents(new ShiftActiveEventsSnapshot(3, 2, 1, 1, true,
            new[] { ActiveRow("i1", "critical"), ActiveRow("i2", "critical"), ActiveRow("i3", "low") }));

        Assert.True(hud.ActiveEventsVisible);
        Assert.Equal("3 AKTYWNE  2 KRYT  1 PO TERMINIE", hud.ActiveEventsSummaryText);
        Assert.Equal("NARUSZENIA SLA: 1", hud.ActiveEventsDetailText);
        Assert.Equal("KRYT", hud.ActiveEventRows[0].SeverityLabel);
    }

    [Fact]
    public void ActiveEvents_ConfirmedEmptySnapshot_ShowsSilentRail()
    {
        var hud = new ShiftHudModel();
        hud.SetActiveEvents(new ShiftActiveEventsSnapshot(0, 0, 0, 0, true, Array.Empty<ActiveEventRow>()));

        Assert.False(hud.ActiveEventsVisible);
        Assert.True(hud.ActiveEventsSilent);
        Assert.Equal("0 AKTYWNE  0 KRYT", hud.ActiveEventsSummaryText);
    }

    [Fact]
    public void ActiveEvents_CountsOutsideOpenCount_AreClamped()
    {
        var hud = new ShiftHudModel();
        hud.SetActiveEvents(new ShiftActiveEventsSnapshot(2, 5, -3, 9, true, Array.Empty<ActiveEventRow>()));

        Assert.Equal(2, hud.ActiveEventsCritical);
        Assert.Equal(0, hud.ActiveEventsLate);
        Assert.Equal(2, hud.ActiveEventsBreached);
    }

    [Fact]
    public void ActiveEvents_RowsBeyondLimit_AreTrimmedAndCountedInQueue()
    {
        var hud = new ShiftHudModel();
        var rows = Enumerable.Range(1, 5).Select(index => ActiveRow("id" + index, "low")).ToArray();

        hud.SetActiveEvents(new ShiftActiveEventsSnapshot(7, 0, 0, 2, true, rows));

        Assert.Equal(ShiftHudModel.ActiveEventsRowLimit, hud.ActiveEventRows.Count);
        Assert.Equal(3, hud.ActiveEventRows.Count);
        Assert.Contains("4 WIECEJ W KOLEJCE", hud.ActiveEventsDetailText);
    }

    [Fact]
    public void ActiveEvents_RowsSurviveTheProjectionForRendering()
    {
        var hud = new ShiftHudModel();
        hud.SetActiveEvents(new ShiftActiveEventsSnapshot(1, 1, 1, 1, true,
            new[] { new ActiveEventRow("i9", "Krytyczny wypadek", "critical", "Stare Miasto", "open", 0, true, false) }));

        var row = hud.ActiveEventRows[0];
        Assert.True(row.IsLate);
        Assert.Contains("PO TERMINIE", row.Label);
        Assert.Equal("STARE MIASTO  SLA PRZEKROCZONE", row.DetailText);
    }

    [Fact]
    public void SetDispatch_NullFrame_ResetsTheWholePanelSoAStaleRailCannotHaunt()
    {
        var hud = new ShiftHudModel();
        hud.SetDispatch(new ShiftDispatchSnapshot(true, true, 2, 1, 1, true, true, true, true, "JEDNOSTKA 1", "ZGLOSZENIE 1", "PRZYZNAJ", "AKCJA PRZYJETA", new[] { "u1" }, new[] { "i1" }, new[] { "available" }, new[] { "critical" }));

        hud.SetDispatch(null);

        Assert.False(hud.DispatchVisible);
        Assert.False(hud.DispatchReady);
        Assert.Equal(0, hud.DispatchRailUnits);
        Assert.Empty(hud.DispatchUnitLabels);
        Assert.Equal(string.Empty, hud.DispatchOutcomeText);
        Assert.Equal("AKCJA", hud.DispatchActionLabel);
        Assert.Equal("CZEKAM NA DANE SESJI", hud.DispatchSummaryText);
    }

    [Fact]
    public void SetDispatch_CutsRowsToTheRenderLimit_SoTheRailStaysOnScreen()
    {
        var hud = new ShiftHudModel();
        hud.SetDispatch(new ShiftDispatchSnapshot(true, true, 5, 5, 0, false, false, false, false,
            null, null, null, null, Rows(5), Rows(5), Rows(5), Rows(5)));

        Assert.Equal(ShiftHudModel.DispatchRowLimit, hud.DispatchUnitLabels.Count);
        Assert.Equal(3, hud.DispatchUnitLabels.Count);
        Assert.Equal(3, hud.DispatchIncidentLabels.Count);
        Assert.Equal(3, hud.DispatchUnitStatuses.Count);
        Assert.Equal(3, hud.DispatchTargetSeverities.Count);
        Assert.Equal(5, hud.DispatchRailUnits);
        Assert.Equal("r1", hud.DispatchUnitLabels[0]);
    }

    [Fact]
    public void SetDispatch_ClampsNegativeCounters_NormalsNullRowsAndLabels()
    {
        var hud = new ShiftHudModel();
        hud.SetDispatch(new ShiftDispatchSnapshot(true, false, 4, -3, -2, false, false, false, false,
            null, null, null, null, null, null, null, null));

        Assert.Equal(0, hud.DispatchAvailableUnits);
        Assert.Equal(0, hud.DispatchCoolingUnits);
        Assert.Equal(4, hud.DispatchRailUnits);
        Assert.Equal("AKCJA", hud.DispatchActionLabel);
        Assert.Equal(string.Empty, hud.DispatchOutcomeText);
        Assert.Empty(hud.DispatchUnitLabels);

        hud.SetDispatch(new ShiftDispatchSnapshot(true, true, 2, 9, 9, false, false, false, false,
            null, null, null, null, Rows(2), Rows(2), Rows(2), Rows(2)));

        Assert.Equal(2, hud.DispatchAvailableUnits);
        Assert.Equal(2, hud.DispatchCoolingUnits);
    }

    [Fact]
    public void SetDispatch_VisibleOnlyAfterTheFirstFrame_CountsDriveTheSummaryBand()
    {
        var hud = new ShiftHudModel();

        Assert.False(hud.DispatchVisible);
        hud.SetDispatch(new ShiftDispatchSnapshot(true, true, 4, 3, 1, false, false, false, false,
            null, null, null, null, Rows(4), Rows(2), Rows(4), Rows(2)));

        Assert.True(hud.DispatchVisible);
        Assert.True(hud.DispatchHasIncidents);
        Assert.Equal("4 JEDNOSTKI  3 WOLNE  1 COOLDOWN", hud.DispatchSummaryText);
        Assert.Equal("WYBIERZ JEDNOSTKE", hud.DispatchDetailText);

        hud.SetDispatch(new ShiftDispatchSnapshot(true, false, 3, 3, 0, false, false, false, false,
            null, null, null, null, Rows(3), null, Rows(3), null));

        Assert.False(hud.DispatchHasIncidents);
        Assert.Equal("3 JEDNOSTKI  3 WOLNE  BEZ COOLDOWNOW", hud.DispatchSummaryText);
        Assert.Equal("BRAK OTWARTYCH ZGLOSZEN", hud.DispatchDetailText);
        Assert.Empty(hud.DispatchIncidentLabels);
    }

    [Fact]
    public void SetIntake_NullClearsTheRail_AndFallsBackToTheWaitingText()
    {
        var hud = new ShiftHudModel();
        hud.SetIntake(Intake(ready: true, cardPicked: true, actionPicked: true, outcome: "ZGLOSZENIE ESKALOWANE",
            selected: "u1", action: "ESKALUJ", rows: Rows(3), meta: Rows(3), states: Rows(3), priorities: Rows(3)));

        hud.SetIntake(null);

        Assert.False(hud.IntakeVisible);
        Assert.False(hud.IntakeHasCards);
        Assert.False(hud.IntakeReady);
        Assert.Equal(0, hud.IntakeRailCards);
        Assert.Empty(hud.IntakeCardLabels);
        Assert.Empty(hud.IntakeCardMeta);
        Assert.Empty(hud.IntakeCardStates);
        Assert.Empty(hud.IntakeCardPriorities);
        Assert.Equal(string.Empty, hud.IntakeSelectedCardLabel);
        Assert.Equal("AKCJA", hud.IntakeActionLabel);
        Assert.Equal(string.Empty, hud.IntakeOutcomeText);
        Assert.Equal("CZEKAM NA DANE SESJI", hud.IntakeSummaryText);
    }

    [Fact]
    public void SetIntake_ClampsCountersIntoTheRailRange()
    {
        var hud = new ShiftHudModel();

        hud.SetIntake(new ShiftIntakeSnapshot(true, 2, -3, 9, -1, false, false, false, null, null, null, null, null, null, null));

        Assert.Equal(2, hud.IntakeRailCards);
        Assert.Equal(0, hud.IntakeActiveCards);
        Assert.Equal(2, hud.IntakeEscalatedCards);
        Assert.Equal(0, hud.IntakeFailedCards);

        hud.SetIntake(new ShiftIntakeSnapshot(true, -5, 4, 4, 4, false, false, false, null, null, null, null, null, null, null));

        Assert.Equal(0, hud.IntakeRailCards);
        Assert.Equal(0, hud.IntakeActiveCards);
        Assert.Equal(0, hud.IntakeEscalatedCards);
        Assert.Equal(0, hud.IntakeFailedCards);
    }

    [Fact]
    public void SetIntake_CutsTheCardRowsToThePortraitLimit()
    {
        var hud = new ShiftHudModel();

        hud.SetIntake(Intake(rows: Rows(5), meta: Rows(5), states: Rows(5), priorities: Rows(5)));

        Assert.Equal(ShiftHudModel.IntakeRowLimit, hud.IntakeCardLabels.Count);
        Assert.Equal(ShiftHudModel.IntakeRowLimit, hud.IntakeCardMeta.Count);
        Assert.Equal(ShiftHudModel.IntakeRowLimit, hud.IntakeCardStates.Count);
        Assert.Equal(ShiftHudModel.IntakeRowLimit, hud.IntakeCardPriorities.Count);
    }

    [Fact]
    public void SetIntake_SummaryAndDetail_FollowTheServerFrame()
    {
        var hud = new ShiftHudModel();

        hud.SetIntake(Intake(escalated: 0));
        Assert.Equal("3 KARTY  2 AKTYWNE  BEZ ESKALACJI", hud.IntakeSummaryText);
        Assert.Equal("WYBIERZ ZGLOSZENIE", hud.IntakeDetailText);

        hud.SetIntake(Intake(cardPicked: true));
        Assert.Equal("WYBIERZ AKCJE", hud.IntakeDetailText);

        hud.SetIntake(Intake(cardPicked: true, failed: 1));
        Assert.Equal("ZGLOSZENIA PO TERMINIE", hud.IntakeDetailText);

        hud.SetIntake(Intake(cardPicked: true, actionPicked: true, ready: true, selected: "u1", action: null));
        Assert.Equal("SELEKCJA KOMPLETNA - WYSYLAJ", hud.IntakeDetailText);
        Assert.Equal("AKCJA", hud.IntakeActionLabel);

        hud.SetIntake(Intake(ready: true, outcome: "ZGLOSZENIE JUZ ESKALOWANE"));
        Assert.Equal("ZGLOSZENIE JUZ ESKALOWANE", hud.IntakeDetailText);
        Assert.Equal("3 KARTY  2 AKTYWNE  1 ESKALOWANE", hud.IntakeSummaryText);
        Assert.True(hud.IntakeVisible);
    }

    [Fact]
    public void SetIntake_ShowsTheActiveCategoryFilterAndThePerCategoryCounters()
    {
        var hud = new ShiftHudModel();

        hud.SetIntake(Intake(filterText: "FILTR: MEDYCZNE", filterActive: true, categorySummary: "KATEGORIE  MEDYCZNE 2  POZAR 1"));

        Assert.Equal("FILTR: MEDYCZNE", hud.IntakeFilterText);
        Assert.True(hud.IntakeFilterActive);
        Assert.Equal("KATEGORIE  MEDYCZNE 2  POZAR 1", hud.IntakeCategorySummaryText);
    }

    [Fact]
    public void SetIntake_WithNoFilterFromTheServerFallsBackToAllCategories()
    {
        var hud = new ShiftHudModel();

        hud.SetIntake(Intake(filterText: "   ", filterActive: false, categorySummary: null));

        Assert.Equal("FILTR: WSZYSTKIE", hud.IntakeFilterText);
        Assert.False(hud.IntakeFilterActive);
        Assert.Empty(hud.IntakeCategorySummaryText);
    }

    [Fact]
    public void SetIntake_NullClearsTheCategoryFilterAndItsCounters()
    {
        var hud = new ShiftHudModel();
        hud.SetIntake(Intake(filterText: "FILTR: POZAR", filterActive: true, categorySummary: "KATEGORIE  POZAR 1"));

        hud.SetIntake(null);

        Assert.Equal("FILTR: WSZYSTKIE", hud.IntakeFilterText);
        Assert.False(hud.IntakeFilterActive);
        Assert.Empty(hud.IntakeCategorySummaryText);
    }

    private static ShiftIntakeSnapshot Intake(
        bool hasCards = true,
        int rail = 3,
        int active = 2,
        int escalated = 1,
        int failed = 0,
        bool cardPicked = false,
        bool actionPicked = false,
        bool ready = false,
        string? selected = null,
        string? action = null,
        string? outcome = null,
        IReadOnlyList<string>? rows = null,
        IReadOnlyList<string>? meta = null,
        IReadOnlyList<string>? states = null,
        IReadOnlyList<string>? priorities = null,
        string? filterText = null,
        bool filterActive = false,
        string? categorySummary = null) =>
        new(hasCards, rail, active, escalated, failed, cardPicked, actionPicked, ready,
            selected, action, outcome, rows, meta, states, priorities, filterText, filterActive, categorySummary);

    private static string[] Rows(int count) => Enumerable.Range(1, count).Select(i => "r" + i).ToArray();

    private static ActiveEventRow ActiveRow(string id, string severity) =>
        new(id, "Zgloszenie " + id, severity, "Centrum", "open", 60, false, false);
}
