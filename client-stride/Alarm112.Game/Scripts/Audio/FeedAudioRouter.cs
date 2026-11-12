// Feed -> SFX routing: every audible alarm is derived from the event feed that
// RoundWireBridge pushes, so what the player hears cannot drift from what the HUD shows.
// Source of truth: docs/audio/02 (critical/info matrix), docs/audio/03 (mix priority 1..5),
// docs/audio/05 (shared action alert stack), docs/implementation/52 + 53 (SLA feed refIds),
// docs/implementation/55 (this routing layer).
//
// Engine-free on purpose: the Stride side (StrideHudRenderSystem.cs) hands over the feed
// entry and plays the returned key through AudioCoordinator, which keeps the rules headless.
using System;

namespace Alarm112.Game.Scripts.Audio;

/// <summary>
/// RefId values that RoundWireBridge pushes onto the event feed. Kept here as constants so a
/// refId rename on either side fails loudly instead of silently dropping an alarm.
/// </summary>
public static class FeedRefId
{
    public const string IncidentSla = "incident-sla";
    public const string IncidentSlaBreach = "incident-sla-breach";
    public const string CityPressure = "city-pressure";
    public const string SharedActions = "shared-actions";
}

public static class FeedAudioRouter
{
    /// <summary>
    /// SFX key for a feed entry, or null when the entry must stay silent. The rising edge
    /// (Critical priority) is the alarm; the falling edge is only an informational blip.
    /// </summary>
    public static string? ResolveSfxKey(string? refId, bool isCritical)
    {
        if (string.IsNullOrWhiteSpace(refId))
        {
            return null;
        }

        switch (refId)
        {
            case FeedRefId.IncidentSlaBreach:
                return isCritical ? SfxCueTable.SlaBreach : null;
            case FeedRefId.IncidentSla:
                return isCritical ? SfxCueTable.SlaDeadlineMissed : SfxCueTable.SlaRecovered;
            case FeedRefId.CityPressure:
                return isCritical ? SfxCueTable.SystemLoadRise : null;
            case FeedRefId.SharedActions:
                return isCritical ? SfxCueTable.SharedActionRequest : null;
            default:
                return null;
        }
    }
}