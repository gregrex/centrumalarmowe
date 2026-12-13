using Alarm112.Contracts;
using Alarm112.Game.Scripts.UI;
using Alarm112.Game.Scripts.Audio;
using Alarm112.Game.Scripts.Session;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Games;
using Stride.Graphics;
using System.Runtime.Versioning;

namespace Alarm112.Windows;

/// <summary>
/// Renderer HUD i flow scen dla klienta Stride.
/// Sekwencja Home -> Briefing -> ActiveShift -> Report jest sterowana przez
/// <see cref="MenuFlowController"/> oraz <see cref="SceneRouter"/> (G2/M2).
/// Rendering jest code-native (SpriteBatch), punkty integracji:
///
/// autorska strona Stride UI Page/TextBlock (docs/ui/20),
/// autorskie sceny doładowywane przez Game.Content.LoadScene (docs/art/23),
/// assety projektowe z G1 (DesignTokens).
/// </summary>
[SupportedOSPlatform("windows7.0")]
internal sealed class StrideHudRenderSystem : GameSystemBase
{
    private const float ViewWidth = 1080f;
    private const float ViewHeight = 1800f;

    private SpriteBatch? _sprites;
    private Texture? _pixel;
    private readonly MenuFlowController _flow = new();
    private readonly SceneRouter _router = new();
    private Vector2 _offset;
    private float _scale = 1f;
    private int _bufferWidth = (int)ViewWidth;
    private int _bufferHeight = (int)ViewHeight;
    private int _cachedWidth = -1;
    private int _cachedHeight = -1;
    private float _bufferScale = 1f;
    private Vector2 _bufferOffset;
    private readonly ViewportScaleModel _viewport = new();
    // Hit-test i mapowanie wskaznika: dotyk i klawiatura dziela jedno slowo
    // akcji UiAction, wiec palec i klawisz nie moga sie rozjsc (docs/implementation/57).
    private readonly UiHitMap _hitMap = new();
    private readonly ViewportPointerMapper _pointerMapper;
    private TouchSliderModel? _volumeSlider;
    private readonly ShiftHudModel _hud = new();
    private readonly BottomSheetModel _sheet = new();
    private bool _sheetSeeded;
    private bool _roundBound;
    private bool _feedAudioBound;
    private bool _lobbyBound;
    // Muzyka adaptacyjna i mikser: StrideAudioBridge to punkt integracji assetow Assets/Audio.
    private AudioMixController _audio = new();
    private readonly ClientSettingsStore _settings = new();
    private StrideAudioBridge? _bridge;
    private AudioCoordinator? _music;
    private GameSessionManager? _session;
    private int _cityPressure;
    private string _cityPressureBand = "pressure.stable";
    private bool _criticalOverdue;
    private bool _roundEnded;
    private MenuFlowState _lastFlowState = MenuFlowState.Home;
    // Warstwa efektow wizualnych: alfa, czas i wspolbieznosc ida wylacznie z
    // data/config/vfx-motion-profiles.v1.json, render nie ma wlasnych progow (R1.6, docs/implementation/56).
    private readonly VisualEffectModel _vfx = new();
    private MenuFlowState _lastVfxState = MenuFlowState.Home;
    // Prostokat mapy z biezacego klatki DrawActiveShift: efekt warstwy mapy rysuje sie na prawdziwej
    // mapie, a nie na drugim, zmyslonym ukladzie (docs/ui/20, docs/art/23).
    private Stride.Core.Mathematics.RectangleF? _mapRect;
    // Zaznaczona pinezka mapy (docs/ui/12): tylko wskazanie lokalne, autorytet decyzji zostaje na serwerze.
    private string? _selectedMapEntity;
    private readonly IServiceRegistry _services;

    private static readonly Color4 ColNavy = new(0.039f, 0.086f, 0.149f, 1f);
    private static readonly Color4 ColTopBar = new(0.04f, 0.11f, 0.18f, 1f);
    private static readonly Color4 ColPanel = new(0.094f, 0.220f, 0.341f, 1f);
    private static readonly Color4 ColPanelDim = new(0.06f, 0.15f, 0.24f, 1f);
    private static readonly Color4 ColMap = new(0.04f, 0.18f, 0.20f, 1f);
    private static readonly Color4 ColRed = new(0.929f, 0.188f, 0.165f, 1f);
    private static readonly Color4 ColWhite = new(0.945f, 0.969f, 1f, 1f);
    private static readonly Color4 ColMuted = new(0.659f, 0.757f, 0.831f, 1f);
    private static readonly Color4 ColOrange = new(1f, 0.675f, 0.176f, 1f);
    private static readonly Color4 ColBlue = new(0.357f, 0.569f, 1f, 1f);
    private static readonly Color4 ColCyan = new(0.176f, 0.824f, 0.922f, 1f);
    private static readonly Color4 ColGreen = new(0.439f, 0.878f, 0.557f, 1f);
    private static readonly Color4 ColLetterbox = new(0.02f, 0.04f, 0.07f, 1f);

    public StrideHudRenderSystem(IServiceRegistry services) : base(services)
    {
        _services = services;
        _pointerMapper = new ViewportPointerMapper(_viewport);
        Enabled = true;
        Visible = true;
        DrawOrder = 100;
    }


    protected override void LoadContent()
    {
        base.LoadContent();
        _sprites = new SpriteBatch(GraphicsDevice, 1, 1);
        _pixel = Texture.New2D(GraphicsDevice, 1, 1, PixelFormat.R8G8B8A8_UNorm, new byte[] { 255, 255, 255, 255 }, TextureFlags.ShaderResource);

        // Pusty identyfikator sceny = sceny code-native. Autorskie sceny .scn
        // doładuje Game.Content.LoadScene(...) po assetach z G1 (docs/art/23).
        _router.Register(nameof(MenuFlowState.Home), string.Empty, TransitionStyle.QuickPlayFlash);
        _router.Register(nameof(MenuFlowState.CampaignSelect), string.Empty, TransitionStyle.ParallaxShift);
        _router.Register(nameof(MenuFlowState.QuickPlay), string.Empty, TransitionStyle.QuickPlayFlash);
        _router.Register(nameof(MenuFlowState.CoopSelect), string.Empty, TransitionStyle.ParallaxShift);
        _router.Register(nameof(MenuFlowState.RoleSelection), string.Empty, TransitionStyle.CardExpand);
        _router.Register(nameof(MenuFlowState.Briefing), string.Empty, TransitionStyle.BottomSheetSlide);
        _router.Register(nameof(MenuFlowState.ActiveShift), string.Empty, TransitionStyle.RouteToSessionWipe);
        _router.Register(nameof(MenuFlowState.Report), string.Empty, TransitionStyle.OverlayFade);

        // Mostek Stride.Audio: bez assetow w Assets/Audio pozostaje niemy i loguje brak.
        _audio = new AudioMixController();
        _bridge = new StrideAudioBridge(Game as Stride.Engine.Game, _audio);
        _music = new AudioCoordinator(_bridge);
        _hud.SetIncidents(1);
        _hud.SetRole(RoleType.CallOperator);
        _flow.InitializeSlots(coop: false);
        // Preferencje audio z pliku lokalnego: mute to master gain 0 (docs/audio/47).
        var savedAudio = _settings.Load();
        _flow.ApplyAudioPreferences(savedAudio);
        _audio.SetMasterGain((float)_flow.AudioSettings.EffectiveGain);
        // Suwak dotykowy trzyma te same liczby co rysowany tor: jeden uklad
        // (UiScreenLayout) rysuje i trafienia, mikser nie ma drugiej prawdy (docs/implementation/57).
        var volumeTrack = UiScreenLayout.SettingsVolumeTrack();
        _volumeSlider = new TouchSliderModel(volumeTrack.X, volumeTrack.W);
        _volumeSlider.SetValue(_flow.AudioSettings.Volume);
        _router.RequestNavigate(nameof(MenuFlowState.Home));

        // Boot splash rides on the initial Home state as a presentation gate (docs/implementation/71).
        _flow.StartSplash();
    }

    public override void Update(GameTime gameTime)
    {
        var elapsed = System.Math.Clamp((float)gameTime.Elapsed.TotalSeconds, 0f, 0.1f);
        // Letterbox liczony przed trafieniami: palec trafia w to, co realnie narysowane.
        UpdateLetterbox();
        var input = (Game as Stride.Engine.Game)?.Input;
        if (input is not null)
        {
            if (input.IsKeyPressed(Stride.Input.Keys.Enter) || input.IsKeyPressed(Stride.Input.Keys.Space))
            {
                Dispatch(UiAction.Advance);
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.Escape))
            {
                Dispatch(UiAction.GoHome);
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.O))
            {
                Dispatch(UiAction.ToggleSettings);
            }
            else if (_flow.Overlay == MenuOverlay.Settings && input.IsKeyPressed(Stride.Input.Keys.M))
            {
                Dispatch(UiAction.ToggleMute);
            }
            else if (_flow.Overlay == MenuOverlay.Settings && input.IsKeyPressed(Stride.Input.Keys.Left))
            {
                Dispatch(UiAction.VolumeDown);
            }
            else if (_flow.Overlay == MenuOverlay.Settings && input.IsKeyPressed(Stride.Input.Keys.Right))
            {
                Dispatch(UiAction.VolumeUp);
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.Down))
            {
                Dispatch(UiAction.MoveSelectionDown);
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.Up))
            {
                Dispatch(UiAction.MoveSelectionUp);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.D))
            {
                Dispatch(UiAction.Advance);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.S))
            {
                _sheet.CycleState();
            }
            else if (_flow.State == MenuFlowState.Report && input.IsKeyPressed(Stride.Input.Keys.R))
            {
                Dispatch(UiAction.ReportHome);
            }
            else if (_flow.State == MenuFlowState.Report && input.IsKeyPressed(Stride.Input.Keys.P))
            {
                Dispatch(UiAction.ReportRetry);
            }
            else if (_flow.State == MenuFlowState.Report && input.IsKeyPressed(Stride.Input.Keys.N))
            {
                Dispatch(UiAction.ReportNextMission);
            }
            else if (_flow.State == MenuFlowState.CoopSelect && input.IsKeyPressed(Stride.Input.Keys.C))
            {
                Dispatch(UiAction.LobbyCreate);
            }
            else if (_flow.State == MenuFlowState.CoopSelect && input.IsKeyPressed(Stride.Input.Keys.G))
            {
                Dispatch(UiAction.LobbyReady);
            }
            else if (_flow.State == MenuFlowState.CoopSelect && input.IsKeyPressed(Stride.Input.Keys.S))
            {
                Dispatch(UiAction.LobbyStart);
            }
            else if (_flow.State == MenuFlowState.CoopSelect && input.IsKeyPressed(Stride.Input.Keys.L))
            {
                Dispatch(UiAction.LobbyLeave);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.U))
            {
                // Klawisz bez payloadu przesuwa selekcje: klawiatura i palec nie moga sie rozjsc.
                Dispatch(UiAction.DispatchPickUnit);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.I))
            {
                Dispatch(UiAction.DispatchPickIncident);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.A))
            {
                Dispatch(UiAction.DispatchPickAction, DispatchActionKind.Assign.WireCode());
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.R))
            {
                Dispatch(UiAction.DispatchPickAction, DispatchActionKind.Reroute.WireCode());
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.W))
            {
                Dispatch(UiAction.DispatchPickAction, DispatchActionKind.Reinforce.WireCode());
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.H))
            {
                Dispatch(UiAction.DispatchPickAction, DispatchActionKind.Hold.WireCode());
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.Y))
            {
                Dispatch(UiAction.DispatchSend);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.J))
            {
                Dispatch(UiAction.IntakePickCard);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.E))
            {
                Dispatch(UiAction.IntakePickAction, IntakeActionKind.Escalate.WireCode());
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.T))
            {
                Dispatch(UiAction.IntakeSend);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.F))
            {
                Dispatch(UiAction.IntakeCycleFilter);
            }


            // Te same akcje obsluga palec: jedna tablica Dispatch, dwie sciezki wejscia.
            HandlePointerInput(input);
        }

        if (_flow.State == MenuFlowState.ActiveShift && !_sheetSeeded)
        {
            _sheet.PresentCard("ZGLOSZENIE 1042", "Wysadzenie gazu przy ul. Reymonta 14. Dwa zastepy w drodze.");
            _sheetSeeded = true;
        }

        BindSessionRound();
        SyncCityPressure();
        _flow.RefreshReport();

        ApplyMusicForState();
        _music?.Advance(elapsed * 1000.0);
        _bridge?.Advance(elapsed * 1000.0);
        _router.RequestNavigate(_flow.ActiveStateKey);
        _router.Update(elapsed);

        // Scena zna juz swoj styl przejscia, wiec warstwa VFX pyta o niego dopiero tutaj.
        // Liczby pozostaja w profilu: render nie ma wlasnych progow (R1.6, docs/implementation/56).
        _vfx.ReducedMotion = _router.ReducedMotion;
        // Efekt przejscia trzyma SceneRouter: jego profil ma durationMs = 0 celowo, wiec
        // SetTransitionCue nadaje tylko tozsamosc (docs/ui/21, docs/art/41).
        _vfx.SetTransitionCue(_router.IsAnimating ? SceneContinuityRules.TransitionCueIdFor(_router.ActiveStyle) : null);
        SyncContinuityEffects();
        _vfx.Advance(elapsed * 1000.0);
    }

    protected override void UnloadContent()
    {
        if (_feedAudioBound && _session is not null)
        {
            _session.Objectives.OnFeedEntry -= HandleSessionFeedEntry;
            _feedAudioBound = false;
        }
        if (_lobbyBound && _session is not null)
        {
            _session.OnLobbyChanged -= HandleLobbyChanged;
            _lobbyBound = false;
        }

        _music?.StopAll();
        _bridge?.StopAll();
        _music = null;
        _bridge = null;
        base.UnloadContent();
    }

    /// <summary>
    /// Cisnienie miasta z drutu sesji do HUD i audio. Brak sesji = neutralne 0/stable,
    /// dzieki czemu preview nie symuluje alarmow bez gry.
    /// </summary>
    private void SyncCityPressure()
    {
        if (_session is null)
        {
            return;
        }

        _cityPressure = _session.CityPressure;
        _cityPressureBand = _session.CityPressureBand;
        _criticalOverdue = _session.CriticalIncidentOverdue;
        _roundEnded = _session.Round.Phase is RoundPhase.Recovery or RoundPhase.Summary;
        _hud.SetCityPressure(_cityPressure, _cityPressureBand);
        _hud.SetIncidentSla(_session.SlaSecondsRemaining, _session.SlaOverdue, _session.SlaSeverity, _session.SlaBreaches);
        _hud.SetSharedActions(_session.SharedActions.OpenCount, _session.SharedActions.AwaitingSelfAck);
        SyncBotFillFromSession();
        SyncActiveEventsFromSession();
        SyncDispatchFromSession();
        SyncIntakeFromSession();
    }

    /// <summary>
    /// Przejęcia BOT z drutu sesji do HUD (docs/ai/06 "Minimalny UX"). Tracker klienta jest tylko
    /// projekcją autorytetu serwera (BotDirector), więc HUD nie zgaduje przyczyny przejecia.
    /// </summary>
    private void SyncBotFillFromSession()
    {
        if (_session is null)
        {
            _hud.SetBotFill(null);
            return;
        }

        var tracker = _session.BotFill;
        var controlled = tracker.ActiveBotRoleCount;
        if (controlled == 0)
        {
            _hud.SetBotFill(null);
            return;
        }

        var newest = tracker.NewestFill();
        var lastAction = tracker.LatestBotAction();
        _hud.SetBotFill(new ShiftBotFillSnapshot(
            controlled,
            tracker.ExpectedRoleCount,
            tracker.IsStabilizationIndicated,
            tracker.BotActionCount,
            newest?.Role,
            newest?.Reason.ToString(),
            lastAction?.ActionType));
    }

    /// <summary>Kolor badge'a cisnienia wg bandu serwera (docs/gameplay/37).</summary>
    private static Color4 PressureAccent(string? band) => band switch
    {
        "pressure.collapse_risk" => ColRed,
        "pressure.critical" => ColRed,
        "pressure.elevated" => ColOrange,
        _ => ColCyan,
    };

    /// <summary>
    /// Dobor muzyki: menu przez MenuMusicDirector, dyzur przez AdaptiveMusicDirector.
    /// Cisnienie miasta na dyzurze bierze sie z drutu RoundStateDto (autorytet
    /// CityPressurePolicy) i trafia tu przez SyncCityPressure(); progi audio 20/45/70
    /// sa w AdaptiveMusicDirector (docs/audio/03), bandy serwera sa prezentowane w HUD.
    /// SLA najpilniejszego zgloszenia tez leci drutem (IncidentSlaPolicy, docs/implementation/52).
    /// </summary>
    private void ApplyMusicForState()
    {
        if (_music is null)
        {
            return;
        }

        if (_flow.State == MenuFlowState.ActiveShift)
        {
            if (_lastFlowState != MenuFlowState.ActiveShift)
            {
                _music.Trigger(SfxCueTable.SystemLoadRise);
            }

            _music.ApplyRuntime(cityPressure: _cityPressure, criticalIncidentOverdue: _criticalOverdue, roundEnded: _roundEnded);
        }
        else
        {
            _music.ApplyMenu(MenuMusicDirector.Evaluate(
                coopLobbyOpen: _flow.State == MenuFlowState.CoopSelect,
                activeRealPlayers: 0,
                endReport: _flow.State == MenuFlowState.Report));
        }

        _lastFlowState = _flow.State;
    }

    public override void Draw(GameTime gameTime)
    {
        if (_sprites is null || _pixel is null || Game is not IGame game)
        {
            return;
        }

        var context = game.GraphicsContext;
        UpdateLetterbox();
        _sprites.Begin(context, SpriteSortMode.Deferred, null);
        _offset = new Vector2(_router.ParallaxOffsetX, _router.SheetOffsetY);
        _scale = _router.CardScale;

        FillBackbuffer(0f, 0f, _bufferWidth, _bufferHeight, ColLetterbox);
        FillBackbuffer(_bufferOffset.X, _bufferOffset.Y, ViewWidth * _bufferScale, ViewHeight * _bufferScale, ColNavy);
        switch (_flow.State)
        {
            case MenuFlowState.Home:
                DrawHome();
                break;
            case MenuFlowState.Briefing:
                DrawBriefing();
                break;
            case MenuFlowState.ActiveShift:
                DrawActiveShift();
                break;
            case MenuFlowState.Report:
                DrawReport();
                break;
            case MenuFlowState.QuickPlay:
                DrawQuickPlayRoleSelection();
                break;
            default:
                DrawHome();
                DrawSelectionFocus();
                break;
        }

        if (_flow.Overlay != MenuOverlay.None)
        {
            DrawOverlay();
        }

        DrawVisualEffects();
        DrawTransition();
        _sprites.End();
    }

    protected override void Destroy()
    {
        _pixel?.Dispose();
        _sprites?.Dispose();
        base.Destroy();
    }

    private void UpdateLetterbox()
    {
        var device = GraphicsDevice;
        if (device is null)
        {
            return;
        }

        var width = device.Presenter.BackBuffer.Width;
        var height = device.Presenter.BackBuffer.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (width == _cachedWidth && height == _cachedHeight)
        {
            return;
        }

        _cachedWidth = width;
        _cachedHeight = height;
        _bufferWidth = width;
        _bufferHeight = height;
        _viewport.Compute(width, height);
        _bufferScale = _viewport.Scale;
        _bufferOffset = new Vector2(_viewport.OffsetX, _viewport.OffsetY);
    }

    private void FillBackbuffer(float x, float y, float w, float h, Color4 color)
    {
        _sprites!.Draw(_pixel!, new Stride.Core.Mathematics.RectangleF(x, y, w, h), color);
    }

    private bool TryViewportRect(float x, float y, float w, float h, out Stride.Core.Mathematics.RectangleF result)
    {
        var pivotX = ViewWidth / 2f;
        var pivotY = ViewHeight / 2f;
        var left = _bufferOffset.X + (pivotX + (x - pivotX) * _scale + _offset.X) * _bufferScale;
        var top = _bufferOffset.Y + (pivotY + (y - pivotY) * _scale + _offset.Y) * _bufferScale;
        var right = left + w * _scale * _bufferScale;
        var bottom = top + h * _scale * _bufferScale;
        var viewLeft = _bufferOffset.X;
        var viewTop = _bufferOffset.Y;
        var viewRight = _bufferOffset.X + ViewWidth * _bufferScale;
        var viewBottom = _bufferOffset.Y + ViewHeight * _bufferScale;
        left = MathF.Max(left, viewLeft);
        top = MathF.Max(top, viewTop);
        right = MathF.Min(right, viewRight);
        bottom = MathF.Min(bottom, viewBottom);
        if (right <= left || bottom <= top)
        {
            result = default;
            return false;
        }

        result = new Stride.Core.Mathematics.RectangleF(left, top, right - left, bottom - top);
        return true;
    }

    private void Fill(float x, float y, float w, float h, Color4 color)
    {
        if (TryViewportRect(x, y, w, h, out var rect))
        {
            _sprites!.Draw(_pixel!, rect, color);
        }
    }

    private void Panel(float x, float y, float w, float h, Color4 color)
    {
        Fill(x, y, w, h, color);
    }

    private void Text(string content, float x, float y, float w, float h, Color4 color)
    {
        _ = content;
        // TODO (docs/ui/20): Stride.UI Page/TextBlock + atlas fontu - literal pozostaje zrodlem prawdy.
        Fill(x, y + h * 0.2f, w, h * 0.6f, color);
    }
    /// <summary>
    /// Piny i trasy mapy runtime: wspolrzedne projektowane wylacznie z wezlow GET /city-map,
    /// wiec nie ma drugiego zrodla pozycji (docs/ui/20, docs/art/23, docs/gameplay/29).
    /// </summary>
    private void DrawRuntimeMap(float mapX, float mapY, float mapWidth, float mapHeight)
    {
        var presentation = _session?.RuntimeMap;
        if (presentation is null || !presentation.HasGeometry)
        {
            Text("CZEKAM NA GEOMETRIE MIASTA Z SERWERA", mapX + 16f, mapY + 16f, mapWidth - 32f, 28f, ColMuted);
            return;
        }

        foreach (var route in presentation.Routes)
        {
            if (!presentation.TryProject(route.FromNodeId, mapX, mapY, mapWidth, mapHeight, out var fromX, out var fromY))
            {
                continue;
            }

            if (!presentation.TryProject(route.ToNodeId, mapX, mapY, mapWidth, mapHeight, out var toX, out var toY))
            {
                continue;
            }

            FillLine(fromX, fromY, toX, toY, route.IsCritical ? ColRed : ColCyan);
        }

        foreach (var marker in presentation.Markers)
        {
            if (!presentation.TryProject(marker.NodeId, mapX, mapY, mapWidth, mapHeight, out var x, out var y))
            {
                continue;
            }

            var isIncident = marker.MarkerKind == RuntimeMapPresentation.MarkerIncident;
            var size = isIncident ? 24f : 18f;
            if (marker.EntityId == _selectedMapEntity)
            {
                Fill(x - size, y - size, size * 2f, size * 2f, new Color4(0.85f, 0.9f, 0.95f, 0.22f));
            }

            Fill(x - size / 2f, y - size / 2f, size, size, MarkerColor(marker, isIncident));
        }

        // Pasek statusu miasta (docs/ui/41): liczby ida tylko z istniejacych pinow, render nic nie wymysla.
        if (presentation.Markers.Count > 0)
        {
            Text(MapMarkerSelection.StatusStrip(presentation.Markers), mapX + 16f, mapY + 12f, mapWidth - 32f, 24f, ColCyan);
        }

        // Autoczyszczenie stalego zaznaczenia: encja zniknela z mapy (docs/ui/12 edge case).
        if (!MapMarkerSelection.IsPresent(presentation.Markers, _selectedMapEntity))
        {
            _selectedMapEntity = null;
        }

        var card = MapMarkerSelection.BuildCardFor(presentation.Markers, _selectedMapEntity);
        if (card is not null)
        {
            var cardH = 96f;
            var cardW = mapWidth - 16f;
            var cardX = mapX + 8f;
            var cardY = mapY + mapHeight - cardH - 8f;
            Panel(cardX, cardY, cardW, cardH, ColPanel);
            Panel(cardX, cardY, 6f, cardH, ColCyan);
            Text(card.Title + "  " + card.BadgeLine, cardX + 16f, cardY + 10f, cardW - 28f, 24f, ColWhite);
            Text(card.StateLine, cardX + 16f, cardY + 38f, cardW - 28f, 22f, ColMuted);
            Text(card.HintLine, cardX + 16f, cardY + 64f, cardW - 28f, 22f, ColOrange);
        }
    }

    /// <summary>Kolor pinu: incydent wg severity, jednostka wg statusu AI (autorytet drutu, bez progow w renderze).</summary>
    private static Color4 MarkerColor(MapMarkerView marker, bool isIncident)
    {
        if (isIncident)
        {
            return marker.IsCritical ? ColRed : ColOrange;
        }

        return marker.IsCritical ? ColBlue : ColCyan;
    }

    /// <summary>Segment trasy jako kreska z prostokatow Fill (brak assetu linii = stub code-native, docs/art/23).</summary>
    private void FillLine(float fromX, float fromY, float toX, float toY, Color4 color)
    {
        var dx = toX - fromX;
        var dy = toY - fromY;
        var length = System.MathF.Sqrt(dx * dx + dy * dy);
        if (length <= 1f)
        {
            return;
        }

        var steps = (int)(length / 12f) + 1;
        for (var step = 0; step <= steps; step++)
        {
            var t = step / (float)steps;
            Fill(fromX + dx * t - 3f, fromY + dy * t - 3f, 6f, 6f, color);
        }
    }

    private void DrawHome()
    {
        var hub = _flow.HomeView;

        Panel(0f, 0f, ViewWidth, 112f, ColTopBar);
        Text("112", 40f, 34f, 72f, 44f, ColRed);
        Text("CENTRUM ALARMOWE", 128f, 40f, 360f, 32f, ColMuted);
        var metaX = 560f;
        foreach (var cell in hub.TopBar())
        {
            Text(cell.Label.ToUpperInvariant(), metaX, 40f, 110f, 24f, ColMuted);
            Text(cell.Value, metaX, 66f, 110f, 30f, ColCyan);
            metaX += 116f;
        }

        Text(HomeHubModel.Tagline, 56f, 170f, 640f, 56f, ColWhite);
        Text("DYZUR TESTOWY", 56f, 244f, 520f, 40f, ColMuted);
        Text(hub.QuickPlayCard().Subtitle, 56f, 296f, 640f, 32f, ColMuted);
        var warn = hub.StatusIsWarning();
        Text(hub.StatusLabel(), 560f, 190f, 464f, 36f, warn ? ColOrange : ColGreen);
        Text(hub.TransportLabel(), 560f, 240f, 464f, 28f, ColMuted);

        var cont = hub.ContinueCard();
        var quick = hub.QuickPlayCard();
        Panel(56f, 360f, 472f, 160f, ColPanel);
        Panel(56f, 360f, 12f, 160f, cont.Available ? ColGreen : ColPanelDim);
        Text(cont.Title, 96f, 392f, 408f, 44f, ColWhite);
        Text(cont.Subtitle, 96f, 444f, 408f, 32f, ColMuted);
        Text(cont.Available ? "DOSTEPNA ZMIANA" : "BRAK ZAPISU", 96f, 480f, 408f, 28f, ColMuted);
        Panel(552f, 360f, 472f, 160f, ColPanel);
        Panel(552f, 360f, 12f, 160f, ColRed);
        Text(quick.Title, 592f, 392f, 408f, 44f, ColWhite);
        Text(quick.Subtitle, 592f, 444f, 408f, 32f, ColMuted);
        Text("START OD RAZU", 592f, 480f, 408f, 28f, ColMuted);

        Text("CENTRUM GOTOWOSCI", 56f, 540f, 500f, 28f, ColMuted);
        var cards = hub.CardGrid();
        for (var i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            var colX = 56f + (i % 2) * 496f;
            var rowY = 576f + (i / 2) * 64f;
            Panel(colX, rowY, 472f, 56f, ColPanel);
            Panel(colX, rowY, 8f, 56f, card.Warning ? ColOrange : ColCyan);
            Text(card.Title, colX + 28f, rowY + 6f, 200f, 28f, ColWhite);
            Text(card.StateLine, colX + 250f, rowY + 6f, 210f, 28f, card.Warning ? ColOrange : ColMuted);
        }

        Text("WIDZETY", 56f, 720f, 400f, 28f, ColMuted);
        for (var w = 0; w < _flow.Widgets.Count; w++)
        {
            var widget = _flow.Widgets[w];
            var row = UiScreenLayout.HomeWidgetRow(w);
            var selected = w == _flow.SelectionIndex;
            Panel(row.X, row.Y, row.W, row.H, selected ? ColPanel : ColPanelDim);
            Panel(row.X, row.Y, 10f, row.H, widget.CriticalCta ? ColRed : ColBlue);
            Text(widget.Label, row.X + 32f, row.Y + 10f, row.W - 68f, 44f, selected ? ColWhite : ColMuted);
        }

        Text(hub.VersionBuildLabel, 56f, 1660f, 400f, 30f, ColMuted);
        Text("ENTER START  \u2022  ESC MENU  \u2022  O USTAWIENIA  \u2022  DOTYK DZIALA", 456f, 1660f, 568f, 30f, ColMuted);
    }

    private void DrawBriefing()
    {
        // Briefing czyta projekcje ScenarioBriefModel (docs/ui/33); autorytetem faktow misji
        // jest serwer (MissionBriefingDto / mission-briefing.v1.json). Render tylko uklada sekcje.
        var brief = _flow.BriefView;

        Panel(0f, 0f, ViewWidth, 112f, ColTopBar);
        Text(brief.Title, 40f, 28f, 640f, 52f, ColWhite);
        Text("MISJA  " + brief.MissionId, 40f, 80f, 640f, 26f, ColMuted);
        var diffColor = brief.DifficultyIsHard ? ColOrange : ColCyan;
        Panel(760f, 34f, 200f, 50f, diffColor);
        Text("TRUDNOSC: " + brief.DifficultyLabel, 770f, 46f, 184f, 28f, ColWhite);

        Panel(56f, 140f, 968f, 92f, ColPanel);
        Text(brief.HeroSummary, 80f, 168f, 920f, 40f, ColWhite);

        var y = 252f;
        Text("CELE GLOWNE", 56f, y, 968f, 30f, ColCyan);
        y += 44f;
        foreach (var line in brief.PrimaryObjectiveLines)
        {
            Text("\u2022  " + line, 80f, y, 900f, 34f, ColWhite);
            y += 40f;
        }

        y += 14f;
        Text("CELE UBOCZNE", 56f, y, 968f, 30f, ColCyan);
        y += 44f;
        if (brief.HasSecondaryObjectives)
        {
            foreach (var line in brief.SecondaryObjectiveLines)
            {
                Text("\u2022  " + line, 80f, y, 900f, 34f, ColMuted);
                y += 40f;
            }
        }
        else
        {
            Text("\u2022  brak", 80f, y, 900f, 34f, ColMuted);
            y += 40f;
        }

        y += 16f;
        Text("RYZYKA", 56f, y, 968f, 30f, ColOrange);
        y += 44f;
        var cx = 80f;
        foreach (var risk in brief.RiskLines)
        {
            var w = 44f + risk.Length * 16f;
            if (cx + w > 1010f) { cx = 80f; y += 56f; }
            Panel(cx, y, w, 40f, ColPanelDim);
            Text(risk, cx + 14f, y + 8f, w - 20f, 24f, ColOrange);
            cx += w + 16f;
        }
        y += 64f;

        Text("ZESPOL I JEDNOSTKI", 56f, y, 968f, 30f, ColCyan);
        y += 44f;
        cx = 80f;
        foreach (var role in brief.RecommendedRoleChips)
        {
            var rw = 44f + role.Length * 16f;
            Panel(cx, y, rw, 40f, ColPanel);
            Text(role, cx + 14f, y + 8f, rw - 20f, 24f, ColWhite);
            cx += rw + 14f;
        }
        y += 48f;
        cx = 80f;
        foreach (var unit in brief.UnitChips)
        {
            var uw = 44f + unit.Length * 16f;
            Panel(cx, y, uw, 40f, ColPanelDim);
            Text(unit, cx + 14f, y + 8f, uw - 20f, 24f, ColMuted);
            cx += uw + 14f;
        }
        y += 60f;

        Text("MAPA: HOTSPOTY", 56f, y, 968f, 30f, ColCyan);
        y += 44f;
        cx = 80f;
        foreach (var hotspot in brief.HotspotLines)
        {
            var hw = 44f + hotspot.Length * 16f;
            Panel(cx, y, hw, 40f, ColPanelDim);
            Text(hotspot, cx + 14f, y + 8f, hw - 20f, 24f, ColCyan);
            cx += hw + 14f;
        }
        y += 62f;

        // Speaker rail (docs/ui/33 sekcja 7); portret = pkt art, tu sam tekst radiowy.
        if (brief.HasSpeaker)
            Panel(56f, y, 968f, 86f, ColPanel);
            Text(brief.SpeakerLine, 80f, y + 26f, 920f, 40f, ColWhite);

        // TODO (docs/art/23): tile-art dzielnicy + portret mowy w tle briefingu = Game.Content.LoadScene + assety G1.

        var startCard = UiScreenLayout.BriefingStartCard();
        Panel(startCard.X, startCard.Y, startCard.W, startCard.H, ColPanelDim);
        Text("START DYZURU", startCard.X + 44f, startCard.Y + 50f, 600f, 64f, ColWhite);

        Text("ESC - MENU GLOWNE", 56f, 1620f, 968f, 36f, ColMuted);
    }


    /// <summary>
    /// Rail aktywnych zdarzen: wiersze uktada ActiveEventsBoard na podstawie snapshotu sesji,
    /// czyli autorytetu serwera (docs/implementation/64_ACTIVE_EVENTS_PANEL.md). Gdy serwer
    /// potwierdzil cisze, rysujemy pusty rail; sztywne karty zostaja jako stub preview/offline.
    /// </summary>
    private void DrawIncidentRail(float railTop, float sideWidth)
    {
        if (_hud.ActiveEventsVisible)
        {
            var rowIndex = 0;
            foreach (var row in _hud.ActiveEventRows)
            {
                var rowY = railTop + 110f + rowIndex * 162f;
                var accent = row.IsLate ? ColRed : row.IsCritical ? ColOrange : row.Severity == "high" ? ColBlue : ColCyan;
                Panel(16f, rowY, sideWidth - 32f, 150f, ColPanel);
                Panel(16f, rowY, 8f, 150f, accent);
                Text(row.Label, 36f, rowY + 16f, sideWidth - 64f, 60f, accent);
                Text(row.DetailText, 28f, rowY + 96f, sideWidth - 64f, 32f, ColMuted);
                rowIndex++;
            }

            if (_hud.ActiveEventsOpen > _hud.ActiveEventRows.Count)
                Text("+" + (_hud.ActiveEventsOpen - _hud.ActiveEventRows.Count) + " DALEJ W KOLEJCE", 24f, railTop + 576f, sideWidth - 48f, 22f, ColCyan);

            return;
        }

        if (_hud.ActiveEventsSilent)
        {
            Panel(16f, railTop + 110f, sideWidth - 32f, 96f, ColPanel);
            Text("BRAK OTWARTYCH ZGLOSZEN", 32f, railTop + 132f, sideWidth - 64f, 44f, ColMuted);
            return;
        }

        // Stub (brak snapanu sesji - preview albo offline): oznaczony, zeby nie udawac stanu serwera.
        var callY = railTop + 110f;
        Panel(16f, callY, sideWidth - 32f, 150f, ColPanel);
        Panel(16f, callY, 8f, 150f, ColRed);
        Text("CZEKAM NA DANE SESJI", 36f, callY + 16f, sideWidth - 64f, 60f, ColRed);
        Text("STUB - BRAK SNAPSHOTU", 36f, callY + 96f, sideWidth - 64f, 32f, ColMuted);
    }

    /// <summary>Projekcja raila zdarzen do modelu HUD. Serwer ukorda pilnosc, tu tylko odczyt (docs/implementation/64).</summary>
    private void SyncActiveEventsFromSession()
    {
        if (_session is null)
        {
            _hud.SetActiveEvents(null);
            return;
        }

        var board = _session.ActiveEvents;
        _hud.SetActiveEvents(new ShiftActiveEventsSnapshot(
            board.OpenCount,
            board.CriticalCount,
            board.LateCount,
            board.BreachedByServer,
            board.HasSnapshot,
            board.Rows));
    }

    /// <summary>
    /// Projekcja panelu dyspozycji do modelu HUD. Selekcje i lokalny countdown liczy
    /// DispatchPanelModel, a autorytetem jest DispatchActionService (docs/implementation/65).
    /// </summary>
    private void SyncDispatchFromSession()
    {
        if (_session is null)
        {
            _hud.SetDispatch(null);
            return;
        }

        var panel = _session.Dispatch;
        var unitRows = new List<string>();
        var unitStatuses = new List<string>();
        for (var index = 0; index < panel.UnitsInRail.Count && index < ShiftHudModel.DispatchRowLimit; index++)
        {
            var unit = panel.UnitsInRail[index];
            var cooling = panel.LocalCooldownSeconds(unit.UnitId);
            var suffix = cooling > 0
                ? "COOLDOWN " + cooling + "S"
                : unit.EtaSeconds is int eta ? "ETA " + eta + "S" : unit.Status;
            unitRows.Add(unit.DisplayName + "  " + suffix);
            unitStatuses.Add(unit.Status);
        }

        var targetRows = new List<string>();
        var targetSeverities = new List<string>();
        for (var index = 0; index < panel.IncidentsInRail.Count && index < ShiftHudModel.DispatchRowLimit; index++)
        {
            var incident = panel.IncidentsInRail[index];
            targetRows.Add(incident.Title + "  " + incident.Severity.ToUpperInvariant());
            targetSeverities.Add(incident.Severity);
        }

        _hud.SetDispatch(new ShiftDispatchSnapshot(
            panel.HasUnits,
            panel.HasIncidents,
            panel.UnitsInRail.Count,
            panel.AvailableUnits,
            panel.CooldownActiveUnits,
            panel.SelectedUnit is not null,
            panel.SelectedIncident is not null,
            panel.SelectedAction is not null,
            panel.CanSubmit(),
            panel.SelectedUnit?.DisplayName,
            panel.SelectedIncident?.Title,
            panel.SelectedActionLabel,
            panel.LastOutcomeMessage,
            unitRows,
            targetRows,
            unitStatuses,
            targetSeverities));
    }

    /// <summary>
    /// Wysyla polecenie dyspozycji do serwera. Klient nie duplikuje regul serwera: tutaj tylko
    /// walidacja selections i sygnal audio, decyzje i skutki liczy DispatchActionService (65).
    /// </summary>
    private void SubmitDispatchSelection()
    {
        if (_session is null)
        {
            return;
        }

        var panel = _session.Dispatch;
        var kind = panel.SelectedAction;
        if (kind is null || !panel.CanSubmit())
        {
            _music?.Trigger(SfxCueTable.DispatchReject);
            return;
        }

        _music?.Trigger(SfxCueTable.DispatchConfirm);
        _session.RequestDispatchAction(kind.Value);
    }

    /// <summary>Projekcja migawki operatora (GET /api/v1/operator-intake) do HUDu. Selekcje i odliczanie
    /// liczy OperatorIntakePanelModel, dlatego pass Draw i hit test czytaja jedna prawde
    /// (docs/implementation/66_OPERATOR_INTAKE_PANEL.md).</summary>
    private void SyncIntakeFromSession()
    {
        if (_session is null)
        {
            _hud.SetIntake(null);
            return;
        }

        var panel = _session.Intake;
        var cardRows = new List<string>();
        var cardMeta = new List<string>();
        var cardStates = new List<string>();
        var cardPriorities = new List<string>();
        for (var index = 0; index < panel.CardsInRail.Count && index < ShiftHudModel.IntakeRowLimit; index++)
        {
            var card = panel.CardsInRail[index];
            var remaining = panel.CountdownSeconds(card.IncidentId);
            cardRows.Add(card.Title);
            var categoryLabel = string.IsNullOrWhiteSpace(card.CategoryLabel) ? card.Category : card.CategoryLabel;
            cardMeta.Add(categoryLabel + "  " + (remaining > 0 ? remaining + "S" : "BEZ TERMINU"));
            cardStates.Add(card.CardState);
            cardPriorities.Add(card.Priority);
        }

        _hud.SetIntake(new ShiftIntakeSnapshot(
            panel.HasCards,
            panel.RailCards,
            panel.ActiveCards,
            panel.EscalatedCards,
            panel.FailedCards,
            panel.SelectedCard is not null,
            panel.SelectedAction is not null,
            panel.CanSubmit(),
            panel.SelectedCard?.Title,
            panel.SelectedActionLabel,
            panel.LastOutcomeMessage,
            cardRows,
            cardMeta,
            cardStates,
            cardPriorities,
            panel.CategoryFilterActive ? "FILTR: " + panel.CategoryFilterLabel : "FILTR: WSZYSTKIE",
            panel.CategoryFilterActive,
            panel.CategorySummaryText));
    }

    /// <summary>Wysyla eskalacje operatora: sesje, idempotentnosc i kolejnosc pilnuje serwer
    /// (SessionService.ApplyEscalation), więc klient tylko sklada request i gra potwierdzenie albo odmowe.</summary>
    private void SubmitIntakeSelection()
    {
        if (_session is null)
        {
            return;
        }

        var panel = _session.Intake;
        var kind = panel.SelectedAction;
        if (kind is null || !panel.CanSubmit())
        {
            _music?.Trigger(SfxCueTable.DispatchReject);
            return;
        }

        _music?.Trigger(SfxCueTable.DispatchConfirm);
        _session.RequestIntakeAction(kind.Value);
    }

    /// <summary>
    /// Rysuje prawy rail panelu dyspozycji: jednostki, cele, akcje i karte wysylki.
    /// Geometria jest ta sama co w RebuildHitMap, dlatego pass Draw i trafienia palca nie rozjezdzaja sie.
    /// </summary>
    private void DrawDispatchRail(float railX, float railTop, float railWidth)
    {
        var inner = railX + UiScreenLayout.DispatchRailInset;
        var cardWidth = railWidth - 2f * UiScreenLayout.DispatchRailInset;

        Text("PANEL DYSPOZYCJI", railX + 24f, railTop + 16f, railWidth - 48f, 26f, ColWhite);
        Text(_hud.DispatchSummaryText, railX + 24f, railTop + 48f, railWidth - 48f, 22f, ColMuted);

        if (!_hud.DispatchVisible)
        {
            // Brak danych sesji: widoczny stub, zeby HUD nie udawal stanu serwera.
            var waitY = railTop + 118f;
            Panel(inner, waitY, cardWidth, 150f, ColPanel);
            Panel(inner, waitY, 6f, 150f, ColRed);
            Text("CZEKAM NA DANE SESJI", inner + 18f, waitY + 30f, cardWidth - 36f, 34f, ColRed);
            Text("STUB - BRAK STATUSU JEDNOSTEK", inner + 18f, waitY + 80f, cardWidth - 36f, 28f, ColMuted);
            return;
        }

        Text("JEDNOSTKI", railX + 24f, railTop + 92f, railWidth - 48f, 24f, ColCyan);
        for (var index = 0; index < _hud.DispatchUnitLabels.Count; index++)
        {
            var label = _hud.DispatchUnitLabels[index];
            var rowY = UiScreenLayout.DispatchUnitRowY(index);
            var status = index < _hud.DispatchUnitStatuses.Count ? _hud.DispatchUnitStatuses[index] : string.Empty;
            var accent = DispatchStatusAccent(status);
            var picked = _hud.DispatchSelectedUnitLabel.Length > 0
                && label.StartsWith(_hud.DispatchSelectedUnitLabel, System.StringComparison.Ordinal);
            Panel(inner, rowY, cardWidth, UiScreenLayout.DispatchUnitHeight, ColPanel);
            Panel(inner, rowY, picked ? 10f : 6f, UiScreenLayout.DispatchUnitHeight, accent);
            Text(label, inner + 18f, rowY + 18f, cardWidth - 36f, 34f, picked ? ColWhite : accent);
            Text(status.ToUpperInvariant(), inner + 18f, rowY + 80f, cardWidth - 36f, 28f, ColMuted);
        }

        Text("CELE AKCJI", railX + 24f, railTop + 560f, railWidth - 48f, 24f, ColOrange);
        for (var index = 0; index < _hud.DispatchIncidentLabels.Count; index++)
        {
            var rowY = UiScreenLayout.DispatchTargetRowY(index);
            var severity = index < _hud.DispatchTargetSeverities.Count ? _hud.DispatchTargetSeverities[index] : string.Empty;
            var accent = DispatchSeverityAccent(severity);
            var picked = _hud.DispatchSelectedIncidentLabel.Length > 0
                && _hud.DispatchIncidentLabels[index].StartsWith(_hud.DispatchSelectedIncidentLabel, System.StringComparison.Ordinal);
            Panel(inner, rowY, cardWidth, UiScreenLayout.DispatchTargetHeight, ColPanel);
            Panel(inner, rowY, picked ? 10f : 6f, UiScreenLayout.DispatchTargetHeight, accent);
            Text(_hud.DispatchIncidentLabels[index], inner + 18f, rowY + 12f, cardWidth - 36f, 30f, picked ? ColWhite : accent);
            Text(severity.ToUpperInvariant(), inner + 18f, rowY + 56f, cardWidth - 36f, 24f, ColMuted);
        }

        Text("AKCJE DYSPOZYTORA", railX + 24f, railTop + 936f, railWidth - 48f, 24f, ColWhite);
        for (var index = 0; index < DispatchActions.Kinds.Length; index++)
        {
            var kind = DispatchActions.Kinds[index];
            var cardY = UiScreenLayout.DispatchActionRowY(index);
            var selected = _hud.DispatchActionPicked && _hud.DispatchActionLabel == kind.Label();
            Panel(inner, cardY, cardWidth, UiScreenLayout.DispatchActionHeight, selected ? ColPanelDim : ColPanel);
            Panel(inner, cardY, selected ? 8f : 4f, UiScreenLayout.DispatchActionHeight, selected ? ColGreen : ColMuted);
            Text(kind.Label() + "  " + kind.Detail(), inner + 18f, cardY + 14f, cardWidth - 36f, 32f, selected ? ColGreen : ColWhite);
        }

        Text(_hud.DispatchDetailText, railX + 24f, UiScreenLayout.DispatchDetailY(), railWidth - 48f, 24f,
            _hud.DispatchReady ? ColGreen : ColMuted);

        var sendY = UiScreenLayout.DispatchSendY();
        var ready = _hud.DispatchReady;
        Panel(inner, sendY, cardWidth, UiScreenLayout.DispatchSendHeight, ready ? ColPanel : ColPanelDim);
        Panel(inner, sendY, 8f, UiScreenLayout.DispatchSendHeight, ready ? ColGreen : ColPanelDim);
        Text("WYSLIJ POLECENIE", inner + 20f, sendY + 16f, cardWidth - 40f, 36f, ready ? ColGreen : ColMuted);
        Text(_hud.DispatchSelectedUnitLabel.Length > 0 ? _hud.DispatchSelectedUnitLabel : "BRAK JEDNOSTKI",
            inner + 20f, sendY + 56f, cardWidth - 40f, 24f, ColMuted);
    }

    private static Color4 DispatchStatusAccent(string status) => status switch
    {
        "available" => ColGreen,
        "on_route" => ColBlue,
        "at_scene" => ColCyan,
        "returning" => ColCyan,
        "cooldown" => ColOrange,
        "blocked" => ColRed,
        _ => ColMuted,
    };

    private static Color4 DispatchSeverityAccent(string severity) => severity switch
    {
        "critical" => ColRed,
        "high" => ColOrange,
        "medium" => ColBlue,
        _ => ColCyan,
    };


    /// <summary>Rysuje panel zgloszen operatora pod kolejka zdarzen: karty migawki, akcje ESKALUJ i karte
    /// wysylki. Geometria jest ta sama co w RebuildHitMap, dlatego pass Draw i trafienia palca nie rozjezdzaja
    /// sie (docs/implementation/66_OPERATOR_INTAKE_PANEL.md).</summary>
    private void DrawIntakePanel()
    {
        var railX = UiScreenLayout.IntakeRailX();
        var railWidth = UiScreenLayout.ActiveShiftLeftRailWidth();
        var inner = railX + UiScreenLayout.IntakeRailInset;
        var cardWidth = UiScreenLayout.IntakePanelWidth();
        var panelTop = UiScreenLayout.IntakePanelTop();

        Panel(inner, panelTop - 16f, cardWidth, 2f, ColRed);
        Text("PANEL ZGLOSZEN (OPERATOR)", railX + 24f, panelTop, railWidth - 48f, 26f, ColWhite);
        Text(_hud.IntakeSummaryText, railX + 24f, panelTop + 32f, railWidth - 48f, 20f, ColMuted);

                if (!_hud.IntakeVisible)
        {
            var waitY = UiScreenLayout.IntakeCardRowY(0);
            Panel(inner, waitY, cardWidth, UiScreenLayout.IntakeCardHeight, ColPanel);
            Panel(inner, waitY, 6f, UiScreenLayout.IntakeCardHeight, ColOrange);
            Text("CZEKAM NA DANE SESJI", inner + 16f, waitY + 22f, cardWidth - 32f, 24f, ColOrange);
            Text("STUB - BRAK MIGAWKI OPERATORA", inner + 16f, waitY + 54f, cardWidth - 32f, 22f, ColMuted);
            return;
        }

        var filterY = UiScreenLayout.IntakeFilterY();
        var filterActive = _hud.IntakeFilterActive;
        Panel(inner, filterY, cardWidth, UiScreenLayout.IntakeFilterHeight, filterActive ? ColPanelDim : ColPanel);
        Panel(inner, filterY, 6f, UiScreenLayout.IntakeFilterHeight, filterActive ? ColOrange : ColMuted);
        Text(_hud.IntakeFilterText, inner + 16f, filterY + 2f, cardWidth - 32f, 20f, filterActive ? ColOrange : ColWhite);
        Text(_hud.IntakeCategorySummaryText, inner + 16f, filterY + 24f, cardWidth - 32f, 18f, ColMuted);
        for (var index = 0; index < _hud.IntakeCardLabels.Count && index < UiScreenLayout.IntakeCardSlots; index++)
        {
            var rowY = UiScreenLayout.IntakeCardRowY(index);
            var state = index < _hud.IntakeCardStates.Count ? _hud.IntakeCardStates[index] : string.Empty;
            var priority = index < _hud.IntakeCardPriorities.Count ? _hud.IntakeCardPriorities[index] : string.Empty;
            var accent = IntakeStateAccent(state);
            var picked = _hud.IntakeCardPicked && _hud.IntakeSelectedCardLabel.Length > 0
                && _hud.IntakeCardLabels[index].StartsWith(_hud.IntakeSelectedCardLabel, System.StringComparison.Ordinal);

            Panel(inner, rowY, cardWidth, UiScreenLayout.IntakeCardHeight, picked ? ColPanelDim : ColPanel);
            Panel(inner, rowY, picked ? 10f : 6f, UiScreenLayout.IntakeCardHeight, picked ? accent : ColMuted);
            Text(_hud.IntakeCardLabels[index], inner + 16f, rowY + 10f, cardWidth - 32f, 26f, picked ? ColWhite : accent);
            Text(index < _hud.IntakeCardMeta.Count ? _hud.IntakeCardMeta[index] : string.Empty,
                inner + 16f, rowY + 42f, cardWidth - 32f, 22f, IntakePriorityAccent(priority));
            Text(state.ToUpperInvariant(), inner + 16f, rowY + 72f, cardWidth - 32f, 22f, ColMuted);
        }

        var actionY = UiScreenLayout.IntakeActionY();
        var actionPicked = _hud.IntakeActionPicked;
        Panel(inner, actionY, cardWidth, UiScreenLayout.IntakeActionHeight, actionPicked ? ColPanelDim : ColPanel);
        Panel(inner, actionY, actionPicked ? 8f : 4f, UiScreenLayout.IntakeActionHeight, actionPicked ? ColGreen : ColMuted);
        Text(_hud.IntakeActionLabel, inner + 16f, actionY + 14f, cardWidth - 32f, 26f, actionPicked ? ColGreen : ColWhite);

        Text(_hud.IntakeDetailText, railX + 24f, UiScreenLayout.IntakeDetailY(), railWidth - 48f, 22f,
            _hud.IntakeReady ? ColGreen : ColMuted);

        var sendY = UiScreenLayout.IntakeSendY();
        var ready = _hud.IntakeReady;
        Panel(inner, sendY, cardWidth, UiScreenLayout.IntakeSendHeight, ready ? ColPanel : ColPanelDim);
        Panel(inner, sendY, 8f, UiScreenLayout.IntakeSendHeight, ready ? ColGreen : ColPanelDim);
        Text("WYSLIJ ESKALACJE", inner + 16f, sendY + 14f, cardWidth - 32f, 28f, ready ? ColGreen : ColMuted);
        Text(_hud.IntakeSelectedCardLabel.Length > 0 ? _hud.IntakeSelectedCardLabel : "BRAK ZGLOSZENIA",
            inner + 16f, sendY + 56f, cardWidth - 32f, 22f, ColMuted);
    }

    private static Color4 IntakeStateAccent(string state) =>
        state switch
        {
            "active" => ColCyan,
            "escalated" => ColGreen,
            "fail" => ColRed,
            "empty" => ColMuted,
            _ => ColOrange,
        };

    private static Color4 IntakePriorityAccent(string priority) =>
        priority switch
        {
            "critical" => ColRed,
            "high" => ColOrange,
            "medium" => ColBlue,
            "low" => ColMuted,
            _ => ColCyan,
        };

    /// <summary>Układa rail zdarzeń i liczy wiersze widoczne na telefonie w pionie.</summary>
    private void DrawActiveShift()
    {
        // Geometria rai jest ta sama co w UiScreenLayout: pass Draw i trafienia palca maja jedna prawde.
        var topHeight = UiScreenLayout.ActiveShiftTopHeight();
        var sideWidth = UiScreenLayout.ActiveShiftLeftRailWidth();
        var rightWidth = UiScreenLayout.DispatchRailWidth;
        var bottomHeight = UiScreenLayout.ActiveShiftBottomBandHeight();
        var gap = 14f;
        var railTop = topHeight + 4f;
        var railBottom = ViewHeight - bottomHeight - 4f;

        Panel(0f, 0f, ViewWidth, topHeight, ColTopBar);
        Text("112", 32f, 12f, 64f, topHeight - 24f, ColRed);
        Text("CENTRUM ALARMOWE / DYZUR AKTYWNY  \u2022  ROLA: " + _hud.RoleHudTitle, 110f, 16f, 640f, 26f, ColWhite);
        Text("MIASTO NOWOGROD  •  09:42  •  SIEC STABILNA" + _hud.ConnectionText, 110f, 48f, 700f, 22f, ColMuted);
        Text(_hud.IncidentCounterText, ViewWidth - 340f, 16f, 300f, 26f, ColRed);
        Text("03 JEDNOSTKI  \u2022  AI ONLINE  \u2022  " + _hud.CityPressureText, ViewWidth - 380f, 48f, 340f, 22f, PressureAccent(_hud.CityPressureBand));
        Panel(0f, topHeight, ViewWidth, 4f, ColRed);

        Panel(0f, railTop, sideWidth, railBottom - railTop, ColPanelDim);
        // Akcent dominanty roli (docs/ui/01): operator patrzy kolejke zgloszen, koordynator tablice zdarzen.
        Panel(0f, railTop, sideWidth, 6f,
            (_hud.RoleHudLayoutFor.IntakeDominant || _hud.RoleHudLayoutFor.EventsDominant) ? ColCyan : ColPanelDim);
        Text("KOLEJKA ZGLOSZEN", 24f, railTop + 16f, sideWidth - 48f, 30f, ColWhite);
        Text(_hud.ActiveEventsSummaryText, 24f, railTop + 52f, sideWidth - 48f, 24f, ColMuted);
        Text(_hud.SlaText, 24f, railTop + 84f, sideWidth - 48f, 22f, _hud.SlaOverdue ? ColRed : ColOrange);

        DrawIncidentRail(railTop, sideWidth);
        Text(_hud.ActiveEventsDetailText, 24f, railTop + 576f, sideWidth - 48f, 22f, ColMuted);

        // Licznik wspolnych akcji coop: pusty rail = nic nie rysujemy, zeby nie kłamac o stanie serwera.
        if (_hud.SharedActionsVisible)
            Text(_hud.SharedActionsText, 24f, railTop + 604f, sideWidth - 48f, 26f,
                _hud.SharedActionsAwaitingAck > 0 ? ColOrange : ColCyan);

        // Badge BOT: o przejęciach decyduje serwer, tu tylko projekcja (docs/ai/06, docs/implementation/63).
        if (_hud.BotFillVisible)
        {
            Text(_hud.BotFillText, 24f, railTop + 636f, sideWidth - 48f, 26f,
                _hud.BotStabilization ? ColOrange : ColGreen);
            Text(_hud.BotDetailText, 24f, railTop + 666f, sideWidth - 48f, 22f, ColMuted);
        }

        // Panel zgloszen operatora na lewym railu: to projekcja migawki z GET /api/v1/operator-intake,
        // reguly nie dublujemy - selekcje i odliczanie liczy OperatorIntakePanelModel (docs/implementation/66).
        DrawIntakePanel();

        Text("WYBIERZ ZGLOSZENIE", 24f, railBottom - 40f, sideWidth - 48f, 26f, ColMuted);

        var rx = UiScreenLayout.DispatchRailX();
        Panel(rx, railTop, rightWidth, railBottom - railTop, ColPanelDim);
        // Akcent dominanty roli na raiu dyspozycji (docs/ui/01).
        Panel(rx, railTop, rightWidth, 6f, _hud.RoleHudLayoutFor.DispatchDominant ? ColCyan : ColPanelDim);
        // Rail dyspozycji: selekcje i cooldowny liczy DispatchPanelModel, autorytetem jest serwer
        // (docs/implementation/65_DISPATCH_PANEL.md). Sztywne karty z makiety znikaja.
        DrawDispatchRail(rx, railTop, rightWidth);

        var mapX = sideWidth + gap;
        var mapW = ViewWidth - sideWidth - rightWidth - 2f * gap;
        // Piny i trasy ida z prezentacji mapy runtime (CityMapDto + PlayableRuntimeMapDto).
        // Zapamietaj geometrie mapy: dzieki temu efekt warstwy mapy nie ma drugiej prawdy o ukladzie.
        _mapRect = new Stride.Core.Mathematics.RectangleF(mapX, railTop, mapW, railBottom - railTop);
        Panel(mapX, railTop, mapW, railBottom - railTop, ColMap);
        // Akcent dominanty roli na mapie: dyspozytor jednostki, oficer kryzysowy obciazenie miasta.
        Panel(mapX, railTop, mapW, 6f,
            (_hud.RoleHudLayoutFor.DispatchDominant || _hud.RoleHudLayoutFor.CityPressureDominant) ? ColCyan : ColMap);
        DrawRuntimeMap(mapX, railTop, mapW, railBottom - railTop);
        // TODO (docs/art/23): mapa = Game.Content.LoadScene + atlas drug; G3 = RouteToMapRenderer.
        if (_flow.BotFillActive)
        {
            Text("Gracz rozlaczyl sie - bot przejmuje jego role.", mapX + 8f, railBottom - 44f, mapW - 16f, 28f, ColOrange);
        }

        var sheetY = railBottom - _sheet.Height;
        Panel(0f, sheetY, ViewWidth, _sheet.Height, ColPanel);
        Text(_sheet.IsDetailsVisible ? _sheet.Details : _sheet.Title, 24f, sheetY + 16f, ViewWidth - 48f, 40f, ColWhite);
        var bottomY = UiScreenLayout.ActiveShiftBottomY();
        Panel(0f, bottomY, ViewWidth, bottomHeight, ColTopBar);
        for (var i = 0; i < _flow.Slots.Count && i < RoleType.All.Count; i++)
        {
            var slot = _flow.Slots[i];
            var chip = UiScreenLayout.RoleChip(i, RoleType.All[i]);
            var chipColor = slot.State switch
            {
                SlotState.Open => ColMuted,
                SlotState.Reserved => ColBlue,
                SlotState.LockedByMode => ColPanelDim,
                SlotState.BotAssigned => ColGreen,
                SlotState.PlayerAssigned => ColCyan,
                SlotState.ReconnectPending => ColOrange,
                _ => ColRed,
            };
            Panel(chip.X, chip.Y, chip.W, chip.H, ColPanel);
            Panel(chip.X, chip.Y, 8f, chip.H, chipColor);
            Text(slot.RoleType, chip.X + 12f, chip.Y + 12f, chip.W - 24f, 32f, ColWhite);
            Text(slot.State.ToString(), chip.X + 12f, chip.Y + 48f, chip.W - 24f, 24f, ColMuted);
        }

        Text("O USTAWIENIA  \u2022  U I DYSPOZYCJA  \u2022  J E T F ZGLOSZEN  \u2022  Y WYSLIJ", 24f, bottomY + 116f, ViewWidth - 48f, 26f, ColMuted);
    }

    private void DrawReport()
    {
        var report = _flow.ReportView;
        var ready = report.IsReady;
        var accent = ReportAccent(report.OutcomeLabel);

        Panel(0f, 0f, ViewWidth, 112f, ColTopBar);
        Text("MISJA 01", 40f, 36f, 320f, 44f, ColWhite);
        Text("RAPORT", 700f, 40f, 340f, 32f, ColMuted);
        Text(ready ? report.GradeLabel : "SUKCES", 56f, 180f, 520f, 96f, accent);
        Text(ready ? report.StarsText + "   " + report.OutcomeLabel : "KPI 03 \u2022 ETA 02", 600f, 220f, 424f, 48f, ColWhite);

        Panel(56f, 360f, 288f, 280f, ColPanel);
        Panel(56f, 360f, 8f, 280f, ColGreen);
        Text("CZAS REAKCJI 42 S", 80f, 384f, 240f, 44f, ColWhite);
        Panel(396f, 360f, 288f, 280f, ColPanel);
        Panel(396f, 360f, 8f, 280f, ColBlue);
        Text("JEDNOSTKI 03", 420f, 384f, 240f, 44f, ColWhite);
        Panel(736f, 360f, 288f, 280f, ColPanel);
        Panel(736f, 360f, 8f, 280f, ColOrange);
        Text("BOTY 02 / 03", 760f, 384f, 240f, 44f, ColWhite);

        Panel(56f, 700f, 968f, 420f, ColPanel);
        Text("PODSUMOWANIE DYZURU", 96f, 750f, 888f, 44f, ColWhite);
        if (ready)
        {
            var lineY = 790f;
            foreach (var metric in report.MetricLines)
            {
                Text(metric, 96f, lineY, 888f, 34f, ColWhite);
                lineY += 44f;
            }
            foreach (var highlight in report.HighlightLines)
            {
                if (lineY > 1020f) break;
                var highlightColor = highlight.StartsWith("NAJWEKSZE") ? ColOrange : ColGreen;
                Text(highlight, 96f, lineY, 888f, 34f, highlightColor);
                lineY += 44f;
            }

            Text(report.Advice, 96f, lineY + 6f, 888f, 40f, ColMuted);
            var hintY = lineY + 60f;
            foreach (var hint in report.FailureLines)
            {
                if (hintY > 1056f) break;
                Text(hint, 96f, hintY, 888f, 40f, ColOrange);
                hintY += 55f;
            }
        }
        else
        {
            Text("03 zgloszenia obsluzone w ETA", 96f, 820f, 888f, 40f, ColMuted);
            Text("02 boty przejely role po rozlaczeniach", 96f, 880f, 888f, 40f, ColMuted);
            Text("Wspolpraca 4 rol bez duplikacji dzialan", 96f, 940f, 888f, 40f, ColMuted);
        }

        foreach (var target in ReportTargets())
        {
            var cardColor = target.Action == UiAction.ReportNextMission ? ColPanel : ColPanelDim;
            Panel(target.X, target.Y, target.W, target.H, cardColor);
            Panel(target.X, target.Y, 8f, target.H, accent);
            Text(RoundReportModel.Label(CtaFor(target.Action)), target.X + 24f, target.Y + 50f, target.W - 48f, 64f, ColWhite);
        }
        Text("DOTYK CTA  \u2022  ESC \u2014 MENU GLOWNE", 56f, 1600f, 968f, 32f, ColMuted);
        Text(ready ? "R MENU  \u2022  P POWTORZ  \u2022  N NASTEPNA MISJA" : "R POWROT DO MENU", 56f, 1660f, 968f, 32f, ColMuted);
    }

    /// <summary>
    /// Punkt integracji prezentacji: petla rundy z GameSessionManager zasilja raport
    /// Rozwiazanie obiektu sesji w scenie jest leniwe i robione jednokrotnie.
    /// </summary>
    private void BindSessionRound()
    {
        if (_roundBound)
        {
            return;
        }

        var sceneSystem = _services.GetService<Stride.Engine.SceneSystem>();
        var entities = sceneSystem?.SceneInstance?.RootScene?.Entities;
        if (entities is null)
        {
            return;
        }

        foreach (var entity in entities)
        {
            var session = entity.Get<GameSessionManager>();
            if (session is not null)
            {
                _session = session;
                _flow.BindRound(session.Round);
                _roundBound = true;
                // Alarmy audio ida tym samym feedem co HUD (docs/implementation/55).
                session.Objectives.OnFeedEntry += HandleSessionFeedEntry;
                _feedAudioBound = true;
                if (!_lobbyBound)
                {
                    // Roster lobby wchodzi przez watek gry: TickCoopLobbyAsync kreci sie w petli Execute,
                    // więc flow nie dostaje snapshotow z watkow pobocznych (docs/implementation/61).
                    session.OnLobbyChanged += HandleLobbyChanged;
                    _lobbyBound = true;
                }
                return;
            }
        }
    }

    /// <summary>
    /// Serwer lobby mowi, kto jest w srodku i czy jest gotowy. Ten sam snapshot karmi baner i decyzje
    /// klawiszy, dzieki czemu tap oraz klawisz nie moga pokazac innego rosteru (docs/implementation/61).
    /// </summary>
    private void HandleLobbyChanged(LobbyDto? lobby)
    {
        _flow.ApplyCoopLobby(lobby, _session?.PlayerId);
    }
    /// <summary>
    /// Feed sesji jest jedynym zrodlem alarmow: to, co gracz slyszy i widzi, nie moze rozjechac sie
    /// od listy zdarzen na HUD (docs/audio/02, docs/audio/28, docs/art/08, docs/implementation/55, 56).
    /// Audio i VFX sa od niezalezne: brak miksera nie gasi efektu na ekranie i odwrotnie.
    /// </summary>
    private void HandleSessionFeedEntry(Alarm112.Game.Scripts.Session.EventFeedEntry entry)
    {
        if (entry is null)
        {
            return;
        }

        var isCritical = entry.Priority == ObjectivePriority.Critical;
        if (_music is not null)
        {
            var key = FeedAudioRouter.ResolveSfxKey(entry.RefId, isCritical);
            if (key is not null)
            {
                _music.Trigger(key);
            }
        }

        var cueId = FeedVfxRouter.ResolveVfxCueId(entry.RefId, isCritical);
        if (cueId is not null)
        {
            _vfx.Trigger(cueId);
        }
    }

    private static Color4 ReportAccent(string outcomeLabel) => outcomeLabel switch
    {
        "Misja nieudana" => ColRed,
        "Czesciowy sukces" => ColOrange,
        _ => ColGreen,
    };

    private void DrawSelectionFocus()
    {
        Panel(56f, 356f, 968f, 4f, ColWhite);
        Panel(56f, 528f, 968f, 4f, ColWhite);
        Panel(56f, 356f, 4f, 172f, ColWhite);
        Panel(1020f, 356f, 4f, 172f, ColWhite);
        Text(_flow.ActiveStateKey, 56f, 560f, 968f, 32f, ColBlue);
    }

    /// <summary>
    /// QuickPlay is the role-selection screen of the slice (docs/ui/30). Solo keeps the local
    /// player on CallOperator and lets AI bots fill the rest, so the four chips preview the
    /// roster and bot-fill; they never claim a different server-authoritative role. Difficulty
    /// and bot weak-spot preview stay an MVP stub until a role-catalog config exists
    /// (docs/implementation/68). Card geometry reuses UiScreenLayout.RoleChip, so the tap targets
    /// are the exact rectangles being drawn.
    /// </summary>
    private void DrawQuickPlayRoleSelection()
    {
        Panel(0f, 0f, ViewWidth, 112f, ColTopBar);
        Text("SZYBKI DYZUR", 40f, 36f, 520f, 44f, ColWhite);
        Text("WYBIERZ ROLE", 660f, 40f, 380f, 32f, ColMuted);

        var slots = _flow.Slots;
        var cards = slots.Count > 0
            ? RoleSelectionPreview.Build(slots, _flow.SelectedRole)
            : RoleSelectionPreview.PreviewSolo(_flow.SelectedRole);

        Text("Solo: gracz = Operator + boty AI. Tapnij role, boty przejma reszte.",
            56f, 200f, 968f, 32f, ColMuted);
        Text(RoleSelectionPreview.RosterSummary(cards), 56f, 250f, 968f, 40f, ColWhite);

        var start = UiScreenLayout.QuickPlayStartCard();
        Panel(start.X, start.Y, start.W, start.H, ColPanel);
        Panel(start.X, start.Y, 8f, start.H, ColGreen);
        Text("START DYZURU", start.X + 32f, start.Y + 40f, start.W - 64f, 44f, ColWhite);

        var chipTop = UiScreenLayout.RoleChip(0, RoleType.All[0]).Y;
        Text("Tapnij role, aby przeniesc lokalnego gracza; boty obsadza pozostale.",
            56f, chipTop - 52f, 968f, 28f, ColMuted);

        for (var i = 0; i < cards.Count && i < RoleType.All.Count; i++)
        {
            var card = cards[i];
            var chip = UiScreenLayout.RoleChip(i, RoleType.All[i]);
            var accent = RoleCardAccent(card.StateLabel);
            Panel(chip.X, chip.Y, chip.W, chip.H, ColPanel);
            Panel(chip.X, chip.Y, 8f, chip.H, accent);
            if (card.Selected)
                Panel(chip.X, chip.Y, chip.W, 4f, ColCyan);
            Text(card.Title, chip.X + 14f, chip.Y + 10f, chip.W - 28f, 24f, ColWhite);
            Text(card.StateLabel, chip.X + 14f, chip.Y + 40f, chip.W - 28f, 20f, accent);
            var detail = string.IsNullOrEmpty(card.BotPreview) ? card.Occupant : card.BotPreview;
            Text(detail, chip.X + 14f, chip.Y + 62f, chip.W - 28f, 20f, ColMuted);
        }
    }

    // Slot-state accent reused on the QuickPlay cards; decoration only, never gates a hit test.
    private static Color4 RoleCardAccent(string stateLabel) => stateLabel switch
    {
        "BOT AI" => ColGreen,
        "GRACZ" => ColCyan,
        "REZERWACJA" => ColBlue,
        "RECONNECT" => ColOrange,
        "ZABLOKOWANA" => ColPanelDim,
        "NEDOSTEPNA" => ColRed,
        _ => ColMuted,
    };

    private void PushAudioSettings()
    {
        _audio.SetMasterGain((float)_flow.AudioSettings.EffectiveGain);
        _settings.Save(_flow.AudioSettings.Snapshot());
    }

    /// <summary>
    /// Jedno rozgalenie intencji dla klawiatury i dotyku: tap i klawisz wykonuja te sama akcje,
    /// dlatego sciezki wejscia nie moga sie rozjsc (docs/implementation/57).
    /// </summary>
    private void Dispatch(UiAction action, string? payload = null)
    {
        switch (action)
        {
            case UiAction.Advance:
                _flow.Advance();
                break;
            case UiAction.GoHome:
                _flow.GoHome();
                break;
            case UiAction.ToggleSettings:
                _flow.ToggleSettings();
                break;
            case UiAction.ToggleMute:
                _flow.ToggleMute();
                PushAudioSettings();
                break;
            case UiAction.ToggleReducedMotion:
                // VFX czyta te flage przy Update, render nie ma wlasnego licznika animacji.
                _router.ReducedMotion = !_router.ReducedMotion;
                break;
            case UiAction.VolumeDown:
                _flow.AdjustVolume(-AudioSettingsModel.VolumeStep);
                PushAudioSettings();
                break;
            case UiAction.VolumeUp:
                _flow.AdjustVolume(AudioSettingsModel.VolumeStep);
                PushAudioSettings();
                break;
            case UiAction.MoveSelectionDown:
                _flow.MoveSelection(1);
                break;
            case UiAction.MoveSelectionUp:
                _flow.MoveSelection(-1);
                break;
            case UiAction.SelectWidget:
                if (payload is not null)
                {
                    _flow.Select(payload);
                }

                break;
            case UiAction.PickRole:
                if (payload is not null)
                {
                    _flow.PickRole(payload);
                }

                break;
            case UiAction.ReportHome:
                if (!_flow.ChooseReportCta(MissionCta.Home))
                {
                    _flow.GoHome();
                }

                break;
            case UiAction.ReportRetry:
                _flow.ChooseReportCta(MissionCta.Retry);
                break;
            case UiAction.ReportNextMission:
                _flow.ChooseReportCta(MissionCta.NextMission);
                break;
            case UiAction.LobbyCreate:
                _session?.RequestCreateCoopLobby();
                break;
            case UiAction.LobbyReady:
                _session?.RequestCoopLobbyReady(!_flow.CoopLobby.SelfIsReady);
                break;
            case UiAction.LobbyStart:
                _session?.RequestStartCoopLobby();
                break;
            case UiAction.LobbyLeave:
                _session?.RequestLeaveCoopLobby();
                break;
            case UiAction.DispatchPickUnit:
                if (payload is null)
                {
                    _session?.Dispatch.CycleUnit();
                }
                else
                {
                    _session?.Dispatch.SelectUnit(payload);
                }

                break;
            case UiAction.DispatchPickIncident:
                if (payload is null)
                {
                    _session?.Dispatch.CycleIncident();
                }
                else
                {
                    _session?.Dispatch.SelectIncident(payload);
                }

                break;
            case UiAction.DispatchPickAction:
                _session?.Dispatch.SelectAction(payload);
                break;
            case UiAction.DispatchSend:
                SubmitDispatchSelection();
                break;
            case UiAction.IntakePickCard:
                if (payload is null)
                {
                    _session?.Intake.CycleCard();
                }
                else
                {
                    _session?.Intake.SelectCard(payload);
                }

                break;
            case UiAction.IntakePickAction:
                _session?.Intake.SelectAction(payload);
                break;
            case UiAction.IntakeSend:
                SubmitIntakeSelection();
                break;
            case UiAction.IntakeCycleFilter:
                _session?.Intake.CycleCategoryFilter();
                break;
            default:
                // VolumeSlider zyciem wymaga przeciagania, dlatego obsluga jest w petli wskaznika.
                break;
        }
    }

    /// <summary>
    /// odbudowa zbioru trafien z tych samych liczb UiScreenLayout, ktore rysuje pass Draw.
    /// Overlay jest dodawany na koncu, bo UiHitMap przy rownym dystansie wybiera element nowszy,
    /// a otwarty overlay musi wygrywac z ekranem pod spodem (docs/implementation/57).
    /// </summary>
    private void RebuildHitMap()
    {
        var targets = new List<UiTarget>();
        switch (_flow.State)
        {
            case MenuFlowState.Briefing:
                targets.Add(UiScreenLayout.BriefingStartCard());
                break;
            case MenuFlowState.ActiveShift:
                for (var index = 0; index < _flow.Slots.Count && index < RoleType.All.Count; index++)
                {
                    targets.Add(UiScreenLayout.RoleChip(index, RoleType.All[index]));
                }

                if (_session is not null && _hud.DispatchVisible)
                {
                    var rail = _session.Dispatch;
                    for (var index = 0; index < rail.UnitsInRail.Count && index < ShiftHudModel.DispatchRowLimit; index++)
                    {
                        targets.Add(UiScreenLayout.DispatchUnitRow(index, rail.UnitsInRail[index].UnitId));
                    }

                    for (var index = 0; index < rail.IncidentsInRail.Count && index < ShiftHudModel.DispatchRowLimit; index++)
                    {
                        targets.Add(UiScreenLayout.DispatchTargetRow(index, rail.IncidentsInRail[index].IncidentId));
                    }

                    var kinds = DispatchActions.Kinds;
                    for (var index = 0; index < kinds.Length; index++)
                    {
                        targets.Add(UiScreenLayout.DispatchActionCard(index, kinds[index].WireCode()));
                    }

                    targets.Add(UiScreenLayout.DispatchSendCard());
                }

                if (_session is not null && _hud.IntakeVisible)
                {
                    var intake = _session.Intake;
                    targets.Add(UiScreenLayout.IntakeFilterCard());
                    for (var index = 0; index < intake.CardsInRail.Count && index < UiScreenLayout.IntakeCardSlots; index++)
                    {
                        targets.Add(UiScreenLayout.IntakeCardRow(index, intake.CardsInRail[index].IncidentId));
                    }

                    targets.Add(UiScreenLayout.IntakeActionCard(IntakeActionKind.Escalate.WireCode()));
                    targets.Add(UiScreenLayout.IntakeSendCard());
                }


                break;
            case MenuFlowState.Report:
                targets.AddRange(ReportTargets());
                break;
            case MenuFlowState.QuickPlay:
                targets.Add(UiScreenLayout.QuickPlayStartCard());
                for (var index = 0; index < _flow.Slots.Count && index < RoleType.All.Count; index++)
                {
                    targets.Add(UiScreenLayout.RoleChip(index, RoleType.All[index]));
                }

                break;
            case MenuFlowState.CoopSelect:
                // Makieta ekranu glownego zostaje w tle, a nad nia zywe CTA lobby (docs/implementation/61).
                targets.AddRange(UiScreenLayout.HomeTargets());
                if (_flow.CoopLobby.HasLobby)
                {
                    targets.Add(UiScreenLayout.LobbyReadyCard());
                    if (_flow.CoopLobby.CanStart)
                    {
                        targets.Add(UiScreenLayout.LobbyStartCard());
                    }

                    targets.Add(UiScreenLayout.LobbyLeaveCard());
                }
                else
                {
                    targets.Add(UiScreenLayout.LobbyCreateCard());
                }

                break;
            default:
                // Kampania i QuickPlay rysuja makieta ekranu glownego, wiec trafienia sa te same.
                targets.AddRange(UiScreenLayout.HomeTargets());
                break;
        }

        if (_flow.Overlay == MenuOverlay.Settings)
        {
            targets.Add(UiScreenLayout.SettingsReducedMotionRow());
            targets.Add(UiScreenLayout.SettingsMuteChip());
            targets.Add(UiScreenLayout.SettingsVolumeTrack());
            targets.Add(UiScreenLayout.SettingsCloseCard());
        }
        else if (_flow.Overlay == MenuOverlay.Ftue)
        {
            targets.Add(UiScreenLayout.FtueNextCard());
            targets.Add(UiScreenLayout.FtueSkipCard());
        }
        else if (_flow.Overlay == MenuOverlay.Splash)
        {
            targets.Add(UiScreenLayout.SplashDismissTarget());
        }

        _hitMap.Rebuild(targets);
    }

    /// <summary>
    /// CTA raportu dostepne dla palca: uklad deklaruje trzy karty, a rundy decyduje ktore sa prawdziwe.
    /// </summary>
    private List<UiTarget> ReportTargets()
    {
        var report = _flow.ReportView;
        if (!report.IsReady)
        {
            return new List<UiTarget> { new("report-home", UiAction.ReportHome, 56f, UiScreenLayout.ReportCtaY, 968f, UiScreenLayout.ReportCtaHeight) };
        }

        var targets = new List<UiTarget>();
        foreach (var target in UiScreenLayout.ReportTargets())
        {
            if (report.Ctas.Contains(CtaFor(target.Action)))
            {
                targets.Add(target);
            }
        }

        return targets;
    }

    private static MissionCta CtaFor(UiAction action) =>
        action switch
        {
            UiAction.ReportRetry => MissionCta.Retry,
            UiAction.ReportNextMission => MissionCta.NextMission,
            _ => MissionCta.Home,
        };

    /// <summary>
    /// Potok wskaznika: znormalizowane zdarzenia Stride ida przez ViewportPointerMapper do przestrzeni
    /// projektowej, a UiHitMap wybiera cel. Cisniecie zaczyna przeciaganie suwaka, puszczenie konczy;
    /// czas przejscia blokuje trafienia, aby gest nie odpalil akcji dwa razy (docs/implementation/57).
    /// </summary>
    private void HandlePointerInput(Stride.Input.InputManager input)
    {
        _hitMap.IsBlocked = _router.IsAnimating;
        _hitMap.MinTapSize = _viewport.MinTouchTargetPx;
        RebuildHitMap();
        _pointerMapper.Configure(_bufferWidth, _bufferHeight, _router.CardScale, _router.ParallaxOffsetX, _router.SheetOffsetY);
        if (!_pointerMapper.IsConfigured)
        {
            return;
        }

        SyncVolumeSlider();
        foreach (var pointer in input.PointerEvents)
        {
            if (pointer.EventType == Stride.Input.PointerEventType.Released || pointer.EventType == Stride.Input.PointerEventType.Canceled)
            {
                if (_volumeSlider is { IsDragging: true })
                {
                    _volumeSlider.EndDrag();
                    ApplySliderVolume();
                }

                continue;
            }

            if (!_pointerMapper.TryMapToDesign(pointer.Position.X, pointer.Position.Y, out var designX, out var designY))
            {
                continue;
            }

            if (pointer.EventType == Stride.Input.PointerEventType.Moved)
            {
                if (pointer.IsDown && _volumeSlider is { IsDragging: true })
                {
                    _volumeSlider.DragTo(designX);
                    ApplySliderVolume();
                }

                continue;
            }

            if (pointer.EventType != Stride.Input.PointerEventType.Pressed)
            {
                continue;
            }

            if (_flow.State == MenuFlowState.ActiveShift && _mapRect is { } mapTap && designX >= mapTap.X && designX <= mapTap.X + mapTap.Width
                && designY >= mapTap.Y && designY <= mapTap.Y + mapTap.Height && _session?.RuntimeMap is { } tapMap)
            {
                var nx = mapTap.Width > 0f ? (designX - mapTap.X) / mapTap.Width : 0f;
                var ny = mapTap.Height > 0f ? (designY - mapTap.Y) / mapTap.Height : 0f;
                _selectedMapEntity = MapMarkerSelection.ResolveMarkerAt(tapMap.Markers, nx, ny)?.EntityId;
                continue;
            }

            var target = _hitMap.HitTest(designX, designY);
            if (target is null)
            {
                continue;
            }

            if (target.Action == UiAction.VolumeSlider && _volumeSlider is not null && _volumeSlider.ContainsX(designX))
            {
                _volumeSlider.BeginDrag(designX);
                ApplySliderVolume();
                continue;
            }

            Dispatch(target.Action, target.Payload);
        }
    }

    /// <summary>Suwak nie moze byc druga prawda o glosnosci: klawiatura i liveops przestawiaja wartosc.</summary>
    private void SyncVolumeSlider()
    {
        if (_volumeSlider is { IsDragging: false })
        {
            _volumeSlider.SetValue(_flow.AudioSettings.Volume);
        }
    }

    private void ApplySliderVolume()
    {
        if (_volumeSlider is null)
        {
            return;
        }

        var delta = _volumeSlider.Value - _flow.AudioSettings.Volume;
        if (System.Math.Abs(delta) <= 0.001)
        {
            return;
        }

        _flow.AdjustVolume(delta);
        PushAudioSettings();
    }

    private void DrawSplash()
    {
        var splash = _flow.SplashView;
        Fill(0f, 0f, ViewWidth, ViewHeight, ColNavy);
        Panel(56f, 360f, 16f, 360f, ColRed);
        Text(SplashScreenModel.Title, 96f, 372f, 760f, 180f, ColRed);
        Text(SplashScreenModel.Subtitle, 96f, 568f, 760f, 72f, ColWhite);
        Text(SplashScreenModel.Tagline, 96f, 656f, 860f, 40f, ColMuted);

        var cues = splash.Cues();
        for (var i = 0; i < cues.Count; i++)
        {
            var cueY = 780f + (i * 80f);
            Text(cues[i].Label, 96f, cueY, 220f, 44f, ColMuted);
            Text(cues[i].Value, 320f, cueY, 636f, 44f, ColCyan);
        }

        Panel(56f, 1480f, 968f, 140f, ColPanel);
        Panel(56f, 1480f, 12f, 140f, ColRed);
        Text(SplashScreenModel.CtaLabel, 96f, 1520f, 560f, 64f, ColWhite);
        Text("ENTER / DOTYK ABY KONTYNUOWAC", 96f, 1580f, 860f, 32f, ColMuted);
        Text("BUILD " + SplashScreenModel.BuildLabel, 56f, 1724f, 968f, 32f, ColMuted);
    }

    private void DrawOverlay()
    {
        if (_flow.Overlay == MenuOverlay.Splash)
        {
            DrawSplash();
            return;
        }

        Fill(0f, 0f, ViewWidth, ViewHeight, new Color4(0f, 0f, 0f, 0.55f));
        Panel(120f, 420f, 840f, 900f, ColPanel);
        if (_flow.Overlay == MenuOverlay.Ftue)
        {
            Text("SZKOLENIE", 160f, 460f, 760f, 48f, ColWhite);
            var ftueText = FtueStepSequence.TextAt(_flow.FtueStep);
            if (ftueText is not null)
            {
                Text(ftueText, 160f, 560f, 760f, 120f, ColMuted);
            }
            var ftueNext = UiScreenLayout.FtueNextCard();
            var ftueSkip = UiScreenLayout.FtueSkipCard();
            Panel(ftueNext.X, ftueNext.Y, ftueNext.W, ftueNext.H, ColPanelDim);
            Text("DALEJ", ftueNext.X + 24f, ftueNext.Y + 18f, 300f, 36f, ColWhite);
            Panel(ftueSkip.X, ftueSkip.Y, ftueSkip.W, ftueSkip.H, ColPanelDim);
            Text("POMIN", ftueSkip.X + 24f, ftueSkip.Y + 14f, 300f, 32f, ColMuted);
        }
        else
        {
            Text("USTAWIENIA", 160f, 460f, 760f, 48f, ColWhite);
            var motionRow = UiScreenLayout.SettingsReducedMotionRow();
            Panel(motionRow.X, motionRow.Y, motionRow.W, motionRow.H, ColPanelDim);
            Text("REDUKCJA RUCHU " + (_router.ReducedMotion ? "WL" : "WYL"), motionRow.X + 16f, motionRow.Y + 12f, 400f, 32f, _router.ReducedMotion ? ColGreen : ColMuted);
            Text("JEZYK: PL", 160f, 784f, 760f, 32f, ColMuted);
            var audio = _flow.AudioSettings;
            Text("GLOSNOSC " + audio.VolumePercent + "%  \u2022  " + audio.MuteLabel(), 160f, 616f, 760f, 32f, ColWhite);
            var muteChip = UiScreenLayout.SettingsMuteChip();
            var volumeTrack = UiScreenLayout.SettingsVolumeTrack();
            Panel(muteChip.X, muteChip.Y, muteChip.W, muteChip.H, ColPanelDim);
            Text(audio.MuteLabel(), muteChip.X + 16f, muteChip.Y + 12f, muteChip.W - 32f, 32f, audio.Muted ? ColRed : ColWhite);
            Panel(volumeTrack.X, volumeTrack.Y, volumeTrack.W, volumeTrack.H, ColPanelDim);
            if (_volumeSlider is not null)
            {
                var handleX = (float)_volumeSlider.HandleX;
                var handleHalf = (float)_volumeSlider.HandleHalfWidth;
                Panel(volumeTrack.X, volumeTrack.Y + 14f, handleX - volumeTrack.X, volumeTrack.H - 28f, ColCyan);
                Panel(handleX - handleHalf, volumeTrack.Y, handleHalf * 2f, volumeTrack.H, ColWhite);
            }
            Text("M WYCISZ  \u2022  LEWO I PRAWO GLOSNOSC  \u2022  DOTYK PRZECIAGA SUWAK", 160f, 744f, 760f, 28f, ColMuted);
            var closeCard = UiScreenLayout.SettingsCloseCard();
            Panel(closeCard.X, closeCard.Y, closeCard.W, closeCard.H, ColPanelDim);
            Text("ZAMKNIJ", closeCard.X + 24f, closeCard.Y + 18f, 400f, 36f, ColWhite);
        }
        if (_flow.StatusMessage is not null)
        {
            Text(_flow.StatusMessage, 120f, 1380f, 840f, 40f, ColOrange);
        }

        // Zywy lobby coop na ekranie CoopSelect: kod, roster, gotowosc i CTA startu
        // (docs/implementation/60_COOP_LOBBY_REAL.md, docs/implementation/61_LOBBY_READY_PRESENCE.md).
        if (_flow.State == MenuFlowState.CoopSelect)
        {
            var lobby = _flow.CoopLobby;
            if (lobby.HasLobby)
            {
                Panel(
                    UiScreenLayout.LobbyBannerX,
                    UiScreenLayout.LobbyBannerY,
                    UiScreenLayout.LobbyBannerWidth,
                    UiScreenLayout.LobbyBannerHeight,
                    ColPanelDim);
                Text(lobby.JoinCodeDisplay, UiScreenLayout.LobbyCodeX, UiScreenLayout.LobbyCodeY, 460f, 56f, ColCyan);
                Text(lobby.IsHost ? "HOST" : "GOSC", UiScreenLayout.LobbyBadgeX, UiScreenLayout.LobbyBadgeY, 240f, 36f, lobby.IsHost ? ColGreen : ColMuted);
                Text(
                    "GOTOWI " + lobby.ReadyCount + "/" + lobby.HumanCount,
                    UiScreenLayout.LobbyCodeX,
                    UiScreenLayout.LobbyReadyCounterY,
                    460f,
                    30f,
                    lobby.AllHumansReady ? ColGreen : ColOrange);
                for (var slotIndex = 0; slotIndex < lobby.Slots.Count && slotIndex < RoleType.All.Count; slotIndex++)
                {
                    var slot = lobby.Slots[slotIndex];
                    var stateColor = slot.State switch
                    {
                        SlotState.PlayerAssigned => ColCyan,
                        SlotState.ReconnectPending => ColOrange,
                        SlotState.BotAssigned => ColGreen,
                        _ => ColMuted,
                    };
                    var occupant = slot.State switch
                    {
                        SlotState.Open => "WOLNE",
                        SlotState.BotAssigned => (string.IsNullOrEmpty(slot.BotProfile) ? "BOT" : slot.BotProfile) + (lobby.BotFillEnabled ? string.Empty : " OFF"),
                        _ => slot.Occupant,
                    };
                    var slotX = UiScreenLayout.LobbySlotPositionX(slotIndex);
                    Text(occupant, slotX, UiScreenLayout.LobbySlotY, UiScreenLayout.LobbySlotWidth, UiScreenLayout.LobbySlotHeight, stateColor);
                    if (slot.State == SlotState.PlayerAssigned)
                    {
                        Text(
                            slot.IsReady ? "GOTOWY" : "CZEKA",
                            slotX,
                            UiScreenLayout.LobbySlotStatusY,
                            UiScreenLayout.LobbySlotWidth,
                            UiScreenLayout.LobbySlotStatusHeight,
                            slot.IsReady ? ColGreen : ColMuted);
                    }
                }

                var readyCard = UiScreenLayout.LobbyReadyCard();
                Panel(readyCard.X, readyCard.Y, readyCard.W, readyCard.H, lobby.SelfIsReady ? ColPanelDim : ColCyan);
                Text(
                    lobby.SelfIsReady ? "CZEKAJ" : "GOTOWY",
                    readyCard.X + 24f,
                    readyCard.Y + 12f,
                    readyCard.W - 48f,
                    28f,
                    lobby.SelfIsReady ? ColMuted : ColPanelDim);
                if (lobby.CanStart)
                {
                    var startCard = UiScreenLayout.LobbyStartCard();
                    Panel(startCard.X, startCard.Y, startCard.W, startCard.H, ColGreen);
                    Text("START", startCard.X + 24f, startCard.Y + 12f, startCard.W - 48f, 28f, ColPanelDim);
                }

                var leaveCard = UiScreenLayout.LobbyLeaveCard();
                Panel(leaveCard.X, leaveCard.Y, leaveCard.W, leaveCard.H, ColPanelDim);
                Text("WYJSC", leaveCard.X + 20f, leaveCard.Y + 12f, leaveCard.W - 40f, 28f, ColMuted);
                Text("C UTWORZ  G GOTOWY  S START HOST  L OPUSC", UiScreenLayout.LobbyCodeX, UiScreenLayout.LobbyKeyHintsY, 620f, 26f, ColMuted);
                if (_session is { IsCoopLobbyBusy: true })
                {
                    Text("SYNCHRONIZACJA", 760f, UiScreenLayout.LobbyKeyHintsY, 200f, 26f, ColOrange);
                }
            }
            else
            {
                // Bez lobby zostaje jedna karta: tap robi to samo co klawisz C (docs/implementation/57).
                var createCard = UiScreenLayout.LobbyCreateCard();
                Panel(createCard.X, createCard.Y, createCard.W, createCard.H, ColPanelDim);
                Text("UTWORZ LOBBY", createCard.X + 24f, createCard.Y + 26f, createCard.W - 120f, 36f, ColWhite);
                Text("C", createCard.X + createCard.W - 56f, createCard.Y + 26f, 40f, 36f, ColMuted);
            }
        }
    }

    /// <summary>
    /// Ciecie przy zmianie sceny: zwolnij ambient starej sceny, odpal efekt ciaglosci,
    /// podtrzymaj ambient nowej sceny. Kolejnosc ma znaczenie - vfx_coop_ready_glow jest
    /// jednoczesnie efektem CoopSelect -> RoleSelection i ambientem CoopSelect (docs/art/41, 30, 65).
    /// </summary>
    private void SyncContinuityEffects()
    {
        if (_lastVfxState == _flow.State)
        {
            return;
        }

        foreach (var cueId in SceneContinuityRules.AmbientCueIdsFor(_lastVfxState))
        {
            _vfx.ReleaseAmbient(cueId);
        }

        var continuityCue = SceneContinuityRules.ContinuityCueId(_lastVfxState, _flow.State);
        if (continuityCue is not null)
        {
            _vfx.Trigger(continuityCue);
        }

        foreach (var cueId in SceneContinuityRules.AmbientCueIdsFor(_flow.State))
        {
            _vfx.EnsureAmbient(cueId);
        }

        _lastVfxState = _flow.State;
    }

    /// <summary>
    /// Rysowanie zywych efektow: odcien, alfa i skad ida wprost z profilu, bez progow po stronie
    /// rendera (R1.6). Warstwa mapy jest przycieta do prawdziwego prostokata mapy z biezacej
    /// klatki, pozostale warstwy to pelny ekran. Docelowe sprite'y i VFX weida z asset packu
    /// Stride (docs/art/23) - ponizsze prostokaty to punkt integracji, nie finalna grafika.
    /// </summary>
    private void DrawVisualEffects()
    {
        Stride.Core.Mathematics.RectangleF? mapRect = _flow.State == MenuFlowState.ActiveShift ? _mapRect : null;
        foreach (var effect in _vfx.ActiveEffects)
        {
            if (effect.RendererOwnsMotion || effect.Alpha <= 0d)
            {
                // Przejscie sterowane przez SceneRouter rysuje DrawTransition, nie ta petli.
                continue;
            }

            var alpha = (float)System.Math.Clamp(effect.Alpha, 0d, 1d);
            var tint = effect.Profile.Layer switch
            {
                VfxLayer.Background => new Color4(0.10f, 0.28f, 0.42f, alpha),
                VfxLayer.Map => new Color4(0.18f, 0.34f, 0.50f, alpha),
                VfxLayer.Overlay => new Color4(0.86f, 0.16f, 0.18f, alpha),
                _ => new Color4(0.92f, 0.74f, 0.32f, alpha),
            };

            if (effect.Profile.Layer != VfxLayer.Map)
            {
                Fill(0f, 0f, ViewWidth, ViewHeight, tint);
                continue;
            }

            var rect = mapRect ?? new Stride.Core.Mathematics.RectangleF(0f, ViewHeight * 0.30f, ViewWidth, ViewHeight * 0.40f);
            var scale = (float)System.Math.Clamp(effect.Scale, 0.5d, 2d);
            Fill(rect.X, rect.Y + (float)effect.OffsetYPx, rect.Width, rect.Height * scale, tint);
        }
    }

    private void DrawTransition()
    {
        var alpha = _router.OverlayAlpha;
        if (alpha > 0f)
        {
            Fill(0f, 0f, ViewWidth, ViewHeight, new Color4(0.02f, 0.06f, 0.10f, alpha));
        }
        var wipe = _router.WipeProgress;
        if (wipe > 0f)
        {
            var w = ViewWidth * wipe;
            Fill(0f, 0f, w, ViewHeight, new Color4(0.02f, 0.06f, 0.10f, 0.92f));
            Fill(ViewWidth - w, 0f, w, ViewHeight, new Color4(0.02f, 0.06f, 0.10f, 0.92f));
        }
    }
}
