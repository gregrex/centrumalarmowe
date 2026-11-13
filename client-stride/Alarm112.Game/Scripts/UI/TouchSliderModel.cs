// Volume slider drag logic for the settings overlay, kept engine free so the drag rules are testable
// (docs/ui/20_UI_HUD.md, docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md).
using System;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Horizontal volume track with a draggable handle. A press on the handle keeps the current level so a
/// finger never jumps the mix, a press on the empty track snaps to that position, and jitter below the
/// drag threshold is ignored so a tap can stay a tap.
/// </summary>
public sealed class TouchSliderModel
{
    /// <summary>Design pixels a pointer must travel before a press becomes a drag.</summary>
    public const double DragThresholdPx = 8.0;

    private const double MinHandleHalfWidth = 24.0;

    private readonly double _trackX;
    private readonly double _trackWidth;
    private readonly double _step;
    private readonly double _minTapSize;

    private double _value;
    private bool _grabbedHandle;
    private double _grabAnchorX;
    private double _grabOffsetX;

    public TouchSliderModel(
        double trackX,
        double trackWidth,
        double step = AudioSettingsModel.VolumeStep,
        double minTapSize = UiHitMap.DefaultMinTapSize)
    {
        if (trackWidth <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(trackWidth));

        _trackX = trackX;
        _trackWidth = trackWidth;
        _step = step > 0.0 ? step : AudioSettingsModel.VolumeStep;
        _minTapSize = minTapSize > 0.0 ? minTapSize : UiHitMap.DefaultMinTapSize;
        _value = 1.0;
    }

    public double TrackX => _trackX;

    public double TrackWidth => _trackWidth;

    public double Value => _value;

    public bool IsDragging { get; private set; }

    public double HandleX => _trackX + _value * _trackWidth;

    public double HandleHalfWidth => Math.Max(MinHandleHalfWidth, _minTapSize / 2.0);

    public void SetValue(double raw) => _value = Snap(raw);

    public void BeginDrag(double pointerX)
    {
        IsDragging = true;
        _grabAnchorX = pointerX;
        _grabbedHandle = IsPointerOnHandle(pointerX);
        _grabOffsetX = HandleX - pointerX;
        if (!_grabbedHandle)
            _value = Snap(ValueAt(pointerX));
    }

    public void DragTo(double pointerX)
    {
        if (!IsDragging)
            return;

        if (_grabbedHandle && Math.Abs(pointerX - _grabAnchorX) < DragThresholdPx)
            return;

        _grabAnchorX = pointerX;
        _value = Snap(ValueAt(_grabbedHandle ? pointerX + _grabOffsetX : pointerX));
    }

    public void EndDrag()
    {
        IsDragging = false;
        _grabbedHandle = false;
    }

    public bool ContainsX(double pointerX) =>
        pointerX >= _trackX - _minTapSize / 2.0 && pointerX <= _trackX + _trackWidth + _minTapSize / 2.0;

    public bool IsPointerOnHandle(double pointerX) => Math.Abs(pointerX - HandleX) <= HandleHalfWidth;

    private double ValueAt(double pointerX) => (pointerX - _trackX) / _trackWidth;

    private double Snap(double raw)
    {
        if (!double.IsFinite(raw))
            return _value;

        var clamped = Math.Clamp(raw, 0.0, 1.0);
        var stepped = Math.Round(clamped / _step, MidpointRounding.AwayFromZero) * _step;
        return Math.Clamp(Math.Round(stepped, 3, MidpointRounding.AwayFromZero), 0.0, 1.0);
    }
}
