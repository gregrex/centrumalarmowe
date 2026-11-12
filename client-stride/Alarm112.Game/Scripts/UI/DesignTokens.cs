// Design tokens for the menu/HUD visual language (Dark Operations v26).
// Engine-free on purpose (no Stride reference) so the same constants can be
// consumed by the Stride render layer, WinForms fallback and plain unit tests.
//
// Single source of truth: assets/ui/design-tokens.css. This file is a manual
// mirror; keep both in sync. StrideHudRenderSystem currently draws with inline
// Color4 literals — this class is the integration point where those literals
// should be sourced from in G3. Do not silently overwrite the runtime colors.
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Hex/rgba string tokens mirroring assets/ui/design-tokens.css.</summary>
public static class DesignTokens
{
    public const string Version = "v26";

    // Backgrounds
    public const string BgBase      = "#080c12";
    public const string BgSurface   = "#0f1420";
    public const string BgElevated  = "#161c2a";
    public const string BgOverlay   = "#1e2638";
    public const string BgGlass     = "rgba(255,255,255,0.04)";

    // Primary accent (alarm / CTA)
    public const string Accent      = "#ff4b1f";
    public const string AccentDim   = "#cc3c19";
    public const string AccentGlow  = "rgba(255,75,31,0.35)";

    // Alert states (foreground / background / glow)
    public const string StateCritical      = "#ef4444";
    public const string StateCriticalBg    = "#2d0b0b";
    public const string StateCriticalGlow  = "rgba(239,68,68,0.40)";
    public const string StateWarning       = "#f59e0b";
    public const string StateWarningBg     = "#2d1c04";
    public const string StateWarningGlow   = "rgba(245,158,11,0.35)";
    public const string StateStable        = "#22c55e";
    public const string StateStableBg      = "#052010";
    public const string StateStableGlow    = "rgba(34,197,94,0.30)";
    public const string StateInfo          = "#3b82f6";
    public const string StateInfoBg        = "#0a1a30";

    // Text
    public const string TextPrimary   = "#e8edf5";
    public const string TextSecondary = "#8b96a8";
    public const string TextMuted     = "#4a5568";
    public const string TextOnAccent  = "#ffffff";
    public const string TextLabel     = "#a8b4c4";

    // Borders
    public const string BorderDefault  = "rgba(255,255,255,0.08)";
    public const string BorderAccent   = "rgba(255,75,31,0.40)";
    public const string BorderFocus    = "rgba(56,189,248,0.60)";
    public const string BorderCritical = "rgba(239,68,68,0.50)";

    // Typography (families + weights)
    public const string FontDisplay = "Rajdhani";
    public const string FontBody    = "Inter";
    public const string FontMono    = "Fira Code";
    public const int    WeightRegular = 400;
    public const int    WeightMedium  = 500;
    public const int    WeightSemi    = 600;
    public const int    WeightBold    = 700;

    // Motion durations (ms)
    public const int DurationFast = 120;
    public const int DurationBase = 220;
    public const int DurationSlow = 380;

    // Touch targets (px)
    public const int TouchMin   = 44;
    public const int TouchCta   = 52;
    public const int TouchLarge = 64;

    /// <summary>Role accent + glow keyed by <see cref="RoleType"/> string constants.</summary>
    public sealed record RolePalette(string Accent, string Glow);

    public static readonly IReadOnlyDictionary<string, RolePalette> Roles =
        new Dictionary<string, RolePalette>
        {
            [RoleType.CallOperator]          = new RolePalette("#38bdf8", "rgba(56,189,248,0.30)"),
            [RoleType.Dispatcher]            = new RolePalette("#fb923c", "rgba(251,146,60,0.30)"),
            [RoleType.OperationsCoordinator] = new RolePalette("#4ade80", "rgba(74,222,128,0.30)"),
            [RoleType.CrisisOfficer]         = new RolePalette("#f87171", "rgba(248,113,113,0.30)"),
        };
}
