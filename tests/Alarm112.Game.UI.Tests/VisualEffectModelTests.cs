// The runtime VFX model is the only place that decides what is drawn, so its gates must be proven
// head-less: same-effect cooldown, hard concurrency cap without preemption, one-cycle reactive
// pulses, held ambience, SceneRouter-owned transition cues and the reduced-motion fade
// (docs/art/34, docs/art/26, docs/ui/21). Numbers come from profiles, never from the model.
using System;
using System.Linq;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class VisualEffectModelTests
{
    private static VfxMotionBudget Budget(
        int maxConcurrent = 6,
        double cooldownMs = 0d,
        double lifetimeMs = 900d,
        double reducedMotionAlphaScale = 0.4d) =>
        new(maxConcurrent, maxConcurrent + 10, cooldownMs, lifetimeMs, reducedMotionAlphaScale);

    private static VfxMotionProfileSet Set(VfxMotionBudget budget, params VfxMotionProfile[] effects) =>
        new(effects, budget);

    private static VfxMotionProfile Effect(
        string id,
        VfxLayer layer = VfxLayer.Hud,
        bool loop = false,
        int durationMs = 200,
        int periodMs = 0,
        double peakAlpha = 1d,
        double scaleFrom = 1d,
        double scaleTo = 1d,
        double offsetYPx = 0d,
        bool sceneTransition = false) =>
        new(id, "docs/art/26 (test fixture)", layer, loop, durationMs, periodMs, peakAlpha, scaleFrom, scaleTo, offsetYPx, sceneTransition);

    private static ActiveVfx Only(VisualEffectModel model)
    {
        Assert.Single(model.ActiveEffects);
        return model.ActiveEffects[0];
    }

    [Fact]
    public void Trigger_OneShot_PeaksInTheMiddleOfItsDuration()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_ping", peakAlpha: 0.6, durationMs: 200)));

        Assert.True(model.Trigger("vfx_ping"));
        Assert.Equal(0d, Only(model).Alpha, 6);
        Assert.Equal(0d, Only(model).Progress, 6);

        model.Advance(100d);
        Assert.Equal(0.6d, Only(model).Alpha, 6);
        Assert.Equal(0.5d, Only(model).Progress, 6);
    }

    [Fact]
    public void Trigger_OneShot_ExpireAtTheirOwnDuration()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_ping", durationMs: 200)));
        model.Trigger("vfx_ping");

        model.Advance(199d);
        Assert.True(model.IsActive("vfx_ping"));
        model.Advance(1d);
        Assert.False(model.IsActive("vfx_ping"));
        Assert.Empty(model.ActiveEffects);
    }

    [Fact]
    public void Trigger_WithoutADuration_FallsBackToTheBudgetLifetime()
    {
        var model = new VisualEffectModel(Set(Budget(lifetimeMs: 500d), Effect("vfx_open", durationMs: 0)));
        model.Trigger("vfx_open");

        model.Advance(499d);
        Assert.True(model.IsActive("vfx_open"));
        model.Advance(1d);
        Assert.False(model.IsActive("vfx_open"));
    }

    [Fact]
    public void Trigger_SameCue_IsDroppedInsideTheCooldownWindow()
    {
        var model = new VisualEffectModel(Set(Budget(cooldownMs: 480d), Effect("vfx_ping", durationMs: 100)));

        Assert.True(model.Trigger("vfx_ping"));
        model.Advance(300d);
        Assert.False(model.Trigger("vfx_ping"));
        Assert.Equal(1, model.DroppedEffectCount);

        model.Advance(200d);
        Assert.True(model.Trigger("vfx_ping"));
    }

    [Fact]
    public void Trigger_ConcurrencyCapIsHard_NoEffectStealsASlot()
    {
        var effects = Enumerable.Range(1, 7).Select(index => Effect("vfx_slot_" + index)).ToArray();
        var model = new VisualEffectModel(Set(Budget(maxConcurrent: 6), effects.ToArray()));

        for (var index = 1; index <= 6; index++)
        {
            Assert.True(model.Trigger("vfx_slot_" + index));
        }

        Assert.False(model.Trigger("vfx_slot_7"));
        Assert.Equal(6, model.ActiveEffectCount);
        Assert.False(model.IsActive("vfx_slot_7"));
        Assert.True(model.IsActive("vfx_slot_1"));
    }

    [Fact]
    public void Trigger_LoopCue_RunsExactlyOneCycleAndThenEnds()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_pulse", loop: true, durationMs: 200, periodMs: 1000)));

        Assert.True(model.Trigger("vfx_pulse"));
        model.Advance(100d);
        Assert.Equal(1d, Only(model).Alpha, 6);
        model.Advance(100d);
        Assert.False(model.IsActive("vfx_pulse"));
    }

    [Fact]
    public void Trigger_DoesNotStealTheSlotOfRunningAmbience()
    {
        var profile = Effect("vfx_pulse", loop: true, durationMs: 200, periodMs: 1000);
        var model = new VisualEffectModel(Set(Budget(), profile));

        Assert.True(model.EnsureAmbient("vfx_pulse"));
        Assert.False(model.Trigger("vfx_pulse"));
        Assert.Equal(1, model.DroppedEffectCount);

        model.Advance(5000d);
        Assert.True(model.IsActive("vfx_pulse"));
    }

    [Fact]
    public void Trigger_RefusesCuesOwnedByTheSceneRouter()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_wipe", layer: VfxLayer.Overlay, durationMs: 0, sceneTransition: true)));

        Assert.False(model.Trigger("vfx_wipe"));
        Assert.Equal(0, model.ActiveEffectCount);
    }

    [Fact]
    public void Trigger_UnknownOrEmptyCue_DrawsNothing()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_ping")));

        Assert.False(model.Trigger("vfx_missing"));
        Assert.False(model.Trigger(null));
        Assert.Equal(0, model.ActiveEffectCount);
        Assert.False(model.IsActive(null));
    }

    [Fact]
    public void EnsureAmbient_IsIdempotent_ForTheWholeRenderLoop()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_shimmer", layer: VfxLayer.Background, loop: true, durationMs: 200, periodMs: 1000)));

        Assert.True(model.EnsureAmbient("vfx_shimmer"));
        Assert.True(model.EnsureAmbient("vfx_shimmer"));
        Assert.Equal(1, model.ActiveEffectCount);
    }

    [Fact]
    public void EnsureAmbient_WrapsByPeriod_AndGoesQuietBetweenCycles()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_shimmer", loop: true, durationMs: 200, periodMs: 1000)));
        model.EnsureAmbient("vfx_shimmer");

        model.Advance(500d);
        Assert.True(model.IsActive("vfx_shimmer"));
        Assert.Equal(0d, Only(model).Alpha, 6);

        model.Advance(600d);
        Assert.Equal(1d, Only(model).Alpha, 6);
        Assert.True(model.IsActive("vfx_shimmer"));
    }

    [Fact]
    public void EnsureAmbient_UpgradesAReactivePulseOfTheSameCue()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_pulse", loop: true, durationMs: 200, periodMs: 1000)));

        Assert.True(model.Trigger("vfx_pulse"));
        Assert.True(model.EnsureAmbient("vfx_pulse"));

        model.Advance(4000d);
        Assert.True(model.IsActive("vfx_pulse"));
    }

    [Fact]
    public void EnsureAmbient_RefusesOneShots()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_ping", durationMs: 200)));

        Assert.False(model.EnsureAmbient("vfx_ping"));
        Assert.Equal(0, model.ActiveEffectCount);
    }

    [Fact]
    public void ReleaseAmbient_RemovesOnlyAmbientEffects()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_shimmer", loop: true, durationMs: 200, periodMs: 1000), Effect("vfx_ping", durationMs: 400)));
        model.EnsureAmbient("vfx_shimmer");
        model.Trigger("vfx_ping");

        Assert.False(model.ReleaseAmbient("vfx_ping"));
        Assert.True(model.ReleaseAmbient("vfx_shimmer"));
        Assert.False(model.ReleaseAmbient("vfx_shimmer"));
        Assert.Equal(1, model.ActiveEffectCount);
    }

    [Fact]
    public void SetTransitionCue_HoldsTheEffectUntilTheTransitionEnds()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_wipe", layer: VfxLayer.Overlay, durationMs: 0, sceneTransition: true)));

        Assert.True(model.SetTransitionCue("vfx_wipe"));
        Assert.Equal("vfx_wipe", model.HeldTransitionCueId);
        Assert.True(Only(model).RendererOwnsMotion);
        Assert.Equal(0d, Only(model).Alpha, 6);

        model.Advance(10000d);
        Assert.True(model.IsActive("vfx_wipe"));

        Assert.False(model.SetTransitionCue(null));
        Assert.Null(model.HeldTransitionCueId);
        Assert.False(model.IsActive("vfx_wipe"));
    }

    [Fact]
    public void SetTransitionCue_SwappingFreesThePreviousSlot()
    {
        var model = new VisualEffectModel(Set(Budget(),
            Effect("vfx_wipe", layer: VfxLayer.Overlay, durationMs: 0, sceneTransition: true),
            Effect("vfx_flash", layer: VfxLayer.Overlay, durationMs: 0, sceneTransition: true)));

        Assert.True(model.SetTransitionCue("vfx_wipe"));
        Assert.True(model.SetTransitionCue("vfx_flash"));
        Assert.Equal(1, model.ActiveEffectCount);
        Assert.False(model.IsActive("vfx_wipe"));
        Assert.True(model.SetTransitionCue("vfx_flash"));
    }

    [Fact]
    public void SetTransitionCue_RefusesProfilesTheSceneRouterDoesNotOwn()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_ping", durationMs: 200)));

        Assert.False(model.SetTransitionCue("vfx_ping"));
        Assert.Null(model.HeldTransitionCueId);
        Assert.Equal(0, model.ActiveEffectCount);
    }

    [Fact]
    public void ReducedMotion_SkipsOverlayAndFadesTheRest()
    {
        var model = new VisualEffectModel(Set(Budget(reducedMotionAlphaScale: 0.4d),
            Effect("vfx_hud", layer: VfxLayer.Hud, peakAlpha: 1d, durationMs: 200),
            Effect("vfx_full", layer: VfxLayer.Overlay, peakAlpha: 1d, durationMs: 200)));
        model.Trigger("vfx_hud");
        model.Trigger("vfx_full");

        model.ReducedMotion = true;
        model.Advance(100d);

        Assert.Equal(2, model.ActiveEffectCount);
        Assert.Equal(new[] { "vfx_hud" }, model.ActiveEffects.Select(effect => effect.Profile.Id).ToArray());
        Assert.Equal(0.4d, Only(model).Alpha, 6);
    }

    [Fact]
    public void ActiveEffects_AreSortedByLayerThenId_SoTheDrawOrderIsStable()
    {
        var model = new VisualEffectModel(Set(Budget(),
            Effect("vfx_b", layer: VfxLayer.Overlay, durationMs: 1000),
            Effect("vfx_a", layer: VfxLayer.Hud, durationMs: 1000),
            Effect("vfx_z", layer: VfxLayer.Background, durationMs: 1000),
            Effect("vfx_c", layer: VfxLayer.Map, durationMs: 1000)));
        foreach (var id in new[] { "vfx_b", "vfx_a", "vfx_z", "vfx_c" })
        {
            Assert.True(model.Trigger(id));
        }

        Assert.Equal(new[] { "vfx_z", "vfx_c", "vfx_a", "vfx_b" }, model.ActiveEffects.Select(effect => effect.Profile.Id).ToArray());
    }

    [Fact]
    public void ScaleAndOffset_InterpolateWithProgress()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_rise", durationMs: 200, scaleFrom: 1d, scaleTo: 1.2d, offsetYPx: 40d)));
        model.Trigger("vfx_rise");
        model.Advance(100d);

        Assert.Equal(1.1d, Only(model).Scale, 6);
        Assert.Equal(20d, Only(model).OffsetYPx, 6);

        model.Advance(100d);
        Assert.False(model.IsActive("vfx_rise"));
    }

    [Fact]
    public void Advance_NeverRunsTheClockBackwards()
    {
        var model = new VisualEffectModel(Set(Budget(), Effect("vfx_ping", durationMs: 400)));
        model.Trigger("vfx_ping");
        model.Advance(-5000d);

        Assert.Equal(0d, Only(model).Progress, 6);
        model.Advance(200d);
        Assert.Equal(1d, Only(model).Alpha, 6);
    }

    [Fact]
    public void Reset_ClearsEffectsCooldownsAndTheHeldTransition()
    {
        var model = new VisualEffectModel(Set(Budget(cooldownMs: 480d),
            Effect("vfx_ping", durationMs: 1000),
            Effect("vfx_wipe", layer: VfxLayer.Overlay, durationMs: 0, sceneTransition: true)));
        model.Trigger("vfx_ping");
        model.SetTransitionCue("vfx_wipe");

        model.Reset();
        Assert.Empty(model.ActiveEffects);
        Assert.Null(model.HeldTransitionCueId);
        Assert.True(model.Trigger("vfx_ping"));
    }

    [Fact]
    public void WithoutAConfig_NoEffectIsEverInvented()
    {
        var model = new VisualEffectModel(VfxMotionProfileSet.Empty);

        Assert.False(model.Trigger("vfx_global_alarm"));
        Assert.False(model.EnsureAmbient("vfx_city_light_shimmer"));
        Assert.False(model.SetTransitionCue("vfx_route_to_session_wipe"));
        Assert.Empty(model.ActiveEffects);
    }

    [Fact]
    public void RepoConfig_DrivesRealMenuAndAlarmCues()
    {
        var model = new VisualEffectModel();

        Assert.True(model.EnsureAmbient("vfx_city_light_shimmer"));
        Assert.True(model.Trigger("vfx_global_alarm"));
        Assert.Equal(2, model.ActiveEffectCount);

        model.Advance(DesignTokens.DurationSlow);
        Assert.True(model.IsActive("vfx_city_light_shimmer"));
        Assert.False(model.IsActive("vfx_global_alarm"));
    }
}
