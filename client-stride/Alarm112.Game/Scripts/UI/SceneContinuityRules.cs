// Scene continuity: which effect covers a menu -> briefing -> runtime -> report jump, and which
// ambient loops belong to a given screen. docs/art/41 names the transition chain (menu ambient
// city lights, briefing overlay, role readiness slide, runtime map reveal, mission complete
// gate fade-up, report room reveal) and docs/art/65 requires the same shapes and light language
// in menu, HUD and report. docs/art/30 names the ambient layers (city light shimmer, radio
// flashes, distant siren glows, coop ready glow).
//
// Only transitions named in the docs are wired here; every other jump keeps the plain SceneRouter
// fade, so no invented choreography enters the build (docs/implementation/56).
using System;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

public static class SceneContinuityRules
{
    private const string NodePulse = "vfx_node_pulse";
    private const string QuickPlayFlash = "vfx_quickplay_flash_intro";
    private const string MissionEntryRise = "vfx_mission_entry_rise";
    private const string CoopReadyGlow = "vfx_coop_ready_glow";
    private const string CardUnlockReveal = "vfx_card_unlock_reveal";
    private const string RewardShine = "vfx_reward_shine";
    private const string CityLightShimmer = "vfx_city_light_shimmer";
    private const string RadioFlash = "vfx_radio_flash";
    private const string DistantSirenGlow = "vfx_distant_siren_glow";
    private const string RouteToSessionWipe = "vfx_route_to_session_wipe";

    /// <summary>
    /// One-shot cue for a menu state change, or null when the jump keeps only the SceneRouter
    /// transition. Keys are MenuFlowState values, the same identity the router navigates on.
    /// </summary>
    public static string? ContinuityCueId(MenuFlowState from, MenuFlowState to) => (from, to) switch
    {
        (MenuFlowState.Home, MenuFlowState.CampaignSelect) => NodePulse,
        (MenuFlowState.QuickPlay, MenuFlowState.ActiveShift) => MissionEntryRise,
        (MenuFlowState.CoopSelect, MenuFlowState.RoleSelection) => CoopReadyGlow,
        (MenuFlowState.RoleSelection, MenuFlowState.Briefing) => CardUnlockReveal,
        (MenuFlowState.Briefing, MenuFlowState.ActiveShift) => MissionEntryRise,
        (MenuFlowState.ActiveShift, MenuFlowState.Report) => RewardShine,
        (MenuFlowState.Report, MenuFlowState.RoleSelection) => MissionEntryRise,
        _ => null,
    };

    /// <summary>Ambient loops that must stay alive on a screen; anything else is released.</summary>
    public static IReadOnlyList<string> AmbientCueIdsFor(MenuFlowState state) => state switch
    {
        MenuFlowState.Home => new[] { CityLightShimmer, RadioFlash },
        MenuFlowState.CampaignSelect => new[] { CityLightShimmer },
        MenuFlowState.QuickPlay => new[] { CityLightShimmer },
        MenuFlowState.CoopSelect => new[] { CoopReadyGlow },
        MenuFlowState.RoleSelection => new[] { CityLightShimmer },
        MenuFlowState.Briefing => new[] { CityLightShimmer },
        MenuFlowState.ActiveShift => new[] { DistantSirenGlow },
        _ => Array.Empty<string>(),
    };

    /// <summary>
    /// Cue held while a SceneRouter transition of this style is playing. Those two profiles carry
    /// durationMs = 0 on purpose: SceneRouter already owns the timing, the profile only names the
    /// effect (docs/ui/21 keeps transitions at or below 250 ms).
    /// </summary>
    public static string? TransitionCueIdFor(TransitionStyle style) => style switch
    {
        TransitionStyle.RouteToSessionWipe => RouteToSessionWipe,
        TransitionStyle.QuickPlayFlash => QuickPlayFlash,
        _ => null,
    };

    /// <summary>Every cue id these rules can produce; the test suite proves all of them exist.</summary>
    public static IReadOnlyList<string> KnownCueIds { get; } = new[]
    {
        NodePulse,
        QuickPlayFlash,
        MissionEntryRise,
        CoopReadyGlow,
        CardUnlockReveal,
        RewardShine,
        CityLightShimmer,
        RadioFlash,
        DistantSirenGlow,
        RouteToSessionWipe,
    };
}
