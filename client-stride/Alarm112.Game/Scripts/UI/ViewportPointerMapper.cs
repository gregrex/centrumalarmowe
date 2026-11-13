// Inverse of the HUD letterbox plus scene transition mapping, so a finger tap lands on the rect that
// was actually drawn (docs/ui/20_UI_HUD.md, docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md).
using System;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Turns Stride normalized pointer coordinates into design space. Kept engine free so the mapping can
/// be unit tested and so the renderer and the hit test can never drift apart: both read the same
/// ViewportScaleModel and the same transition offsets.
/// </summary>
public sealed class ViewportPointerMapper
{
    private const float PivotX = ViewportScaleModel.DesignWidth / 2f;
    private const float PivotY = ViewportScaleModel.DesignHeight / 2f;

    private readonly ViewportScaleModel _viewport;

    private int _bufferWidth;
    private int _bufferHeight;
    private float _transitionScale = 1f;
    private float _parallaxX;
    private float _sheetOffsetY;

    public ViewportPointerMapper(ViewportScaleModel viewport)
    {
        _viewport = viewport ?? throw new ArgumentNullException(nameof(viewport));
    }

    public bool IsConfigured => _bufferWidth > 0 && _bufferHeight > 0;

    public void Configure(int bufferWidth, int bufferHeight, float transitionScale, float parallaxX, float sheetOffsetY)
    {
        if (bufferWidth <= 0 || bufferHeight <= 0)
            return;

        _bufferWidth = bufferWidth;
        _bufferHeight = bufferHeight;
        _transitionScale = transitionScale > 0f ? transitionScale : 1f;
        _parallaxX = parallaxX;
        _sheetOffsetY = sheetOffsetY;
        _viewport.Compute(bufferWidth, bufferHeight);
    }

    /// <summary>Normalized pointer to design point; false for letterbox bars or a stale configuration.</summary>
    public bool TryMapToDesign(float normalizedX, float normalizedY, out float designX, out float designY)
    {
        designX = -1f;
        designY = -1f;
        if (!IsConfigured)
            return false;
        if (!float.IsFinite(normalizedX) || !float.IsFinite(normalizedY))
            return false;
        if (normalizedX < 0f || normalizedX > 1f || normalizedY < 0f || normalizedY > 1f)
            return false;

        var bufferX = normalizedX * _bufferWidth;
        var bufferY = normalizedY * _bufferHeight;
        var unitX = (bufferX - _viewport.OffsetX) / _viewport.Scale;
        var unitY = (bufferY - _viewport.OffsetY) / _viewport.Scale;
        if (unitX < 0f || unitX > ViewportScaleModel.DesignWidth || unitY < 0f || unitY > ViewportScaleModel.DesignHeight)
            return false;

        var mappedX = PivotX + (unitX - _parallaxX - PivotX) / _transitionScale;
        var mappedY = PivotY + (unitY - _sheetOffsetY - PivotY) / _transitionScale;
        if (mappedX < 0f || mappedX > ViewportScaleModel.DesignWidth || mappedY < 0f || mappedY > ViewportScaleModel.DesignHeight)
            return false;

        designX = mappedX;
        designY = mappedY;
        return true;
    }
}
