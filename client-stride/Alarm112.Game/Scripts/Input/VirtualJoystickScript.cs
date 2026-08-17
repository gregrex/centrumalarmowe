using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Input;
using Stride.UI;
using Stride.UI.Controls;

namespace Alarm112.Game.Scripts.Input;

/// <summary>
/// On-screen virtual joystick for Mobile.
/// Attach to a UIComponent entity. Set JoystickPanel and Thumb in the UI Page.
/// Implements IVirtualJoystick so PlatformInputManager can read it.
/// </summary>
[DataContract("VirtualJoystickScript")]
[ComponentCategory("112 - Input")]
public class VirtualJoystickScript : SyncScript, IVirtualJoystick
{
    [DataMember(10)] public string JoystickPanelName = "JoystickPanel";
    [DataMember(20)] public string ThumbName = "JoystickThumb";
    [DataMember(30)] public float MaxRadius = 80f;     // pixels in UI space

    public Vector2 Axis { get; private set; }

    private UIElement? _panel;
    private UIElement? _thumb;
    private Vector2 _origin;
    private int _trackingPointerId = -1;

    public override void Start()
    {
        var ui = Entity.Get<UIComponent>()?.Page?.RootElement;
        _panel = ui?.FindName(JoystickPanelName);
        _thumb = ui?.FindName(ThumbName);
    }

    public override void Update()
    {
        foreach (var ev in Input.PointerEvents)
        {
            var screenPos = new Vector2(
                ev.Position.X * GraphicsDevice.Presenter.BackBuffer.Width,
                ev.Position.Y * GraphicsDevice.Presenter.BackBuffer.Height);

            switch (ev.EventType)
            {
                case PointerEventType.Pressed when _trackingPointerId < 0:
                    if (IsInsidePanel(screenPos))
                    {
                        _trackingPointerId = ev.PointerId;
                        _origin = screenPos;
                    }
                    break;

                case PointerEventType.Moved when ev.PointerId == _trackingPointerId:
                    ApplyDelta(screenPos - _origin);
                    break;

                case PointerEventType.Released when ev.PointerId == _trackingPointerId:
                    _trackingPointerId = -1;
                    Axis = Vector2.Zero;
                    ResetThumb();
                    break;
            }
        }
    }

    private void ApplyDelta(Vector2 delta)
    {
        if (delta.Length() > MaxRadius)
            delta = Vector2.Normalize(delta) * MaxRadius;

        Axis = delta / MaxRadius;   // normalised -1..1

        if (_thumb != null)
        {
            _thumb.Margin = new Thickness(delta.X, delta.Y, 0, 0);
        }
    }

    private void ResetThumb()
    {
        if (_thumb != null) _thumb.Margin = Thickness.UniformCuboid(0);
    }

    private bool IsInsidePanel(Vector2 pos)
    {
        if (_panel == null) return false;
        // Left 40% of screen reserved for joystick
        return pos.X < GraphicsDevice.Presenter.BackBuffer.Width * 0.4f;
    }
}
