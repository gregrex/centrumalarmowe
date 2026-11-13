// Splash screen content for the boot gate. Engine-free so the same branding, build identity and
// boot cues can drive the Stride HUD, the unit tests and any future authored splash scene.
// Source of truth: docs/implementation/71_SPLASH_SCREEN.md.
//
// Layer note: splash is presentation only. It shows client build identity and boot status. It never
// carries gameplay or server session authority. Backend reachability is a client-side hint with a
// marked integration point, not a server promise.
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

/// <summary>One status line drawn on the boot splash (label plus value).</summary>
public sealed record SplashCue(string Label, string Value);

/// <summary>
/// Static, deterministic content for the boot splash overlay shown over the initial Home state
/// (docs/implementation/71). The renderer only projects these values; it holds no second copy.
/// </summary>
public sealed class SplashScreenModel
{
    // Client build identity. Single source for the splash. Keep in sync with the ads/telemetry
    // client version (Alarm112.Android/Ads/RewardedAdCoordinator.clientAppVersion) so one number
    // is the truth across the build (docs/implementation/71 integration point).
    public const string Title = "112";
    public const string Subtitle = "CENTRUM ALARMOWE";
    public const string Tagline = "CENTRUM OPERACYJNE - PIONOWY DYZUR";
    public const string VersionLabel = "0.1.0";
    public const string BuildLabel = "vertical-slice";
    public const string CtaLabel = "DALEJ";

    /// <summary>Honest default backend cue until the session link reports a real state.</summary>
    private string _backendModeLabel = "BACKEND: TRYB LOKALNY";

    /// <summary>Backend reachability cue as currently shown (local by default).</summary>
    public string BackendModeLabel => _backendModeLabel;

    /// <summary>
    /// Renderer calls this when the session client reports reachability. Integration point: wire to
    /// SessionNetworkClient connection state once a clean signal exists; default stays local/honest.
    /// </summary>
    public void NoteBackendReachable(bool reachable) =>
        _backendModeLabel = reachable ? "BACKEND: POLACZONY" : "BACKEND: TRYB LOKALNY";

    /// <summary>Ordered status lines shown under the branding block.</summary>
    public IReadOnlyList<SplashCue> Cues() => new[]
    {
        new SplashCue("WERSJA", VersionLabel),
        new SplashCue("BUILD", BuildLabel),
        new SplashCue("STATUS", _backendModeLabel),
        new SplashCue("WEJSCIE", "ENTER / DOTYK"),
    };
}
