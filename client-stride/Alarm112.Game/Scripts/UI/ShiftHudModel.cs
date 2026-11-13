// Engine-free HUD state for the active shift (docs/ui/22_ROLE_HUD_..., docs/ui/44_ALERT_TOAST).
//
// RoleHudController owns the Stride lookups and feeds this model from the session
// events; the toast expiry is driven by Tick so it works headless too.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Alarm112.Game.Scripts.UI;

public sealed class ShiftHudModel
{
    public const int ToastDurationMs = 3000;

    public string Role { get; private set; } = RoleType.CallOperator;

    public int ActiveIncidents { get; private set; }

    public bool IsConnected { get; private set; }

    public string? ToastText { get; private set; }

    public int ToastRemainingMs { get; private set; }

    public bool IsToastVisible => ToastText != null;

    public string IncidentCounterText => "Zdarzenia: " + ActiveIncidents;

    // Cisnienie miasta: autorytet serwera (CityPressurePolicy), tu tylko prezentacja (docs/ui/22, docs/gameplay/37).
    public int CityPressure { get; private set; }

    public string CityPressureBand { get; private set; } = CityPressurePresentation.BandStable;

    public string CityPressureLabel => CityPressurePresentation.Label(CityPressureBand);

    public string CityPressureText => CityPressurePresentation.Badge(CityPressure, CityPressureBand);

    // SLA najpilniejszego otwartego zgloszenia: liczy serwer (IncidentSlaPolicy, docs/implementation/52),
    // tu tylko prezentacja. null = serwer nie policzył jeszcze SLA (brak otwartych albo tryb offline).
    public int? SlaSecondsRemaining { get; private set; }

    public string? SlaSeverity { get; private set; }

    public bool SlaOverdue { get; private set; }

    // Liczba trwalych naruszen SLA w dyzurze (serwer, docs/implementation/53); HUD pokazuje licznik.
    public int SlaBreaches { get; private set; }

    public string SlaText => (SlaSecondsRemaining is null
        ? "SLA: BRAK"
        : SlaOverdue
            ? "SLA: PO TERMINIE"
            : "SLA " + FormatClock(SlaSecondsRemaining.Value))
        + (SlaBreaches > 0 ? " x" + SlaBreaches : string.Empty);

    public string ConnectionText => IsConnected ? "🟢 Online" : "🔴 Offline";

    public void SetRole(string roleType) =>
        Role = string.IsNullOrEmpty(roleType) ? RoleType.CallOperator : roleType;

    public bool IsPanelVisible(string panelRole) =>
        string.Equals(panelRole, Role, StringComparison.OrdinalIgnoreCase);

    // Role-based dominant emphasis (docs/ui/01): which HUD regions the active role cares about.
    // Derived from Role only; deliberately does NOT change SetRole/Role/IsPanelVisible semantics
    // (the existing three tests stay green). Server owns the role id; this is presentation only.
    public RoleHudLayout RoleHudLayoutFor => RoleHudLayout.For(Role);

    public string RoleHudTitle => RoleHudLayoutFor.Title;

    public void SetIncidents(int count) => ActiveIncidents = count < 0 ? 0 : count;

    public void SetConnected(bool connected) => IsConnected = connected;

    public void SetCityPressure(int pressure, string? band)
    {
        CityPressure = CityPressurePresentation.Clamp(pressure);
        CityPressureBand = CityPressurePresentation.Normalize(band);
    }

    public void SetIncidentSla(int? secondsRemaining, bool overdue, string? severity, int breaches = 0)
    {
        SlaSecondsRemaining = secondsRemaining is < 0 ? 0 : secondsRemaining;
        SlaOverdue = overdue && secondsRemaining.HasValue;
        SlaSeverity = string.IsNullOrEmpty(severity) ? null : severity;
        SlaBreaches = breaches < 0 ? 0 : breaches;
    }

    // Wspólne akcje coop: kolejkę liczy serwer (SharedActionCoordinator, docs/network/08);
    // HUD pokazuje tylko licznik i sygnał, że coś czeka na rolę tego gracza.
    public int SharedActionsPending { get; private set; }

    public int SharedActionsAwaitingAck { get; private set; }

    public bool SharedActionsVisible => SharedActionsPending > 0 || SharedActionsAwaitingAck > 0;

    public string SharedActionsText => SharedActionsAwaitingAck > 0
        ? "WSPÓLNA AKCJA: DO POTWIERDZENIA " + SharedActionsAwaitingAck
        : "WSPÓLNE AKCJE W TOKU: " + SharedActionsPending;

    public void SetSharedActions(int pending, int awaitingAck)
    {
        SharedActionsPending = pending < 0 ? 0 : pending;
        SharedActionsAwaitingAck = awaitingAck < 0 ? 0 : awaitingAck;
        if (SharedActionsAwaitingAck > SharedActionsPending)
            SharedActionsAwaitingAck = SharedActionsPending;
    }

    // Przejęcia BOT w trakcie dyżuru: kiedy bot przejmuje rolę decyduje serwer
    // (SessionPresenceReaper + BotDirector, docs/ai/06), HUD pokazuje tylko licznik,
    // powód przejęcia i ostatnią akcję AI (docs/implementation/63).
    public int BotControlledRoles { get; private set; }

    public int BotTotalRoles { get; private set; }

    public bool BotStabilization { get; private set; }

    public int BotActionEntries { get; private set; }

    public string? BotLeadRole { get; private set; }

    public string? BotReasonLabel { get; private set; }

    public string? BotLastAction { get; private set; }

    public bool BotFillVisible => BotControlledRoles > 0;

    public string BotFillText => "BOTY " + BotControlledRoles + "/" + BotTotalRoles +
        (BotStabilization ? "  •  STABILIZACJA DYŻURU" : "  •  AI UZUPEŁNIA ZESPÓŁ");

    public string BotDetailText =>
        (string.IsNullOrEmpty(BotLeadRole) ? "AI" : BotLeadRole) + ": " +
        (string.IsNullOrEmpty(BotReasonLabel) ? "uzupełnienie składu" : BotReasonLabel) +
        "  •  AKCJE AI: " + BotActionEntries +
        (string.IsNullOrEmpty(BotLastAction) ? string.Empty : "  •  OSTATNIA: " + BotLastAction);

    public void SetBotFill(ShiftBotFillSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            BotControlledRoles = 0;
            BotTotalRoles = 0;
            BotStabilization = false;
            BotActionEntries = 0;
            BotLeadRole = null;
            BotReasonLabel = null;
            BotLastAction = null;
            return;
        }

        BotTotalRoles = snapshot.TotalRoles < 0 ? 0 : snapshot.TotalRoles;
        BotControlledRoles = snapshot.Controlled < 0 ? 0 : snapshot.Controlled;
        if (BotControlledRoles > BotTotalRoles)
            BotControlledRoles = BotTotalRoles;
        BotStabilization = snapshot.Stabilization;
        BotActionEntries = snapshot.ActionEntries < 0 ? 0 : snapshot.ActionEntries;
        BotLeadRole = string.IsNullOrEmpty(snapshot.LeadRole) ? null : snapshot.LeadRole;
        BotReasonLabel = ReasonLabel(snapshot.ReasonKey);
        BotLastAction = string.IsNullOrEmpty(snapshot.LastActionType) ? null : snapshot.LastActionType;
    }

    /// <summary>Klucz powodu z BotFillReason na ludzki etykietę HUD (docs/ai/06).</summary>
    private static string? ReasonLabel(string? reasonKey) => reasonKey switch
    {
        "EmptySlot" => "wakat",
        "Disconnect" => "gracz odłączony",
        "Afk" => "gracz AFK",
        "HighPing" => "wysokie opóżnienie",
        "ManualTest" => "test ręczny",
        _ => null,
    };

    // Rail aktywnych zdarzen: pilnosc i liczniki liczy serwer (snapshot + drut SLA), a
    // ActiveEventsBoard tylko projektuje ten stan na HUD (docs/implementation/64).
    public int ActiveEventsOpen { get; private set; }

    public int ActiveEventsCritical { get; private set; }

    public int ActiveEventsLate { get; private set; }

    public int ActiveEventsBreached { get; private set; }

    public bool HasActiveEventsSnapshot { get; private set; }

    public IReadOnlyList<ActiveEventRow> ActiveEventRows { get; private set; } = Array.Empty<ActiveEventRow>();

    public bool ActiveEventsVisible => ActiveEventsOpen > 0;

    /// <summary>True gdy serwer potwierdzil cisze w dyzurze - render rysuje pusty rail, nie stub.</summary>
    public bool ActiveEventsSilent => HasActiveEventsSnapshot && ActiveEventsOpen == 0;

    public string ActiveEventsSummaryText => ActiveEventsOpen + " AKTYWNE  " + ActiveEventsCritical + " KRYT" +
        (ActiveEventsLate > 0 ? "  " + ActiveEventsLate + " PO TERMINIE" : string.Empty);

    public string ActiveEventsDetailText => "NARUSZENIA SLA: " + ActiveEventsBreached +
        (ActiveEventsOpen > ActiveEventRows.Count ? "  " + (ActiveEventsOpen - ActiveEventRows.Count) + " WIECEJ W KOLEJCE" : string.Empty);

    public void SetActiveEvents(ShiftActiveEventsSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            ActiveEventsOpen = 0;
            ActiveEventsCritical = 0;
            ActiveEventsLate = 0;
            ActiveEventsBreached = 0;
            HasActiveEventsSnapshot = false;
            ActiveEventRows = Array.Empty<ActiveEventRow>();
            return;
        }

        HasActiveEventsSnapshot = snapshot.HasSnapshot;
        ActiveEventsOpen = snapshot.OpenCount < 0 ? 0 : snapshot.OpenCount;
        ActiveEventsCritical = snapshot.CriticalCount < 0 ? 0 : snapshot.CriticalCount;
        if (ActiveEventsCritical > ActiveEventsOpen)
            ActiveEventsCritical = ActiveEventsOpen;
        ActiveEventsLate = snapshot.LateCount < 0 ? 0 : snapshot.LateCount;
        if (ActiveEventsLate > ActiveEventsOpen)
            ActiveEventsLate = ActiveEventsOpen;
        ActiveEventsBreached = snapshot.BreachedByServer < 0 ? 0 : snapshot.BreachedByServer;
        if (ActiveEventsBreached > ActiveEventsOpen)
            ActiveEventsBreached = ActiveEventsOpen;
        ActiveEventRows = snapshot.Rows is null || snapshot.Rows.Count == 0
            ? Array.Empty<ActiveEventRow>()
            : snapshot.Rows.Take(ActiveEventsRowLimit).ToList();
    }

    /// <summary>Rzutow w railu telefony w pionie; reszta jest w liczniku "WIECEJ W KOLEJCE".</summary>
    public const int ActiveEventsRowLimit = 3;


    // Panel dyspozycji: selekcje i cooldowny liczy DispatchPanelModel, a autorytetem jest
    // DispatchActionService (docs/implementation/65). Tu tylko prezentacja raila "JEDNOSTKI".
    public int DispatchAvailableUnits { get; private set; }

    public int DispatchCoolingUnits { get; private set; }

    public int DispatchRailUnits { get; private set; }

    public bool DispatchHasUnits { get; private set; }

    public bool DispatchHasIncidents { get; private set; }

    public bool DispatchUnitPicked { get; private set; }

    public bool DispatchIncidentPicked { get; private set; }

    public bool DispatchActionPicked { get; private set; }

    public bool DispatchReady { get; private set; }

    public IReadOnlyList<string> DispatchUnitLabels { get; private set; } = Array.Empty<string>();

    public IReadOnlyList<string> DispatchIncidentLabels { get; private set; } = Array.Empty<string>();

    /// <summary>Status / severity przy karcie: render bierze akcent stad, nie z raila gry.</summary>
    public IReadOnlyList<string> DispatchUnitStatuses { get; private set; } = Array.Empty<string>();

    public IReadOnlyList<string> DispatchTargetSeverities { get; private set; } = Array.Empty<string>();

    public string DispatchSelectedUnitLabel { get; private set; } = string.Empty;

    public string DispatchSelectedIncidentLabel { get; private set; } = string.Empty;

    public string DispatchActionLabel { get; private set; } = "AKCJA";

    public string DispatchOutcomeText { get; private set; } = string.Empty;

    /// <summary>Rail z kandydatami - false az do pierwszej kadry z sesji (render rysuje wtedy fallback).</summary>
    public bool DispatchVisible => DispatchHasUnits;

    public string DispatchSummaryText
    {
        get
        {
            if (!DispatchHasUnits)
                return "CZEKAM NA DANE SESJI";
            return DispatchRailUnits + " JEDNOSTKI  " + DispatchAvailableUnits + " WOLNE  " +
                (DispatchCoolingUnits > 0 ? DispatchCoolingUnits + " COOLDOWN" : "BEZ COOLDOWNOW");
        }
    }

    public string DispatchDetailText
    {
        get
        {
            if (DispatchOutcomeText.Length > 0)
                return DispatchOutcomeText;
            if (DispatchReady)
                return "SELEKCJA KOMPLETNA - WYSYLAJ";
            if (!DispatchHasIncidents)
                return "BRAK OTWARTYCH ZGLOSZEN";
            if (!DispatchUnitPicked)
                return "WYBIERZ JEDNOSTKE";
            if (!DispatchActionPicked)
                return "WYBIERZ AKCJE";
            return "WYBIERZ ZGLOSZENIE";
        }
    }

    public void SetDispatch(ShiftDispatchSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            DispatchAvailableUnits = 0;
            DispatchCoolingUnits = 0;
            DispatchRailUnits = 0;
            DispatchHasUnits = false;
            DispatchHasIncidents = false;
            DispatchUnitPicked = false;
            DispatchIncidentPicked = false;
            DispatchActionPicked = false;
            DispatchReady = false;
            DispatchUnitLabels = Array.Empty<string>();
            DispatchIncidentLabels = Array.Empty<string>();
            DispatchUnitStatuses = Array.Empty<string>();
            DispatchTargetSeverities = Array.Empty<string>();
            DispatchSelectedUnitLabel = string.Empty;
            DispatchSelectedIncidentLabel = string.Empty;
            DispatchActionLabel = "AKCJA";
            DispatchOutcomeText = string.Empty;
            return;
        }

        DispatchRailUnits = snapshot.RailUnits < 0 ? 0 : snapshot.RailUnits;
        DispatchAvailableUnits = snapshot.AvailableUnits < 0 ? 0 : snapshot.AvailableUnits;
        if (DispatchAvailableUnits > DispatchRailUnits)
            DispatchAvailableUnits = DispatchRailUnits;
        DispatchCoolingUnits = snapshot.CoolingUnits < 0 ? 0 : snapshot.CoolingUnits;
        if (DispatchCoolingUnits > DispatchRailUnits)
            DispatchCoolingUnits = DispatchRailUnits;
        DispatchHasUnits = snapshot.HasUnits;
        DispatchHasIncidents = snapshot.HasIncidents;
        DispatchUnitPicked = snapshot.UnitPicked;
        DispatchIncidentPicked = snapshot.IncidentPicked;
        DispatchActionPicked = snapshot.ActionPicked;
        DispatchReady = snapshot.Ready;
        DispatchUnitLabels = snapshot.UnitRows is null || snapshot.UnitRows.Count == 0
            ? Array.Empty<string>()
            : snapshot.UnitRows.Take(DispatchRowLimit).ToList();
        DispatchIncidentLabels = snapshot.IncidentRows is null || snapshot.IncidentRows.Count == 0
            ? Array.Empty<string>()
            : snapshot.IncidentRows.Take(DispatchRowLimit).ToList();
        DispatchUnitStatuses = snapshot.UnitStatuses is null || snapshot.UnitStatuses.Count == 0
            ? Array.Empty<string>()
            : snapshot.UnitStatuses.Take(DispatchRowLimit).ToList();
        DispatchTargetSeverities = snapshot.TargetSeverities is null || snapshot.TargetSeverities.Count == 0
            ? Array.Empty<string>()
            : snapshot.TargetSeverities.Take(DispatchRowLimit).ToList();
        DispatchSelectedUnitLabel = snapshot.SelectedUnitLabel ?? string.Empty;
        DispatchSelectedIncidentLabel = snapshot.SelectedIncidentLabel ?? string.Empty;
        DispatchActionLabel = string.IsNullOrWhiteSpace(snapshot.ActionLabel) ? "AKCJA" : snapshot.ActionLabel.Trim();
        DispatchOutcomeText = snapshot.OutcomeText ?? string.Empty;
    }

    /// <summary>Wierszy w railze w pionie; nadwyzka zostaje w licznikach sumarycznych.</summary>
    public const int DispatchRowLimit = 3;

    // Panel zgloszen operatora: karte, akcje i skutki liczy OperatorIntakePanelModel, autorytetem
    // jest OperationsBoardService + SessionService.ApplyEscalation (docs/implementation/66).
    // Tu tylko prezentacja raila "ZGLOSZEN".
    public int IntakeRailCards { get; private set; }

    public int IntakeActiveCards { get; private set; }

    public int IntakeEscalatedCards { get; private set; }

    public int IntakeFailedCards { get; private set; }

    public bool IntakeHasCards { get; private set; }

    public bool IntakeCardPicked { get; private set; }

    public bool IntakeActionPicked { get; private set; }

    public bool IntakeReady { get; private set; }

    public IReadOnlyList<string> IntakeCardLabels { get; private set; } = Array.Empty<string>();

    public IReadOnlyList<string> IntakeCardMeta { get; private set; } = Array.Empty<string>();

    /// <summary>Stan / priorytet przy karcie: render bierze akcent stad, nie z raila gry.</summary>
    public IReadOnlyList<string> IntakeCardStates { get; private set; } = Array.Empty<string>();

    public IReadOnlyList<string> IntakeCardPriorities { get; private set; } = Array.Empty<string>();

    public string IntakeSelectedCardLabel { get; private set; } = string.Empty;

    public string IntakeActionLabel { get; private set; } = "AKCJA";

    public string IntakeOutcomeText { get; private set; } = string.Empty;

    /// <summary>Pasek filtra kategorii: etykieta chipa i liczniki per kategoria (R2.15).</summary>
    public string IntakeFilterText { get; private set; } = "FILTR: WSZYSTKIE";

    public string IntakeCategorySummaryText { get; private set; } = string.Empty;

    public bool IntakeFilterActive { get; private set; }

    /// <summary>Rail z kartami - false az do pierwszej kadry z sesji (render rysuje wtedy fallback).</summary>
    public bool IntakeVisible => IntakeHasCards;

    public string IntakeSummaryText
    {
        get
        {
            if (!IntakeHasCards)
                return "CZEKAM NA DANE SESJI";
            return IntakeRailCards + " KARTY  " + IntakeActiveCards + " AKTYWNE  " +
                (IntakeEscalatedCards > 0 ? IntakeEscalatedCards + " ESKALOWANE" : "BEZ ESKALACJI");
        }
    }

    public string IntakeDetailText
    {
        get
        {
            if (IntakeOutcomeText.Length > 0)
                return IntakeOutcomeText;
            if (IntakeReady)
                return "SELEKCJA KOMPLETNA - WYSYLAJ";
            if (IntakeFailedCards > 0)
                return "ZGLOSZENIA PO TERMINIE";
            if (!IntakeCardPicked)
                return "WYBIERZ ZGLOSZENIE";
            return "WYBIERZ AKCJE";
        }
    }

    public void SetIntake(ShiftIntakeSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            IntakeRailCards = 0;
            IntakeActiveCards = 0;
            IntakeEscalatedCards = 0;
            IntakeFailedCards = 0;
            IntakeHasCards = false;
            IntakeCardPicked = false;
            IntakeActionPicked = false;
            IntakeReady = false;
            IntakeCardLabels = Array.Empty<string>();
            IntakeCardMeta = Array.Empty<string>();
            IntakeCardStates = Array.Empty<string>();
            IntakeCardPriorities = Array.Empty<string>();
            IntakeSelectedCardLabel = string.Empty;
            IntakeActionLabel = "AKCJA";
            IntakeOutcomeText = string.Empty;
            IntakeFilterText = "FILTR: WSZYSTKIE";
            IntakeCategorySummaryText = string.Empty;
            IntakeFilterActive = false;
            return;
        }

        IntakeRailCards = snapshot.RailCards < 0 ? 0 : snapshot.RailCards;
        IntakeActiveCards = snapshot.ActiveCards < 0 ? 0 : snapshot.ActiveCards;
        if (IntakeActiveCards > IntakeRailCards)
            IntakeActiveCards = IntakeRailCards;
        IntakeEscalatedCards = snapshot.EscalatedCards < 0 ? 0 : snapshot.EscalatedCards;
        if (IntakeEscalatedCards > IntakeRailCards)
            IntakeEscalatedCards = IntakeRailCards;
        IntakeFailedCards = snapshot.FailedCards < 0 ? 0 : snapshot.FailedCards;
        if (IntakeFailedCards > IntakeRailCards)
            IntakeFailedCards = IntakeRailCards;
        IntakeHasCards = snapshot.HasCards;
        IntakeCardPicked = snapshot.CardPicked;
        IntakeActionPicked = snapshot.ActionPicked;
        IntakeReady = snapshot.Ready;
        IntakeCardLabels = snapshot.CardRows is null || snapshot.CardRows.Count == 0
            ? Array.Empty<string>()
            : snapshot.CardRows.Take(IntakeRowLimit).ToList();
        IntakeCardMeta = snapshot.CardMeta is null || snapshot.CardMeta.Count == 0
            ? Array.Empty<string>()
            : snapshot.CardMeta.Take(IntakeRowLimit).ToList();
        IntakeCardStates = snapshot.CardStates is null || snapshot.CardStates.Count == 0
            ? Array.Empty<string>()
            : snapshot.CardStates.Take(IntakeRowLimit).ToList();
        IntakeCardPriorities = snapshot.CardPriorities is null || snapshot.CardPriorities.Count == 0
            ? Array.Empty<string>()
            : snapshot.CardPriorities.Take(IntakeRowLimit).ToList();
        IntakeSelectedCardLabel = snapshot.SelectedCardLabel ?? string.Empty;
        IntakeActionLabel = string.IsNullOrWhiteSpace(snapshot.ActionLabel) ? "AKCJA" : snapshot.ActionLabel.Trim();
        IntakeOutcomeText = snapshot.OutcomeText ?? string.Empty;
        IntakeFilterActive = snapshot.FilterActive;
        IntakeFilterText = string.IsNullOrWhiteSpace(snapshot.FilterText) ? "FILTR: WSZYSTKIE" : snapshot.FilterText.Trim();
        IntakeCategorySummaryText = snapshot.CategorySummary ?? string.Empty;
    }

    /// <summary>Wierszy w railze w pionie; nadwyzka zostaje w licznikach sumarycznych.</summary>
    public const int IntakeRowLimit = 3;
    public void ShowToast(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        ToastText = message;
        ToastRemainingMs = ToastDurationMs;
    }

    public void Tick(int elapsedMs)
    {
        if (!IsToastVisible)
        {
            return;
        }

        ToastRemainingMs -= elapsedMs;
        if (ToastRemainingMs <= 0)
        {
            ToastText = null;
            ToastRemainingMs = 0;
        }
    }

    private static string FormatClock(int totalSeconds)
    {
        var safe = totalSeconds < 0 ? 0 : totalSeconds;
        return (safe / 60).ToString("0", CultureInfo.InvariantCulture) + ":" +
               (safe % 60).ToString("00", CultureInfo.InvariantCulture);
    }
}

/// <summary>Projekcja raila aktywnych zdarzen dla HUDu (docs/implementation/64).
/// Liczby i etykiety pochodza z ActiveEventsBoard, ktory projektuje snapshot sesji serwera.</summary>
public sealed record ShiftActiveEventsSnapshot(
    int OpenCount,
    int CriticalCount,
    int LateCount,
    int BreachedByServer,
    bool HasSnapshot,
    IReadOnlyList<ActiveEventRow> Rows);

/// <summary>Projekcja przejęć BOT dla HUDu (docs/ai/06 "Minimalny UX", docs/implementation/63).
/// Wszystkie wartości policzył serwer lub tracker klienta; model tylko je prezentuje.</summary>
public sealed record ShiftBotFillSnapshot(
    int Controlled,
    int TotalRoles,
    bool Stabilization,
    int ActionEntries,
    string? LeadRole,
    string? ReasonKey,
    string? LastActionType);

/// <summary>Projekcja panelu dyspozycji dla HUDu (docs/implementation/65). Selekcje, cooldowny i
/// skutki liczy DispatchPanelModel na danych z serwera; model tylko je prezentuje.</summary>
public sealed record ShiftDispatchSnapshot(
    bool HasUnits,
    bool HasIncidents,
    int RailUnits,
    int AvailableUnits,
    int CoolingUnits,
    bool UnitPicked,
    bool IncidentPicked,
    bool ActionPicked,
    bool Ready,
    string? SelectedUnitLabel,
    string? SelectedIncidentLabel,
    string? ActionLabel,
    string? OutcomeText,
    IReadOnlyList<string>? UnitRows,
    IReadOnlyList<string>? IncidentRows,
    IReadOnlyList<string>? UnitStatuses,
    IReadOnlyList<string>? TargetSeverities);

/// <summary>Projekcja panelu zgloszen operatora dla HUDu (docs/implementation/66). Selekcje,
/// odliczanie i skutki liczy OperatorIntakePanelModel na danych z serwera; model tylko je prezentuje.</summary>
public sealed record ShiftIntakeSnapshot(
    bool HasCards,
    int RailCards,
    int ActiveCards,
    int EscalatedCards,
    int FailedCards,
    bool CardPicked,
    bool ActionPicked,
    bool Ready,
    string? SelectedCardLabel,
    string? ActionLabel,
    string? OutcomeText,
    IReadOnlyList<string>? CardRows,
    IReadOnlyList<string>? CardMeta,
    IReadOnlyList<string>? CardStates,
    IReadOnlyList<string>? CardPriorities,
    string? FilterText = null,
    bool FilterActive = false,
    string? CategorySummary = null);
