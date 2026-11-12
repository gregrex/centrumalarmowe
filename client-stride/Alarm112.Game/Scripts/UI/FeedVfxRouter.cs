// Feed -> VFX routing: the screen effect of an alarm comes from the same feed entry that its
// sound comes from, so what the player sees cannot drift from what the player hears or from the
// event list in the HUD (docs/audio/02, docs/art/08 runtime FX, docs/implementation/56).
//
// Engine-free on purpose, exactly like FeedAudioRouter: the Stride side hands over the feed entry
// and the returned cue id is resolved through VisualEffectModel, which keeps the rules head-less.
// FeedRefId constants live in Alarm112.Game.Scripts.Audio/FeedAudioRouter.cs because one feed entry
// drives both senses; renaming a refId there breaks this router at compile time on purpose.
using System;
using System.Collections.Generic;
using Alarm112.Game.Scripts.Audio;

namespace Alarm112.Game.Scripts.UI;

public static class FeedVfxRouter
{
    private const string GlobalAlarm = "vfx_global_alarm";
    private const string AlertPulse = "vfx_alert_pulse";
    private const string RiskZonePulse = "vfx_risk_zone_pulse";
    private const string InboxPing = "vfx_inbox_ping";

    /// <summary>
    /// Cue id for a feed entry, or null when the entry must stay visually quiet. The rising edge
    /// (Critical priority) is the alarm, mirroring FeedAudioRouter.ResolveSfxKey: a gradually
    /// rising value is a HUD badge, not a flash.
    /// </summary>
    public static string? ResolveVfxCueId(string? refId, bool isCritical)
    {
        if (string.IsNullOrWhiteSpace(refId))
        {
            return null;
        }

        switch (refId)
        {
            case FeedRefId.IncidentSlaBreach:
                return isCritical ? GlobalAlarm : null;
            case FeedRefId.IncidentSla:
                return isCritical ? AlertPulse : null;
            case FeedRefId.CityPressure:
                return isCritical ? RiskZonePulse : null;
            case FeedRefId.SharedActions:
                return isCritical ? InboxPing : null;
            default:
                return null;
        }
    }

    /// <summary>Every cue id this router can produce; the test suite proves all of them exist.</summary>
    public static IReadOnlyList<string> KnownCueIds { get; } = new[] { GlobalAlarm, AlertPulse, RiskZonePulse, InboxPing };
}
