using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.UI;
using Stride.UI.Controls;
using Stride.UI.Panels;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Scales the UI root element to maintain a fixed "design resolution"
/// across all screen sizes and densities — from 4K desktop to 360p phones.
///
/// Design resolution: 1080 × 1800 (portrait mobile).
/// On landscape / PC: letterboxed with centred content.
///
/// Attach to any entity with a UIComponent. Call from Start() of each screen.
/// </summary>
[DataContract("UIScaleManager")]
[ComponentCategory("112 - UI")]
public class UIScaleManager : SyncScript
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [DataMember(10)] public float DesignWidth = 1080f;
    [DataMember(20)] public float DesignHeight = 1800f;
    [DataMember(30)] public bool MaintainAspect = true;
    [DataMember(40)] public bool CentreOnLandscape = true;

    // Minimum touch target size in design-space pixels (WCAG / Google HIG guidance)
    [DataMember(50)] public float MinTouchTargetPx = 96f;

    // ── Private ───────────────────────────────────────────────────────────────
    private UIComponent? _ui;
    private int _lastW, _lastH;

    public override void Start()
    {
        _ui = Entity.Get<UIComponent>();
        Apply();
    }

    public override void Update()
    {
        // Reapply only when resolution changes (resize on PC, orientation flip on mobile)
        int w = GraphicsDevice.Presenter.BackBuffer.Width;
        int h = GraphicsDevice.Presenter.BackBuffer.Height;
        if (w != _lastW || h != _lastH)
        {
            _lastW = w; _lastH = h;
            Apply();
        }
    }

    // ── Core scaling logic ────────────────────────────────────────────────────

    private void Apply()
    {
        if (_ui?.Page?.RootElement == null) return;

        float screenW = GraphicsDevice.Presenter.BackBuffer.Width;
        float screenH = GraphicsDevice.Presenter.BackBuffer.Height;

        // Virtual resolution: Stride UI uses "virtual pixels" via Resolution property
        _ui.Resolution = new Vector3(DesignWidth, DesignHeight, 1000f);
        _ui.ResolutionStretch = ResolutionStretch.FixedWidthAdaptableHeight;

        if (!MaintainAspect)
        {
            _ui.ResolutionStretch = ResolutionStretch.FixedWidthFixedHeight;
            return;
        }

        // Scale-to-fit with letterbox/pillarbox - math lives in ViewportScaleModel
        var scaleModel = new ViewportScaleModel { MinTouchTargetPx = MinTouchTargetPx };
        scaleModel.Compute((int)screenW, (int)screenH);
        float scale = scaleModel.Scale;
        float virtualW = screenW / scale;
        float virtualH = screenH / scale;

        _ui.Resolution = new Vector3(virtualW, virtualH, 1000f);
        _ui.ResolutionStretch = ResolutionStretch.FixedWidthAdaptableHeight;

        if (CentreOnLandscape && virtualW > DesignWidth)
        {
            // Centre the design canvas horizontally on wide screens
            float padH = (virtualW - DesignWidth) / 2f;
            _ui.Page.RootElement.Margin = new Thickness(padH, 0, padH, 0);
        }

        Log.Debug($"UIScale: screen={screenW}×{screenH} → virtual={virtualW:F0}×{virtualH:F0} scale={scale:F3}");
    }

    // ── Utility: DPI-aware minimum tap size ──────────────────────────────────

    /// <summary>
    /// Returns the minimum button size in design pixels for the current screen DPI.
    /// Use when setting button Width/Height procedurally.
    /// </summary>
    public float GetMinTapSize()
    {
        return new ViewportScaleModel { MinTouchTargetPx = MinTouchTargetPx }.GetMinTapSize(GetScreenDpi());
    }

    private static float GetScreenDpi()
    {
#if STRIDE_PLATFORM_ANDROID || STRIDE_PLATFORM_IOS
        // On mobile, Stride exposes DPI via platform services
        return 320f; // safe high-DPI fallback; replace with platform service call
#else
        return 96f;  // standard desktop DPI
#endif
    }
}
