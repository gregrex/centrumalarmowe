// Pointer dispatch vocabulary and hit test for the portrait menu (docs/implementation/57).
//
// One action enum is shared by keyboard and pointer, so a tap and a key cannot drift apart, and
// the hit test enforces the minimum finger target from ViewportScaleModel (docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md).
//
// Engine-free on purpose: Alarm112.Game.UI.Tests compiles this without Stride.
using System;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Every menu intent in one enum: keyboard branches and pointer taps map here.</summary>
public enum UiAction
{
    Advance,
    GoHome,
    ToggleSettings,
    ToggleMute,
    ToggleReducedMotion,
    VolumeDown,
    VolumeUp,
    MoveSelectionUp,
    MoveSelectionDown,
    SelectWidget,
    PickRole,
    ReportHome,
    ReportRetry,
    ReportNextMission,
    VolumeSlider,
    LobbyCreate,
    LobbyReady,
    LobbyStart,
    LobbyLeave,
    DispatchPickUnit,
    DispatchPickIncident,
    DispatchPickAction,
    DispatchSend,
    IntakePickCard,
    IntakePickAction,
    IntakeSend,
    IntakeCycleFilter,
}

/// <summary>A tappable rect in design space plus the action and payload it fires.</summary>
public sealed record UiTarget(string Id, UiAction Action, float X, float Y, float W, float H, string? Payload = null);

/// <summary>
/// Point to target hit test. Targets are rebuilt per screen by the renderer, so a tap can never
/// reach an element that is not drawn, and the last drawn target wins because overlays sit on top.
/// Rects smaller than the finger minimum are grown around their centre instead of being dropped,
/// which keeps thin text rows tappable on a phone (docs/ui/51).
/// </summary>
public sealed class UiHitMap
{
    private readonly List<UiTarget> _targets = new();

    public IReadOnlyList<UiTarget> Targets => _targets;

    /// <summary>Design-space finger minimum used when the renderer has no dpi reading.</summary>
    public const float DefaultMinTapSize = 96f;

    public UiHitMap(float minTapSize = DefaultMinTapSize)
    {
        MinTapSize = minTapSize > 0f ? minTapSize : DefaultMinTapSize;
    }


    /// <summary>True while a scene transition runs; taps are ignored so a swipe cannot skip two screens.</summary>
    public bool IsBlocked { get; set; }

    /// <summary>Minimum finger target in design pixels; comes from the viewport model, not from the renderer.</summary>
    public float MinTapSize { get; set; }

    public void Rebuild(IEnumerable<UiTarget> targets)
    {
        _targets.Clear();
        foreach (var target in targets)
        {
            if (target is null || target.W <= 0f || target.H <= 0f)
                continue;
            _targets.Add(target);
        }
    }

    public void Clear() => _targets.Clear();

    /// <summary>
    /// Design space point to the target it should fire. A point inside a drawn rect always wins over a
    /// point that only reaches the grown finger band, and among grown bands the nearest rect wins. That
    /// keeps overlays on top while two thin rows never fight over the same pixels.
    /// </summary>
    public UiTarget? HitTest(float designX, float designY)
    {
        if (IsBlocked)
            return null;

        UiTarget? best = null;
        var bestDistance = float.MaxValue;
        for (var index = _targets.Count - 1; index >= 0; index--)
        {
            var target = _targets[index];
            if (!Covers(target, designX, designY))
                continue;

            var distance = GapDistance(target, designX, designY);
            if (distance < bestDistance)
            {
                best = target;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Distance from the point to the raw rect; zero when the point lands inside it.</summary>
    private static float GapDistance(UiTarget target, float designX, float designY)
    {
        var horizontal = MathF.Max(MathF.Max(target.X - designX, 0f), designX - (target.X + target.W));
        var vertical = MathF.Max(MathF.Max(target.Y - designY, 0f), designY - (target.Y + target.H));
        return MathF.Sqrt(horizontal * horizontal + vertical * vertical);
    }

    private bool Covers(UiTarget target, float designX, float designY)
    {
        var (left, top, right, bottom) = ExpandedBounds(target);
        return designX >= left && designX <= right && designY >= top && designY <= bottom;
    }

    /// <summary>Rect grown to the finger minimum around its own centre.</summary>
    public (float Left, float Top, float Right, float Bottom) ExpandedBounds(UiTarget target)
    {
        var width = MathF.Max(target.W, MinTapSize);
        var height = MathF.Max(target.H, MinTapSize);
        var centreX = target.X + target.W / 2f;
        var centreY = target.Y + target.H / 2f;
        return (centreX - width / 2f, centreY - height / 2f, centreX + width / 2f, centreY + height / 2f);
    }
}
