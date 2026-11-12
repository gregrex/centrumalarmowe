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
    private readonly ShiftHudModel _hud = new();
    private readonly BottomSheetModel _sheet = new();
    private bool _sheetSeeded;
    private bool _roundBound;
    private bool _feedAudioBound;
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
        _router.RequestNavigate(nameof(MenuFlowState.Home));
    }

    public override void Update(GameTime gameTime)
    {
        var elapsed = System.Math.Clamp((float)gameTime.Elapsed.TotalSeconds, 0f, 0.1f);
        var input = (Game as Stride.Engine.Game)?.Input;
        if (input is not null)
        {
            if (input.IsKeyPressed(Stride.Input.Keys.Enter) || input.IsKeyPressed(Stride.Input.Keys.Space))
            {
                _flow.Advance();
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.Escape))
            {
                _flow.GoHome();
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.O))
            {
                _flow.ToggleSettings();
            }
            else if (_flow.Overlay == MenuOverlay.Settings && input.IsKeyPressed(Stride.Input.Keys.M))
            {
                _flow.ToggleMute();
                PushAudioSettings();
            }
            else if (_flow.Overlay == MenuOverlay.Settings && input.IsKeyPressed(Stride.Input.Keys.Left))
            {
                _flow.AdjustVolume(-AudioSettingsModel.VolumeStep);
                PushAudioSettings();
            }
            else if (_flow.Overlay == MenuOverlay.Settings && input.IsKeyPressed(Stride.Input.Keys.Right))
            {
                _flow.AdjustVolume(AudioSettingsModel.VolumeStep);
                PushAudioSettings();
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.Down))
            {
                _flow.MoveSelection(1);
            }
            else if (input.IsKeyPressed(Stride.Input.Keys.Up))
            {
                _flow.MoveSelection(-1);
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.D))
            {
                _flow.Advance();
            }
            else if (_flow.State == MenuFlowState.ActiveShift && input.IsKeyPressed(Stride.Input.Keys.S))
            {
                _sheet.CycleState();
            }
            else if (_flow.State == MenuFlowState.Report && input.IsKeyPressed(Stride.Input.Keys.R))
            {
                if (!_flow.ChooseReportCta(MissionCta.Home))
                {
                    _flow.GoHome();
                }
            }
            else if (_flow.State == MenuFlowState.Report && input.IsKeyPressed(Stride.Input.Keys.P))
            {
                _flow.ChooseReportCta(MissionCta.Retry);
            }
            else if (_flow.State == MenuFlowState.Report && input.IsKeyPressed(Stride.Input.Keys.N))
            {
                _flow.ChooseReportCta(MissionCta.NextMission);
            }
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
            Fill(x - size / 2f, y - size / 2f, size, size, MarkerColor(marker, isIncident));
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
        Panel(0f, 0f, ViewWidth, 112f, ColTopBar);
        Text("112", 40f, 34f, 72f, 44f, ColRed);
        Text("CENTRUM ALARMOWE", 128f, 40f, 420f, 32f, ColMuted);

        Text("CENTRUM OPERACYJNE", 56f, 170f, 640f, 56f, ColWhite);
        Text("DYZUR TESTOWY", 56f, 244f, 520f, 40f, ColMuted);
        Text("JEDNO MIASTO - CZTERY ROLE", 56f, 296f, 640f, 32f, ColMuted);
        Text("SYSTEM GOTOWY", 760f, 190f, 264f, 36f, ColGreen);
        Text("BACKEND - TRYB OFFLINE", 700f, 240f, 324f, 28f, ColMuted);

        Panel(56f, 360f, 968f, 168f, ColPanel);
        Panel(56f, 360f, 12f, 168f, ColRed);
        Text("ROZPOCZNIJ DYZUR", 96f, 412f, 720f, 64f, ColWhite);

        Panel(56f, 560f, 472f, 140f, ColPanel);
        Text("CENTRUM", 96f, 596f, 384f, 44f, ColWhite);
        Text("ZGLOSZENIA NA ZYWO", 96f, 652f, 384f, 28f, ColMuted);
        Panel(552f, 560f, 472f, 140f, ColPanel);
        Text("COOP", 592f, 596f, 384f, 44f, ColWhite);
        Text("BOTY GOTOWE", 592f, 652f, 384f, 28f, ColMuted);

        Text("WIDZETY", 56f, 700f, 400f, 28f, ColMuted);
        for (var i = 0; i < _flow.Widgets.Count; i++)
        {
            var widget = _flow.Widgets[i];
            var y = 748f + i * 78f;
            var selected = i == _flow.SelectionIndex;
            Panel(56f, y, 968f, 64f, selected ? ColPanel : ColPanelDim);
            Panel(56f, y, 10f, 64f, widget.CriticalCta ? ColRed : ColBlue);
            Text(widget.Label, 88f, y + 10f, 900f, 44f, selected ? ColWhite : ColMuted);
        }

        Text("ENTER START  •  ESC MENU  •  O USTAWIENIA", 56f, 1660f, 968f, 36f, ColMuted);
    }

    private void DrawBriefing()
    {
        Panel(0f, 0f, ViewWidth, 112f, ColTopBar);
        Text("MISJA 01", 40f, 36f, 320f, 44f, ColWhite);
        Text(RoundReportModel.Title.ToUpperInvariant(), 700f, 40f, 340f, 32f, ColMuted);

        Panel(56f, 150f, 968f, 1400f, ColPanel);
        Text("WIECZOR - DWA ZGLOSZENIA", 96f, 210f, 888f, 56f, ColWhite);
        Text("Jeden dyspozytor oraz trzy", 96f, 300f, 888f, 40f, ColMuted);
        Text("role wspierane przez AI boty.", 96f, 356f, 888f, 40f, ColMuted);
        Panel(96f, 440f, 888f, 4f, ColMuted);
        Text("CEL: WYSLIJ POMOC", 96f, 480f, 888f, 56f, ColGreen);

        // TODO (docs/art/23): tile-art dzielnicy w tle briefingu = Game.Content.LoadScene + assety G1.
        // TODO (docs/ui/20): klikalna karta START MISJI wymaga inputu wskazownika (dzis: Enter).
        Panel(96f, 1330f, 888f, 160f, ColPanelDim);
        Text("START MISJI", 140f, 1380f, 600f, 64f, ColWhite);

        Text("ESC - MENU GLOWNE", 56f, 1620f, 968f, 36f, ColMuted);
    }

    private void DrawActiveShift()
    {
        var topHeight = System.Math.Clamp(ViewHeight * 0.09f, 62f, 88f);
        var sideWidth = System.Math.Clamp(ViewWidth * 0.20f, 220f, 330f);
        var rightWidth = System.Math.Clamp(ViewWidth * 0.22f, 240f, 350f);
        var bottomHeight = System.Math.Clamp(ViewHeight * 0.15f, 114f, 156f);
        var gap = 14f;
        var railTop = topHeight + 4f;
        var railBottom = ViewHeight - bottomHeight - 4f;

        Panel(0f, 0f, ViewWidth, topHeight, ColTopBar);
        Text("112", 32f, 12f, 64f, topHeight - 24f, ColRed);
        Text("CENTRUM ALARMOWE / DYZUR AKTYWNY", 110f, 16f, 640f, 26f, ColWhite);
        Text("MIASTO NOWOGROD  •  09:42  •  SIEC STABILNA" + _hud.ConnectionText, 110f, 48f, 700f, 22f, ColMuted);
        Text(_hud.IncidentCounterText, ViewWidth - 340f, 16f, 300f, 26f, ColRed);
        Text("03 JEDNOSTKI  \u2022  AI ONLINE  \u2022  " + _hud.CityPressureText, ViewWidth - 380f, 48f, 340f, 22f, PressureAccent(_hud.CityPressureBand));
        Panel(0f, topHeight, ViewWidth, 4f, ColRed);

        Panel(0f, railTop, sideWidth, railBottom - railTop, ColPanelDim);
        Text("KOLEJKA ZGLOSZEN", 24f, railTop + 16f, sideWidth - 48f, 30f, ColWhite);
        Text("03 AKTYWNE", 24f, railTop + 52f, sideWidth - 48f, 24f, ColMuted);
        Text(_hud.SlaText, 24f, railTop + 84f, sideWidth - 48f, 22f, _hud.SlaOverdue ? ColRed : ColOrange);

        var callY = railTop + 110f;
        Panel(16f, callY, sideWidth - 32f, 150f, ColPanel);
        Panel(16f, callY, 8f, 150f, ColRed);
        Text("UL. RZECZNA WYPAD. DROGOWY", 36f, callY + 16f, sideWidth - 64f, 60f, ColRed);
        Text("PRIORYTET 1", 36f, callY + 96f, sideWidth - 64f, 32f, ColMuted);

        callY = railTop + 272f;
        Panel(16f, callY, sideWidth - 32f, 150f, ColPanel);
        Panel(16f, callY, 8f, 150f, ColOrange);
        Text("OS. POLNOC ZADYMIENIE", 36f, callY + 16f, sideWidth - 64f, 60f, ColOrange);
        Text("PRIORYTET 2", 36f, callY + 96f, sideWidth - 64f, 32f, ColMuted);

        callY = railTop + 434f;
        Panel(16f, callY, sideWidth - 32f, 150f, ColPanel);
        Panel(16f, callY, 8f, 150f, ColBlue);
        Text("PARK MIEJSKI POMOC PATROLU", 36f, callY + 16f, sideWidth - 64f, 60f, ColBlue);
        Text("PRIORYTET 3", 36f, callY + 96f, sideWidth - 64f, 32f, ColMuted);

        Text("WYBIERZ ZGLOSZENIE", 24f, railBottom - 40f, sideWidth - 48f, 26f, ColMuted);

        var rx = ViewWidth - rightWidth;
        Panel(rx, railTop, rightWidth, railBottom - railTop, ColPanelDim);
        Text("JEDNOSTKI", rx + 24f, railTop + 16f, rightWidth - 48f, 30f, ColWhite);
        Text("3 W DRODZE", rx + 24f, railTop + 52f, rightWidth - 48f, 24f, ColMuted);

        var unitY = railTop + 110f;
        Panel(rx + 16f, unitY, rightWidth - 32f, 128f, ColPanel);
        Panel(rx + 16f, unitY, 6f, 128f, ColCyan);
        Text("M ZRM-02", rx + 32f, unitY + 16f, rightWidth - 64f, 36f, ColWhite);
        Text("MEDYCZNA 1 MIN", rx + 32f, unitY + 72f, rightWidth - 64f, 28f, ColMuted);

        unitY = railTop + 250f;
        Panel(rx + 16f, unitY, rightWidth - 32f, 128f, ColPanel);
        Panel(rx + 16f, unitY, 6f, 128f, ColOrange);
        Text("S JRG-1", rx + 32f, unitY + 16f, rightWidth - 64f, 36f, ColWhite);
        Text("STRAZ 2 MIN", rx + 32f, unitY + 72f, rightWidth - 64f, 28f, ColMuted);

        unitY = railTop + 390f;
        Panel(rx + 16f, unitY, rightWidth - 32f, 128f, ColPanel);
        Panel(rx + 16f, unitY, 6f, 128f, ColBlue);
        Text("P PATROL-4", rx + 32f, unitY + 16f, rightWidth - 64f, 36f, ColWhite);
        Text("POLICJA 3 MIN", rx + 32f, unitY + 72f, rightWidth - 64f, 28f, ColMuted);

        unitY = railTop + 530f;
        Panel(rx + 16f, unitY, rightWidth - 32f, 128f, ColPanel);
        Panel(rx + 16f, unitY, 6f, 128f, ColGreen);
        Text("B BOT-OPS", rx + 32f, unitY + 16f, rightWidth - 64f, 36f, ColWhite);
        Text("WSPARCIE AI GOTOWY", rx + 32f, unitY + 72f, rightWidth - 64f, 28f, ColMuted);

        var mapX = sideWidth + gap;
        var mapW = ViewWidth - sideWidth - rightWidth - 2f * gap;
        // Piny i trasy ida z prezentacji mapy runtime (CityMapDto + PlayableRuntimeMapDto).
        // Zapamietaj geometrie mapy: dzieki temu efekt warstwy mapy nie ma drugiej prawdy o ukladzie.
        _mapRect = new Stride.Core.Mathematics.RectangleF(mapX, railTop, mapW, railBottom - railTop);
        Panel(mapX, railTop, mapW, railBottom - railTop, ColMap);
        DrawRuntimeMap(mapX, railTop, mapW, railBottom - railTop);
        // TODO (docs/art/23): mapa = Game.Content.LoadScene + atlas drug; G3 = RouteToMapRenderer.
        if (_flow.BotFillActive)
        {
            Text("Gracz rozlaczyl sie - bot przejmuje jego role.", mapX + 8f, railBottom - 44f, mapW - 16f, 28f, ColOrange);
        }

        var sheetY = railBottom - _sheet.Height;
        Panel(0f, sheetY, ViewWidth, _sheet.Height, ColPanel);
        Text(_sheet.IsDetailsVisible ? _sheet.Details : _sheet.Title, 24f, sheetY + 16f, ViewWidth - 48f, 40f, ColWhite);
        var bottomY = ViewHeight - bottomHeight;
        Panel(0f, bottomY, ViewWidth, bottomHeight, ColTopBar);
        var chipW = (ViewWidth - 5f * 24f) / 4f;
        for (var i = 0; i < _flow.Slots.Count && i < 4; i++)
        {
            var slot = _flow.Slots[i];
            var x = 24f + i * (chipW + 24f);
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
            Panel(x, bottomY + 24f, chipW, 84f, ColPanel);
            Panel(x, bottomY + 24f, 8f, 84f, chipColor);
            Text(slot.RoleType, x + 12f, bottomY + 36f, chipW - 24f, 32f, ColWhite);
            Text(slot.State.ToString(), x + 12f, bottomY + 72f, chipW - 24f, 24f, ColMuted);
        }

        Text("O USTAWIENIA  •  F11 EKRAN", 24f, bottomY + 116f, ViewWidth - 48f, 26f, ColMuted);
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

        Panel(56f, 1360f, 968f, 160f, ColPanelDim);
        Text(ready ? string.Join("   \u2022   ", report.CtaLabels) : "ZAKONCZ I WROC", 140f, 1410f, 800f, 64f, ColWhite);
        Text("ESC — MENU GLOWNE", 56f, 1600f, 968f, 32f, ColMuted);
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
                return;
            }
        }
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

    private void PushAudioSettings()
    {
        _audio.SetMasterGain((float)_flow.AudioSettings.EffectiveGain);
        _settings.Save(_flow.AudioSettings.Snapshot());
    }

    private void DrawOverlay()
    {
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
            Text("ENTER — DALEJ  •  ESC — POMIN", 160f, 1240f, 760f, 32f, ColMuted);
        }
        else
        {
            Text("USTAWIENIA", 160f, 460f, 760f, 48f, ColWhite);
            Text("REDUKCJA RUCHU", 160f, 560f, 760f, 40f, ColMuted);
            Text("JEZYK: PL", 160f, 620f, 760f, 40f, ColMuted);
            var audio = _flow.AudioSettings;
            Text("GLOSNOSC " + audio.VolumePercent + "%  •  " + audio.MuteLabel(), 160f, 680f, 760f, 40f, ColWhite);
            Text("M WYCISZ  •  LEWO I PRAWO GLOSNOSC", 160f, 740f, 760f, 32f, ColMuted);
            Text("O — ZAMKNAC", 160f, 1240f, 760f, 32f, ColMuted);
        }
        if (_flow.StatusMessage is not null)
        {
            Text(_flow.StatusMessage, 120f, 1380f, 840f, 40f, ColOrange);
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
