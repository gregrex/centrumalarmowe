// docs/art/41 names the menu -> briefing -> runtime -> report continuity chain and docs/art/30
// names the ambient layers that must keep breathing on each screen. These tests pin that only the
// documented jumps get an effect, that ambience is always a loop profile and that the two
// SceneRouter-owned transitions stay the only transition-marked cues (docs/art/65, docs/ui/21).
using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class SceneContinuityRulesTests
{
    private static readonly MenuFlowState[] AllStates = Enum.GetValues<MenuFlowState>();
    private static readonly TransitionStyle[] AllStyles = Enum.GetValues<TransitionStyle>();

    [Theory]
    [InlineData(MenuFlowState.Home, MenuFlowState.CampaignSelect, "vfx_node_pulse")]
    [InlineData(MenuFlowState.QuickPlay, MenuFlowState.ActiveShift, "vfx_mission_entry_rise")]
    [InlineData(MenuFlowState.CoopSelect, MenuFlowState.RoleSelection, "vfx_coop_ready_glow")]
    [InlineData(MenuFlowState.RoleSelection, MenuFlowState.Briefing, "vfx_card_unlock_reveal")]
    [InlineData(MenuFlowState.Briefing, MenuFlowState.ActiveShift, "vfx_mission_entry_rise")]
    [InlineData(MenuFlowState.ActiveShift, MenuFlowState.Report, "vfx_reward_shine")]
    [InlineData(MenuFlowState.Report, MenuFlowState.RoleSelection, "vfx_mission_entry_rise")]
    public void DocumentedJumps_GetTheirContinuityCue(MenuFlowState from, MenuFlowState to, string expectedCueId) =>
        Assert.Equal(expectedCueId, SceneContinuityRules.ContinuityCueId(from, to));

    [Theory]
    [InlineData(MenuFlowState.Home, MenuFlowState.QuickPlay)]
    [InlineData(MenuFlowState.Home, MenuFlowState.CoopSelect)]
    [InlineData(MenuFlowState.Home, MenuFlowState.ActiveShift)]
    [InlineData(MenuFlowState.Home, MenuFlowState.Report)]
    [InlineData(MenuFlowState.CampaignSelect, MenuFlowState.QuickPlay)]
    [InlineData(MenuFlowState.CampaignSelect, MenuFlowState.CoopSelect)]
    [InlineData(MenuFlowState.CoopSelect, MenuFlowState.CampaignSelect)]
    [InlineData(MenuFlowState.Briefing, MenuFlowState.RoleSelection)]
    [InlineData(MenuFlowState.ActiveShift, MenuFlowState.QuickPlay)]
    [InlineData(MenuFlowState.Report, MenuFlowState.Home)]
    public void UndocumentedJumps_KeepThePlainSceneRouterTransition(MenuFlowState from, MenuFlowState to) =>
        Assert.Null(SceneContinuityRules.ContinuityCueId(from, to));

    [Fact]
    public void QuickPlayEntry_IsTransitionOwned_NotAContinuityCue()
    {
        Assert.Null(SceneContinuityRules.ContinuityCueId(MenuFlowState.Home, MenuFlowState.QuickPlay));
        Assert.Null(SceneContinuityRules.ContinuityCueId(MenuFlowState.QuickPlay, MenuFlowState.Home));
        Assert.Equal("vfx_quickplay_flash_intro", SceneContinuityRules.TransitionCueIdFor(TransitionStyle.QuickPlayFlash));
    }

    [Fact]
    public void Ambience_FollowsTheDocumentedScreens()
    {
        Assert.Equal(new[] { "vfx_city_light_shimmer", "vfx_radio_flash" }, SceneContinuityRules.AmbientCueIdsFor(MenuFlowState.Home).ToArray());
        Assert.Equal(new[] { "vfx_coop_ready_glow" }, SceneContinuityRules.AmbientCueIdsFor(MenuFlowState.CoopSelect).ToArray());
        Assert.Equal(new[] { "vfx_distant_siren_glow" }, SceneContinuityRules.AmbientCueIdsFor(MenuFlowState.ActiveShift).ToArray());
        Assert.Equal(new[] { "vfx_city_light_shimmer" }, SceneContinuityRules.AmbientCueIdsFor(MenuFlowState.Briefing).ToArray());
    }

    [Fact]
    public void ReportAndUnknownStates_AreIntentionallyQuiet()
    {
        Assert.Empty(SceneContinuityRules.AmbientCueIdsFor(MenuFlowState.Report));
        Assert.Empty(SceneContinuityRules.AmbientCueIdsFor((MenuFlowState)99));
    }

    [Fact]
    public void Ambience_IsTheSameAcrossMenuScreensThatShareTheCityBackdrop()
    {
        var menu = new[] { MenuFlowState.CampaignSelect, MenuFlowState.QuickPlay, MenuFlowState.RoleSelection, MenuFlowState.Briefing };
        Assert.All(menu, state => Assert.Equal(new[] { "vfx_city_light_shimmer" }, SceneContinuityRules.AmbientCueIdsFor(state).ToArray()));
    }

    [Fact]
    public void OnlyTheTwoOwnedStyles_HoldATransitionCue()
    {
        Assert.Equal("vfx_route_to_session_wipe", SceneContinuityRules.TransitionCueIdFor(TransitionStyle.RouteToSessionWipe));
        Assert.Equal("vfx_quickplay_flash_intro", SceneContinuityRules.TransitionCueIdFor(TransitionStyle.QuickPlayFlash));
        foreach (var style in AllStyles.Where(style => style != TransitionStyle.RouteToSessionWipe && style != TransitionStyle.QuickPlayFlash))
        {
            Assert.Null(SceneContinuityRules.TransitionCueIdFor(style));
        }
    }

    [Fact]
    public void KnownCueIds_CoverExactlyWhatTheRulesCanProduce()
    {
        var produced = new HashSet<string>(StringComparer.Ordinal);
        foreach (var from in AllStates)
        {
            foreach (var to in AllStates)
            {
                AddIfPresent(produced, SceneContinuityRules.ContinuityCueId(from, to));
            }

            foreach (var ambient in SceneContinuityRules.AmbientCueIdsFor(from))
            {
                AddIfPresent(produced, ambient);
            }
        }

        foreach (var style in AllStyles)
        {
            AddIfPresent(produced, SceneContinuityRules.TransitionCueIdFor(style));
        }

        Assert.NotEmpty(produced);
        Assert.True(produced.SetEquals(SceneContinuityRules.KnownCueIds));
    }

    [Fact]
    public void EveryProducedCue_HasAMatchingProfileShape()
    {
        var profiles = VfxMotionProfiles.Load();
        Assert.Empty(profiles.MissingCueIds(SceneContinuityRules.KnownCueIds));

        var continuity = new HashSet<string>(StringComparer.Ordinal);
        var ambient = new HashSet<string>(StringComparer.Ordinal);
        var transitions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var from in AllStates)
        {
            foreach (var to in AllStates)
            {
                AddIfPresent(continuity, SceneContinuityRules.ContinuityCueId(from, to));
            }

            foreach (var cueId in SceneContinuityRules.AmbientCueIdsFor(from))
            {
                ambient.Add(cueId);
            }
        }

        foreach (var style in AllStyles)
        {
            AddIfPresent(transitions, SceneContinuityRules.TransitionCueIdFor(style));
        }

        Assert.All(continuity, cueId =>
        {
            Assert.True(profiles.TryGet(cueId, out var profile));
            Assert.False(profile.DrivenBySceneTransition, "continuity cue must not be transition-owned: " + cueId);
            if (profile.IsLoop)
            {
                // A loop cue may also cover a jump (coop ready glow), but then it plays exactly one
                // cycle through Trigger, so it must be documented ambience somewhere else.
                Assert.True(ambient.Contains(cueId), "loop continuity cue without ambience: " + cueId);
            }
        });
        Assert.All(ambient, cueId =>
        {
            Assert.True(profiles.TryGet(cueId, out var profile));
            Assert.True(profile.IsLoop, "ambience must be a loop profile: " + cueId);
        });
        Assert.All(transitions, cueId =>
        {
            Assert.True(profiles.TryGet(cueId, out var profile));
            Assert.True(profile.DrivenBySceneTransition, "transition cue must be SceneRouter-owned: " + cueId);
        });
    }

    [Fact]
    public void EveryMenuState_CanRunItsOwnContinuityAndAmbienceThroughTheModel()
    {
        var profiles = VfxMotionProfiles.Load();
        foreach (var from in AllStates)
        {
            foreach (var to in AllStates)
            {
                var cueId = SceneContinuityRules.ContinuityCueId(from, to);
                if (cueId is null)
                {
                    continue;
                }

                var model = new VisualEffectModel(profiles);
                Assert.True(model.Trigger(cueId), "continuity cue not drawable: " + cueId);
            }

            foreach (var cueId in SceneContinuityRules.AmbientCueIdsFor(from))
            {
                var model = new VisualEffectModel(profiles);
                Assert.True(model.EnsureAmbient(cueId), "ambience not drawable: " + cueId);
                Assert.True(model.EnsureAmbient(cueId));
            }
        }
    }

    [Fact]
    public void MenuChain_SingleplayerRoute_KeepsAmbienceAndFiresOnlyDocumentedCues()
    {
        var profiles = VfxMotionProfiles.Load();
        var model = new VisualEffectModel(profiles);
        var ownedAmbient = new HashSet<string>(StringComparer.Ordinal);

        void SyncAmbience(MenuFlowState state)
        {
            var wanted = SceneContinuityRules.AmbientCueIdsFor(state);
            foreach (var stale in ownedAmbient.Where(id => !wanted.Contains(id)).ToArray())
            {
                Assert.True(model.ReleaseAmbient(stale));
                ownedAmbient.Remove(stale);
            }

            foreach (var cueId in wanted)
            {
                Assert.True(model.EnsureAmbient(cueId), "missing ambience: " + cueId);
                ownedAmbient.Add(cueId);
            }
        }

        var steps = new (MenuFlowState To, string? ExpectedCue)[]
        {
            (MenuFlowState.CampaignSelect, "vfx_node_pulse"),
            (MenuFlowState.RoleSelection, null),
            (MenuFlowState.Briefing, "vfx_card_unlock_reveal"),
            (MenuFlowState.ActiveShift, "vfx_mission_entry_rise"),
            (MenuFlowState.Report, "vfx_reward_shine"),
        };

        var previous = MenuFlowState.Home;
        SyncAmbience(previous);
        foreach (var step in steps)
        {
            Assert.Equal(step.ExpectedCue, SceneContinuityRules.ContinuityCueId(previous, step.To));
            if (step.ExpectedCue is not null)
            {
                Assert.True(model.Trigger(step.ExpectedCue));
            }

            previous = step.To;
            SyncAmbience(previous);
            model.Advance(700d);
        }

        Assert.Empty(model.ActiveEffects);
        Assert.Equal(0, model.DroppedEffectCount);
    }
    private static void AddIfPresent(HashSet<string> target, string? cueId)
    {
        if (!string.IsNullOrWhiteSpace(cueId))
        {
            target.Add(cueId!);
        }
    }
}
