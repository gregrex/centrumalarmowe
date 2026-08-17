using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Graphics;
using Stride.Input;

namespace Alarm112.Game.Scripts.Input;

/// <summary>
/// Cross-platform input abstraction.
/// PC/Web: WASD + mouse / arrow keys.
/// Mobile: virtual joystick via touch.
/// Attach to the Player entity. Wire VirtualJoystickEntity in editor.
/// </summary>
[DataContract("PlatformInputManager")]
[ComponentCategory("112 - Input")]
public class PlatformInputManager : SyncScript
{
    // ── Inspector-editable ───────────────────────────────────────────────────
    [DataMember(10)] public float MoveSpeed = 500f;
    [DataMember(20)] public float TouchDeadZone = 0.08f;

    /// <summary>Entity containing the VirtualJoystickScript (only used on Mobile).</summary>
    [DataMember(30)] public Entity? VirtualJoystickEntity;

    // ── Public state (read by other scripts) ─────────────────────────────────
    public Vector2 MoveInput { get; private set; }
    public bool ActionTapped { get; private set; }          // primary action (select / confirm)
    public bool SecondaryTapped { get; private set; }       // secondary (cancel / back)
    public Vector2 PointerWorldPosition { get; private set; }

    // ── Private ──────────────────────────────────────────────────────────────
    private IVirtualJoystick? _joystick;
    private bool _isMobilePlatform;
    private CameraComponent? _mainCamera;

    public override void Start()
    {
        _isMobilePlatform = DetectMobilePlatform();
        _mainCamera = SceneSystem.SceneInstance.RootScene
            .Entities.FirstOrDefault(e => e.Get<CameraComponent>() != null)
            ?.Get<CameraComponent>();

        if (_isMobilePlatform && VirtualJoystickEntity != null)
            _joystick = VirtualJoystickEntity.Get<VirtualJoystickScript>();
    }

    public override void Update()
    {
        ActionTapped = false;
        SecondaryTapped = false;

        if (_isMobilePlatform)
            UpdateMobile();
        else
            UpdateDesktop();
    }

    // ── Desktop (PC / Web) ───────────────────────────────────────────────────

    private void UpdateDesktop()
    {
        var move = Vector2.Zero;

        if (Input.IsKeyDown(Keys.W) || Input.IsKeyDown(Keys.Up)) move.Y += 1;
        if (Input.IsKeyDown(Keys.S) || Input.IsKeyDown(Keys.Down)) move.Y -= 1;
        if (Input.IsKeyDown(Keys.A) || Input.IsKeyDown(Keys.Left)) move.X -= 1;
        if (Input.IsKeyDown(Keys.D) || Input.IsKeyDown(Keys.Right)) move.X += 1;

        if (move.LengthSquared() > 0)
            Vector2.Normalize(ref move, out move);

        MoveInput = move;

        // Primary: left mouse or Enter
        ActionTapped = Input.IsMouseButtonPressed(MouseButton.Left)
                    || Input.IsKeyPressed(Keys.Enter)
                    || Input.IsKeyPressed(Keys.Space);

        // Secondary: right mouse or Escape
        SecondaryTapped = Input.IsMouseButtonPressed(MouseButton.Right)
                       || Input.IsKeyPressed(Keys.Escape);

        // World-space pointer
        if (_mainCamera != null && Input.HasMouse)
            PointerWorldPosition = ScreenToWorld(Input.MousePosition);
    }

    // ── Mobile (touch + virtual joystick) ────────────────────────────────────

    private void UpdateMobile()
    {
        // Joystick-based movement
        if (_joystick != null)
        {
            var raw = _joystick.Axis;
            MoveInput = raw.Length() > TouchDeadZone ? raw : Vector2.Zero;
        }

        ActionTapped = false;
        SecondaryTapped = false;

        foreach (var pointer in Input.PointerEvents)
        {
            if (pointer.EventType != PointerEventType.Pressed) continue;

            // Right half of screen → action; left half handled by joystick
            if (pointer.Position.X > 0.5f)
                ActionTapped = true;
        }

        // Tap with 2 fingers = back / secondary
        if (Input.PointerEvents.Count(p => p.EventType == PointerEventType.Pressed) >= 2)
            SecondaryTapped = true;
    }

    // ── Utilities ────────────────────────────────────────────────────────────

    private Vector2 ScreenToWorld(Vector2 screenNorm)
    {
        if (_mainCamera == null) return Vector2.Zero;
        var viewport = new Viewport(0, 0,
            GraphicsDevice.Presenter.BackBuffer.Width,
            GraphicsDevice.Presenter.BackBuffer.Height);
        var nearPoint = viewport.Unproject(
            new Vector3(screenNorm.X * viewport.Width, screenNorm.Y * viewport.Height, 0),
            _mainCamera.ProjectionMatrix,
            _mainCamera.ViewMatrix,
            Matrix.Identity);
        return new Vector2(nearPoint.X, nearPoint.Y);
    }

    private static bool DetectMobilePlatform()
    {
#if STRIDE_PLATFORM_ANDROID || STRIDE_PLATFORM_IOS
        return true;
#else
        return false;
#endif
    }
}

/// <summary>Contract for virtual joystick implementations (assigned at runtime per platform).</summary>
public interface IVirtualJoystick
{
    Vector2 Axis { get; }
}
