// Flow of the menu/mission scenes for the vertical slice.
// Source of truth: docs/ui/20_MAIN_MENU_META_PROGRESS_AND_SCENE_FLOW.md,
// docs/ui/36_HOME_TO_MISSION_COMPLETE_FLOW.md.
//
// This controller is intentionally engine-free (no Stride.Engine reference) so the
// same state machine can drive the WinForms fallback launcher, a Stride UI page and
// the unit tests. Rendering/scene swapping stays in the presentation layer
// (StrideHudRenderSystem + SceneRouter).
using System.Collections.Generic;
using Alarm112.Contracts;
using Alarm112.Game.Scripts.Session;
using Alarm112.Game.Scripts.Audio;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// High level screen of the menu/mission flow (docs/ui/20, docs/ui/36).
/// </summary>
public enum MenuFlowState
{
    Home,
    CampaignSelect,
    QuickPlay,
    CoopSelect,
    RoleSelection,
    Briefing,
    ActiveShift,
    Report,
}

/// <summary>
/// Full screen overlay drawn on top of the current state (docs/ui/20, docs/ui/56).
/// </summary>
public enum MenuOverlay
{
    None,
    Splash,
    Ftue,
    Settings,
}

/// <summary>
/// Slot occupancy in role selection (docs/ui/30_ROLE_SELECTION_BOT_FILL_PREVIEW.md).
/// </summary>
public enum SlotState
{
    Open,
    Reserved,
    LockedByMode,
    BotAssigned,
    PlayerAssigned,
    ReconnectPending,
    Unavailable,
}

/// <summary>One of the four role slots shown in role selection (docs/ui/30).</summary>
public sealed record RoleSlot(string RoleType, SlotState State, string Occupant, string BotProfile);

/// <summary>Home screen widget/card placeholder (docs/ui/21_MENU_WIDGETS_CARDS_AND_TRANSITIONS.md).</summary>
public sealed record HomeWidget(string Id, string Label, bool CriticalCta);

/// <summary>
/// State machine for the Home to Briefing to ActiveShift to Report loop.
///
/// The WinForms fallback launcher (Alarm112.Windows/Program.cs) uses the same order
/// and the same Escape behaviour, so both hosts stay visually consistent until the
/// authored Stride scenes exist (see SceneRouter.Register with an empty sceneId).
/// </summary>
public sealed class MenuFlowController
{
    /// <summary>
    /// FTUE texts live in FtueStepSequence so the menu overlay, the Stride FTUE
    /// controller and the WinForms fallback share one source (docs/ui/56).
    /// </summary>
    public static IReadOnlyList<string> FtueSteps => FtueStepSequence.Steps;

    /// <summary>Home widgets (docs/ui/21). Only quick-play is a live CTA in the slice.</summary>
    public static readonly IReadOnlyList<HomeWidget> HomeWidgets = new[]
    {
        new HomeWidget("continue-session", "KONTYNUUJ DYŻUR", false),
        new HomeWidget("quick-play", "DYŻUR TESTOWY", true),
        new HomeWidget("campaign-progress", "KAMPANIA", false),
        new HomeWidget("coop-party", "COOP", false),
        new HomeWidget("daily-challenge", "WYZWANIE DNIA", false),
        new HomeWidget("reward-inbox", "NAGRODY", false),
        new HomeWidget("scene-theme", "SCENA GŁÓWNA", false),
        new HomeWidget("news", "WIADOMOŚCI", false),
        new HomeWidget("audio-test", "TEST AUDIO", false),
    };

    private readonly List<RoleSlot> _slots = new();
    private readonly Stack<MenuFlowState> _stack = new();

    /// <summary>Widok ekranu raportu; autorytetem tresci jest RoundReportModel.</summary>
    public RoundReportModel ReportView { get; } = new();

    /// <summary>Widok ekranu briefingu; autorytetem tresci jest serwer (MissionBriefingDto), klient projektuje (docs/ui/33).</summary>
    public ScenarioBriefModel BriefView { get; } = new();

    /// <summary>Widok splasza startowego; autorytetem tresci jest SplashScreenModel (docs/implementation/71).</summary>
    public SplashScreenModel SplashView { get; } = new();
    /// <summary>Widok home hub (docs/ui/20 + docs/ui/23); projekcja metryk, autorytetem liczb jest serwer meta.</summary>
    public HomeHubModel HomeView { get; } = new();

    private RoundFlowModel? _round;

    public MenuFlowState State { get; private set; } = MenuFlowState.Home;

    public MenuOverlay Overlay { get; private set; } = MenuOverlay.None;

    /// <summary>Zero based index into FtueSteps; -1 when the FTUE is not running.</summary>
    public int FtueStep { get; private set; } = -1;

    public int SelectionIndex { get; private set; } = 1;

    public string? SelectedRole { get; private set; }

    public IReadOnlyList<RoleSlot> Slots => _slots;

    /// <summary>True when at least one slot is filled by an AI bot (docs/ui/30, AGENTS.md rule 8).</summary>
    public bool BotFillActive { get; private set; }

    public string? StatusMessage { get; private set; }

    /// <summary>Scene theme key consumed by the menu scene renderer (docs/art/23_MAIN_MENU_SCENE_RENDERER_PACK.md).</summary>
    public string SceneTheme { get; set; } = "nowogrod-evening";

    /// <summary>Live coop lobby roster shown on CoopSelect (docs/implementation/60_COOP_LOBBY_REAL.md).</summary>
    public CoopLobbyModel CoopLobby { get; } = new();

    public IReadOnlyList<HomeWidget> Widgets => HomeWidgets;

    public bool IsFtueRunning => Overlay == MenuOverlay.Ftue;

    public string ActiveStateKey => State.ToString();

    /// <summary>Music bed id for the current menu screen (docs/audio/07 + docs/audio/09).
    /// The coop lobby loop only plays once 2+ real players are assigned.</summary>
    public string MusicCueId() => new MenuMusicDirector().CueFor(MenuMusicDirector.Evaluate(
        coopLobbyOpen: State == MenuFlowState.CoopSelect,
        activeRealPlayers: _slots.Count(slot => slot.State == SlotState.PlayerAssigned),
        endReport: State == MenuFlowState.Report)).Id;


    /// <summary>
    /// Builds the four role slots and fills the free ones with AI bots (docs/ui/30).
    ///
    /// Integration point: GameSessionManager / SessionNetworkClient. When a real
    /// player leaves an active coop session the matching slot becomes
    /// ReconnectPending and then BotAssigned with the same alert text used by
    /// GameSessionManager ("Gracz rozłączył się - bot przejmuje jego rolę.").
    /// </summary>
    public void InitializeSlots(bool coop)
    {
        _slots.Clear();
        foreach (var role in RoleType.All)
        {
            var isLocal = role == RoleType.CallOperator;
            _slots.Add(new RoleSlot(
                role,
                isLocal ? SlotState.PlayerAssigned : SlotState.BotAssigned,
                isLocal ? "GRACZ LOKALNY" : "BOT",
                isLocal ? string.Empty : BotProfileFor(role)));
        }

        BotFillActive = _slots.Any(static slot => slot.State == SlotState.BotAssigned);
        StatusMessage = coop
            ? "Sesja COOP — brakujący gracze będą obsadzeni przez boty."
            : "Tryb jednoosobowy — role wspierane przez AI boty.";
        SelectedRole ??= RoleType.CallOperator;
    }

    private static string BotProfileFor(string role) => RoleType.BotProfileFor(role);

    /// <summary>Starts the campaign branch (docs/ui/20). The slice has a single mission, MISSION 01.</summary>
    public void StartCampaign()
    {
        Push(MenuFlowState.CampaignSelect);
        State = MenuFlowState.CampaignSelect;
        StatusMessage = "KAMPANIA: MISJA 01 — WIECZÓR, DWA ZGŁOSZENIA.";
    }

    public void StartQuickPlay()
    {
        Push(MenuFlowState.QuickPlay);
        State = MenuFlowState.QuickPlay;
        InitializeSlots(coop: false);
        StatusMessage = "SZYBKI DYŻUR — wybierz rolę.";
    }

    /// <summary>
    /// Projects the live coop lobby onto the four role slots so the renderer keeps reading
    /// Slots/BotFillActive/StatusMessage (docs/ui/30, docs/implementation/60). An empty
    /// snapshot falls back to the solo bot-fill preview of InitializeSlots.
    /// </summary>
    public void ApplyCoopLobby(LobbyDto? lobby, string? selfPlayerId = null)
    {
        CoopLobby.Apply(lobby, selfPlayerId ?? CoopLobby.SelfPlayerId);
        if (!CoopLobby.HasLobby)
        {
            InitializeSlots(coop: true);
            StatusMessage = CoopLobby.StatusText;
            return;
        }

        _slots.Clear();
        foreach (var slot in CoopLobby.Slots)
        {
            _slots.Add(new RoleSlot(slot.RoleType, slot.State, slot.Occupant, slot.BotProfile));
        }

        BotFillActive = _slots.Any(static slot => slot.State == SlotState.BotAssigned);
        SelectedRole ??= _slots.FirstOrDefault(static slot => slot.State == SlotState.PlayerAssigned)?.RoleType;
        StatusMessage = CoopLobby.StatusText;
    }

    public void StartCoop()
    {
        Push(MenuFlowState.CoopSelect);
        State = MenuFlowState.CoopSelect;
        InitializeSlots(true);
        StatusMessage = "COOP — sesja czeka na graczy, fallback: AI boty.";
    }

    /// <summary>Activates a home widget by id (docs/ui/21).</summary>
    public void Select(string widgetId)
    {
        switch (widgetId)
        {
            case "quick-play":
            case "continue-session":
                StartQuickPlay();
                break;
            case "coop-party":
                StartCoop();
                break;
            case "campaign-progress":
                StartCampaign();
                break;
            case "scene-theme":
                SceneTheme = SceneTheme == "nowogrod-evening" ? "nowogrod-night" : "nowogrod-evening";
                StatusMessage = "SCENA: " + SceneTheme.ToUpperInvariant();
                break;
            case "settings":
                ToggleSettings();
                break;
            default:
                StatusMessage = "MODUŁ DOSTĘPNY OD MVP: " + widgetId.ToUpperInvariant();
                break;
        }
    }

    public void MoveSelection(int delta)
    {
        if (delta == 0)
            return;

        var count = State is MenuFlowState.RoleSelection or MenuFlowState.QuickPlay ? Math.Max(1, _slots.Count) : HomeWidgets.Count;
        var next = (SelectionIndex + (delta > 0 ? 1 : -1) % count + count) % count;
        SelectionIndex = next;
    }

    /// <summary>Picks a role in role selection; unknown roles are ignored (docs/ui/30).</summary>
    public void PickRole(string roleType)
    {
        var index = _slots.FindIndex(slot => slot.RoleType == roleType);
        if (index < 0)
        {
            StatusMessage = "Nieznana rola: " + roleType;
            return;
        }

        SelectedRole = roleType;
        _slots[index] = _slots[index] with { State = SlotState.PlayerAssigned, Occupant = "GRACZ LOKALNY" };
        for (var i = 0; i < _slots.Count; i++)
        {
            if (i == index || _slots[i].State != SlotState.PlayerAssigned)
                continue;
            _slots[i] = _slots[i] with { State = SlotState.BotAssigned, Occupant = "BOT", BotProfile = BotProfileFor(_slots[i].RoleType) };
        }

        BotFillActive = _slots.Any(static slot => slot.State == SlotState.BotAssigned);
        StatusMessage = "Rola: " + roleType + " — boty obsadzą resztę.";
    }

    public void ToggleSettings()
    {
        Overlay = Overlay == MenuOverlay.Settings ? MenuOverlay.None : MenuOverlay.Settings;
        StatusMessage = Overlay == MenuOverlay.Settings ? "USTAWIENIA — redukcja animacji, audio, jakość." : null;
    }

    /// <summary>
    /// Audio intent behind the settings overlay. Mute is master gain 0 in the mixer, so
    /// the renderer only ever pushes AudioSettingsModel.EffectiveGain (docs/audio/47).
    /// </summary>
    public AudioSettingsModel AudioSettings { get; } = new();

    public void ToggleMute()
    {
        AudioSettings.ToggleMute();
        StatusMessage = AudioSettings.StatusText();
    }

    public void AdjustVolume(double delta)
    {
        AudioSettings.StepVolume(delta);
        StatusMessage = AudioSettings.StatusText();
    }

    public void ApplyAudioPreferences(AudioSettingsSnapshot snapshot)
    {
        AudioSettings.Apply(snapshot);
    }

    /// <summary>Starts the five step FTUE overlay (docs/ui/56).</summary>
    public void StartFtue()
    {
        Overlay = MenuOverlay.Ftue;
        FtueStep = 0;
    }

    /// <summary>
    /// Shows the boot splash overlay over the initial Home state. Presentation gate only: Home
    /// stays authoritative underneath, so dismissing simply clears the overlay (docs/implementation/71).
    /// </summary>
    public void StartSplash()
    {
        Overlay = MenuOverlay.Splash;
    }

    public void NextFtueStep()
    {
        if (Overlay != MenuOverlay.Ftue)
            return;

        if (FtueStep >= FtueSteps.Count - 1)
        {
            Overlay = MenuOverlay.None;
            FtueStep = -1;
            StatusMessage = "Samouczek zakończony.";
            return;
        }

        FtueStep++;
    }

    public void SkipOverlay()
    {
        Overlay = MenuOverlay.None;
        FtueStep = -1;
    }

    /// <summary>Records the state that is about to become active; Back() walks this stack.</summary>
    private void Push(MenuFlowState state) => _stack.Push(state);

    private void OpenBriefing()
    {
        Push(MenuFlowState.Briefing);
        State = MenuFlowState.Briefing;
        BriefView.Load(MissionBriefSource.VerticalSlice());
        StatusMessage = "BRIEFING: " + BriefView.Title + " - " + BriefView.DifficultyLabel + ", " + BriefView.HeroSummary + ".";
    }

    private void BeginShift()
    {
        ResetReport();
        Push(MenuFlowState.ActiveShift);
        State = MenuFlowState.ActiveShift;
        StatusMessage = "DYŻUR AKTYWNY - presja miasta rośnie, boty wspierają pozostałe role.";
    }

    private void FinishShift()
    {
        Push(MenuFlowState.Report);
        State = MenuFlowState.Report;
        if (_round is not null && BuildReportFromRound())
        {
            StatusMessage = "RAPORT: " + ReportView.GradeLabel + " - " + ReportView.OutcomeLabel + ".";
            return;
        }
        ResetReport();
        StatusMessage = "RAPORT: KPI 03 • ETA 02 - SUKCES.";
    }

    /// <summary>
    /// Advances exactly one step, mirroring the WinForms fallback machine
    /// (Alarm112.Windows/Program.cs): Home -> Briefing -> ActiveShift -> Report -> Home.
    /// While an overlay is open the same key drives the overlay instead of the flow.
    /// </summary>
    public void Advance()
    {
        if (Overlay == MenuOverlay.Splash)
        {
            Overlay = MenuOverlay.None;
            return;
        }

        if (Overlay == MenuOverlay.Ftue)
        {
            NextFtueStep();
            return;
        }

        if (Overlay == MenuOverlay.Settings)
        {
            ToggleSettings();
            return;
        }

        switch (State)
        {
            case MenuFlowState.Home:
                StartQuickPlay();
                break;
            case MenuFlowState.CampaignSelect:
            case MenuFlowState.QuickPlay:
            case MenuFlowState.CoopSelect:
            case MenuFlowState.RoleSelection:
                OpenBriefing();
                break;
            case MenuFlowState.Briefing:
                BeginShift();
                break;
            case MenuFlowState.ActiveShift:
                FinishShift();
                break;
            case MenuFlowState.Report:
                GoHome();
                break;
        }
    }

    /// <summary>
    /// Binduje petle rundy (GameSessionManager.Round) aby raport + CTA odzwierciedlaly prawdziwy
    /// wynik z serwera (pkt integracji prezentacji). Bez tego raport zostaje placeholderem fallbacku.
    /// </summary>
    public void BindRound(RoundFlowModel round) => _round = round;

    /// <summary>
    /// Realizuje CTA z ekranu raportu (docs/ui/51, docs/ui/54). Dozwolone tylko te CTA, ktore
    /// wystawil RoundReportModel; inaczej false bez zmiany stanu. Retry restartuje dyzur.
    /// </summary>
    public bool ChooseReportCta(MissionCta cta)
    {
        if (State != MenuFlowState.Report)
            return false;

        if (!ReportView.Ctas.Contains(cta))
            return false;

        switch (cta)
        {
            case MissionCta.Retry:
            case MissionCta.RetryWithBots:
                BeginShift();
                StatusMessage = cta == MissionCta.RetryWithBots
                    ? "RETRY z botami - nowy wariant dyzuru."
                    : "RETRY - powtorz te same zgloszenia.";
                return true;
            case MissionCta.ChangeRole:
                StartQuickPlay();
                return true;
            case MissionCta.NextMission:
                GoHome();
                return true;
            case MissionCta.ReturnToBriefing:
                OpenBriefing();
                return true;
            case MissionCta.Home:
                GoHome();
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Odswieza raport, gdy runda zamknela sie pozniej niz otwarcie ekranu raportu
    /// (serwerowy /report przychodzi po ApplyReport). Bez zbindowanej rundy lub poza
    /// stanem raportu nie zmienia nic - placeholder fallbacku zostaje.
    /// </summary>
    public void RefreshReport()
    {
        if (State != MenuFlowState.Report || _round is null)
        {
            return;
        }

        if (!BuildReportFromRound())
        {
            return;
        }

        StatusMessage = "RAPORT: " + ReportView.GradeLabel + " - " + ReportView.OutcomeLabel + ".";
    }


    private bool BuildReportFromRound()
    {
        if (_round is null)
            return false;
        ReportView.Build(_round);
        return ReportView.IsReady;
    }

    private void ResetReport() => ReportView.Build(new RoundFlowModel());

    /// <summary>
    /// One step back. QuickPlay is the role-selection screen of the slice, so the
    /// separately registered RoleSelection scene is only used by authored content.
    /// Integration point: leaving ActiveShift should close the session through
    /// GameSessionManager instead of only rewinding the menu stack.
    /// </summary>
    public void Back()
    {
        if (Overlay != MenuOverlay.None)
        {
            SkipOverlay();
            return;
        }

        if (_stack.Count > 0)
            _stack.Pop();

        if (_stack.Count == 0)
        {
            GoHome();
            return;
        }

        State = _stack.Peek();
        StatusMessage = "WSTECZ: " + State.ToString().ToUpperInvariant();
    }

    /// <summary>Hard reset to the menu, matching the Escape key of the fallback host.</summary>
    public void GoHome()
    {
        _stack.Clear();
        State = MenuFlowState.Home;
        Overlay = MenuOverlay.None;
        FtueStep = -1;
        SelectionIndex = 1;
        ResetReport();
        StatusMessage = "MENU: 112 CENTRUM ALARMOWE - DYZUR TESTOWY.";
    }
}
