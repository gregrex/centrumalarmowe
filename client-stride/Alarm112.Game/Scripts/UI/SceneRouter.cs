using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Transition styles from docs/art/26_UI_ANIMATIONS_TRANSITIONS_VFX.md and docs/ui/21_MENU_WIDGETS_CARDS_AND_TRANSITIONS.md.
/// </summary>
public enum TransitionStyle
{
    None,
    OverlayFade,
    CardExpand,
    BottomSheetSlide,
    ParallaxShift,
    RouteToSessionWipe,
    QuickPlayFlash
}

/// <summary>
/// Half of a scene transition: leaving the old scene, then entering the new one.
/// </summary>
public enum TransitionPhase
{
    None,
    FadeOut,
    FadeIn
}

/// <summary>
/// Code-native scene registry and transition driver. Plain state machine (not a Stride Script) so it
/// can be driven from the render system, from a Stride UI page or from unit tests.
///
/// Integration points: Game.Content.LoadScene(SceneId) swaps the authored Stride scene (docs/art/23),
/// and Stride.UI Page + TextBlock/Button (docs/ui/20_MAIN_MENU_META_PROGRESS_AND_SCENE_FLOW.md) replace
/// the primitive shapes drawn by Alarm112.Windows/StrideHudRenderSystem.cs.
/// </summary>
public sealed class SceneRouter
{
    /// docs/ui/21: menu transitions must stay at or below 250 ms.
    public const float MaxTransitionSeconds = 0.25f;

    public readonly record struct RegisteredScene(string Key, string SceneId, TransitionStyle Style);

    private readonly Dictionary<string, RegisteredScene> _scenes = new(System.StringComparer.OrdinalIgnoreCase);

    public SceneRouter()
    {
        DurationSeconds = MaxTransitionSeconds;
    }

    public IReadOnlyDictionary<string, RegisteredScene> Scenes => _scenes;
    public string? ActiveKey { get; private set; }
    public string? PendingKey { get; private set; }
    public TransitionPhase Phase { get; private set; } = TransitionPhase.None;
    public TransitionStyle ActiveStyle { get; private set; } = TransitionStyle.None;

    /// <summary>0..1 progress inside the current phase.</summary>
    public float Progress { get; private set; }

    public float DurationSeconds { get; set; }

    /// <summary>Accessibility: docs/ui/21 asks for light effects when reduced motion is on.</summary>
    public bool ReducedMotion { get; set; }

    public bool IsAnimating => Phase != TransitionPhase.None;

    public bool HasScene(string key) => _scenes.ContainsKey(key);

    /// <summary>Empty scene id means code-native drawing, no Content.LoadScene call yet.</summary>
    public bool RequiresAuthoredScene(string key) => _scenes.TryGetValue(key, out var scene) && !string.IsNullOrWhiteSpace(scene.SceneId);

    public void Register(string key, string sceneId, TransitionStyle style) =>
        _scenes[key] = new RegisteredScene(key, sceneId, style);

    /// <summary>
    /// Requests a scene change. Returns false when already there. While animating, the request
    /// queues into PendingKey and is committed when the current transition finishes.
    /// </summary>
    public bool RequestNavigate(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || !_scenes.ContainsKey(key))
            return false;

        if (ActiveKey is null)
        {
            ActiveKey = key;
            return true;
        }

        if (ActiveKey == key)
            return false;

        if (IsAnimating)
        {
            PendingKey = key;
            return true;
        }

        PendingKey = key;
        ActiveStyle = ReducedMotion ? TransitionStyle.OverlayFade : _scenes[key].Style;
        if (ActiveStyle == TransitionStyle.None)
        {
            CommitPending();
            return true;
        }

        Phase = TransitionPhase.FadeOut;
        Progress = 0f;
        return true;
    }

    public void Update(float elapsedSeconds)
    {
        if (!IsAnimating)
            return;

        Progress += elapsedSeconds / System.Math.Max(0.01f, DurationSeconds);
        if (Progress < 1f)
            return;

        if (Phase == TransitionPhase.FadeOut)
        {
            CommitPending();
            Phase = TransitionPhase.FadeIn;
            Progress = 0f;
            return;
        }

        Phase = TransitionPhase.None;
        ActiveStyle = TransitionStyle.None;
        Progress = 0f;
    }

    private void CommitPending()
    {
        if (PendingKey is null)
        {
            Phase = TransitionPhase.None;
            return;
        }

        ActiveKey = PendingKey;
        PendingKey = null;
    }

    // --- Values consumed by the renderer (docs/art/26_UI_ANIMATIONS_TRANSITIONS_VFX.md) ---

    public float OverlayAlpha
    {
        get
        {
            if (!IsAnimating)
                return 0f;

            var t = System.Math.Clamp(Progress, 0f, 1f);
            var ramp = Phase == TransitionPhase.FadeOut ? t : 1f - t;
            return ActiveStyle switch
            {
                TransitionStyle.OverlayFade => 0.85f * ramp,
                TransitionStyle.QuickPlayFlash => 0.95f * ramp,
                TransitionStyle.RouteToSessionWipe => 0.65f * ramp,
                _ => 0.35f * ramp
            };
        }
    }

    public float WipeProgress => IsAnimating && ActiveStyle == TransitionStyle.RouteToSessionWipe
        ? System.Math.Clamp(Phase == TransitionPhase.FadeOut ? Progress : 1f - Progress, 0f, 1f)
        : 0f;

    public float CardScale
    {
        get
        {
            if (!IsAnimating || ActiveStyle != TransitionStyle.CardExpand)
                return 1f;

            var t = System.Math.Clamp(Progress, 0f, 1f);
            return Phase == TransitionPhase.FadeOut ? 1f + 0.10f * t : 1.10f - 0.10f * t;
        }
    }

    public float SheetOffsetY
    {
        get
        {
            if (!IsAnimating || ActiveStyle != TransitionStyle.BottomSheetSlide)
                return 0f;

            var t = System.Math.Clamp(Progress, 0f, 1f);
            return Phase == TransitionPhase.FadeOut ? 120f * t : 120f * (1f - t);
        }
    }

    public float ParallaxOffsetX
    {
        get
        {
            if (!IsAnimating || ActiveStyle != TransitionStyle.ParallaxShift)
                return 0f;

            var t = System.Math.Clamp(Progress, 0f, 1f);
            return Phase == TransitionPhase.FadeOut ? -48f * t : -48f * (1f - t);
        }
    }
}
