// The screen reaction to an alarm must come from the same feed entry as its sound, so what the
// player sees cannot drift from the HUD event list (docs/audio/02, docs/art/08, docs/art/26).
// The router is engine-free on purpose: these tests prove the mapping head-less before the Stride
// side is allowed to call it.
using System;
using System.Linq;
using Alarm112.Game.Scripts.Audio;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class FeedVfxRouterTests
{
    [Theory]
    [InlineData(FeedRefId.IncidentSlaBreach, "vfx_global_alarm")]
    [InlineData(FeedRefId.IncidentSla, "vfx_alert_pulse")]
    [InlineData(FeedRefId.CityPressure, "vfx_risk_zone_pulse")]
    [InlineData(FeedRefId.SharedActions, "vfx_inbox_ping")]
    public void CriticalEdges_GetTheirDocumentedScreenCue(string refId, string expectedCueId) =>
        Assert.Equal(expectedCueId, FeedVfxRouter.ResolveVfxCueId(refId, isCritical: true));

    [Fact]
    public void NonCriticalEdges_StayVisuallyQuiet()
    {
        Assert.Null(FeedVfxRouter.ResolveVfxCueId(FeedRefId.IncidentSlaBreach, isCritical: false));
        Assert.Null(FeedVfxRouter.ResolveVfxCueId(FeedRefId.IncidentSla, isCritical: false));
        Assert.Null(FeedVfxRouter.ResolveVfxCueId(FeedRefId.CityPressure, isCritical: false));
        Assert.Null(FeedVfxRouter.ResolveVfxCueId(FeedRefId.SharedActions, isCritical: false));
    }

    [Fact]
    public void SlaRecovery_HasASoundButNoFlash_DocsArt34ForbidsAlarmSpam()
    {
        Assert.Equal(SfxCueTable.SlaRecovered, FeedAudioRouter.ResolveSfxKey(FeedRefId.IncidentSla, isCritical: false));
        Assert.Null(FeedVfxRouter.ResolveVfxCueId(FeedRefId.IncidentSla, isCritical: false));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("objective-advanced")]
    [InlineData("bot-takeover")]
    public void UnknownOrEmptyRefIds_DrawNothing(string? refId) =>
        Assert.Null(FeedVfxRouter.ResolveVfxCueId(refId, isCritical: true));

    [Fact]
    public void TheRouter_IsDeterministic_AndNeverProducesTheSameCueTwice()
    {
        Assert.Equal(FeedVfxRouter.ResolveVfxCueId(FeedRefId.CityPressure, isCritical: true), FeedVfxRouter.ResolveVfxCueId(FeedRefId.CityPressure, isCritical: true));
        Assert.Equal(FeedVfxRouter.KnownCueIds.Count, FeedVfxRouter.KnownCueIds.Distinct(StringComparer.Ordinal).Count());
        Assert.All(FeedVfxRouter.KnownCueIds, cueId => Assert.StartsWith("vfx_", cueId, StringComparison.Ordinal));
    }

    [Fact]
    public void EveryRoutedCue_HasAProfileAndIsDrawable()
    {
        var profiles = VfxMotionProfiles.Load();
        Assert.Empty(profiles.MissingCueIds(FeedVfxRouter.KnownCueIds));

        foreach (var cueId in FeedVfxRouter.KnownCueIds)
        {
            var model = new VisualEffectModel(profiles);
            Assert.True(model.Trigger(cueId), "not drawable: " + cueId);
            Assert.True(model.IsActive(cueId));
        }
    }

    [Fact]
    public void RoutedAlarms_AreTheLoudestProfilesOnTheirLayer()
    {
        var profiles = VfxMotionProfiles.Load();
        Assert.True(profiles.TryGet("vfx_global_alarm", out var globalAlarm));
        Assert.True(profiles.TryGet("vfx_alert_pulse", out var alertPulse));
        Assert.Equal(VfxLayer.Overlay, globalAlarm.Layer);
        Assert.True(globalAlarm.PeakAlpha > alertPulse.PeakAlpha);
    }
}
