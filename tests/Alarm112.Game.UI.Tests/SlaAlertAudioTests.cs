// SLA / pressure / shared-action alarms are derived from the session event feed
// (docs/implementation/55). These tests pin the router, the cue priorities from docs/audio/02
// + docs/audio/05, the voice budget rules from docs/audio/03 + docs/audio/60, and the asset
// gap report so a missing wav is visible instead of silent.
using System;
using System.Linq;
using Alarm112.Game.Scripts.Audio;
using Alarm112.Game.Scripts.Session;

namespace Alarm112.Game.UI.Tests;

public sealed class SlaAlertAudioTests
{
    private static DateTime T0 => new DateTime(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);

    private static RoundWireSnapshot SlaSnap(int? secondsRemaining, bool overdue, string severity = "critical", string incidentId = "inc.hot", int breaches = 0) =>
        new("r1", 0, 0, "round.phase.dispatch-window", 1, 0, 0, 0, 0, 0, "pressure.stable", incidentId, severity, 75, secondsRemaining, overdue, breaches);

    private static AudioCue Cue(string id, MixPriority priority, AudioKind kind = AudioKind.Sfx) =>
        new(id, kind, priority, OneShot: true);

    [Fact]
    public void Router_SlaBreachCritical_MapsToBreachAlarm()
    {
        Assert.Equal(SfxCueTable.SlaBreach, FeedAudioRouter.ResolveSfxKey(FeedRefId.IncidentSlaBreach, isCritical: true));
        Assert.Null(FeedAudioRouter.ResolveSfxKey(FeedRefId.IncidentSlaBreach, isCritical: false));
    }

    [Fact]
    public void Router_SlaEdges_AlarmOnRisingBlipOnFalling()
    {
        Assert.Equal(SfxCueTable.SlaDeadlineMissed, FeedAudioRouter.ResolveSfxKey(FeedRefId.IncidentSla, isCritical: true));
        Assert.Equal(SfxCueTable.SlaRecovered, FeedAudioRouter.ResolveSfxKey(FeedRefId.IncidentSla, isCritical: false));
    }

    [Fact]
    public void Router_CityPressure_UsesTheLoadRiseBlipOnlyOnTheCriticalEdge()
    {
        Assert.Equal(SfxCueTable.SystemLoadRise, FeedAudioRouter.ResolveSfxKey(FeedRefId.CityPressure, isCritical: true));
        Assert.Null(FeedAudioRouter.ResolveSfxKey(FeedRefId.CityPressure, isCritical: false));
    }

    [Fact]
    public void Router_SharedActionRequest_IsAudibleAndItsAckIsSilent()
    {
        Assert.Equal(SfxCueTable.SharedActionRequest, FeedAudioRouter.ResolveSfxKey(FeedRefId.SharedActions, isCritical: true));
        Assert.Null(FeedAudioRouter.ResolveSfxKey(FeedRefId.SharedActions, isCritical: false));
    }

    [Fact]
    public void Router_UnknownOrEmptyRefId_StaysSilent()
    {
        Assert.Null(FeedAudioRouter.ResolveSfxKey(null, isCritical: true));
        Assert.Null(FeedAudioRouter.ResolveSfxKey("   ", isCritical: true));
        Assert.Null(FeedAudioRouter.ResolveSfxKey("objective-advanced", isCritical: true));
    }

    [Fact]
    public void SlaAlarms_AreCriticalAlerts_WithVibration()
    {
        var missed = SfxCueTable.Resolve(SfxCueTable.SlaDeadlineMissed);
        var breach = SfxCueTable.Resolve(SfxCueTable.SlaBreach);

        Assert.NotNull(missed);
        Assert.NotNull(breach);
        Assert.Equal(AudioKind.Alert, missed.Kind);
        Assert.Equal(MixPriority.CriticalAlert, missed.Priority);
        Assert.True(missed.Vibrate);
        Assert.Equal(MixPriority.CriticalAlert, breach.Priority);
        Assert.True(breach.Vibrate);
    }

    [Fact]
    public void SlaRecovered_IsASoftConfirm_NotAnAlarm()
    {
        var cue = SfxCueTable.Resolve(SfxCueTable.SlaRecovered);

        Assert.NotNull(cue);
        Assert.Equal(AudioKind.Sfx, cue.Kind);
        Assert.Equal(MixPriority.DispatchConfirm, cue.Priority);
        Assert.False(cue.Vibrate);
    }

    [Fact]
    public void SharedActionRequest_SitsInStackSlotTwo_BelowCriticalIncident()
    {
        var cue = SfxCueTable.Resolve(SfxCueTable.SharedActionRequest);

        Assert.NotNull(cue);
        Assert.Equal(AudioKind.Alert, cue.Kind);
        Assert.Equal(MixPriority.DispatchConfirm, cue.Priority);
        Assert.True(cue.Priority > SfxCueTable.Resolve(SfxCueTable.NewCriticalIncident)!.Priority);
    }

    [Fact]
    public void Feed_SlaDeadlineCrossing_PlaysTheDeadlineAlarm()
    {
        var (_, bridge, stub) = Wire();

        bridge.ApplyRoundState(SlaSnap(47, overdue: false), T0);
        bridge.ApplyRoundState(SlaSnap(-5, overdue: true, incidentId: "inc.cold"), T0.AddSeconds(3));

        Assert.Contains(stub.Requests, request =>
            request.Operation == AudioOperation.Sfx && request.Cue.Id == "sfx_sla_deadline_missed" && request.Cue.Vibrate);
    }

    [Fact]
    public void Feed_SlaBreachCounter_PlaysTheBreachAlarmOncePerBreach()
    {
        var (_, bridge, stub) = Wire();

        bridge.ApplyRoundState(SlaSnap(-5, overdue: true, breaches: 1), T0);
        bridge.ApplyRoundState(SlaSnap(-9, overdue: true, breaches: 1), T0.AddSeconds(3));

        Assert.Single(stub.Requests, request => request.Cue.Id == "sfx_sla_breach");
    }

    [Fact]
    public void Feed_SlaBackOnTrack_PlaysASoftCue()
    {
        var (_, bridge, stub) = Wire();

        bridge.ApplyRoundState(SlaSnap(-5, overdue: true), T0);
        bridge.ApplyRoundState(SlaSnap(30, overdue: false, severity: "high"), T0.AddSeconds(4));

        Assert.Contains(stub.Requests, request => request.Cue.Id == "sfx_sla_recovered");
    }

    [Fact]
    public void Feed_QuietRound_ProducesNoSfx()
    {
        var (_, bridge, stub) = Wire();

        bridge.ApplyRoundState(SlaSnap(240, overdue: false), T0);

        Assert.DoesNotContain(stub.Requests, request => request.Operation == AudioOperation.Sfx);
    }

    [Fact]
    public void Budget_FillsThePool_ThenDropsEqualPriorityBlips()
    {
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 3);

        Assert.True(budget.Allow(Cue("sfx_one", MixPriority.Ambience), 0d));
        Assert.True(budget.Allow(Cue("sfx_two", MixPriority.Ambience), 0d));
        Assert.True(budget.Allow(Cue("sfx_three", MixPriority.Ambience), 0d));
        Assert.False(budget.Allow(Cue("sfx_four", MixPriority.Ambience), 0d));
        Assert.Equal(3, budget.ActiveVoiceCount);
        Assert.Equal(1, budget.DroppedVoiceCount);
    }

    [Fact]
    public void Budget_CriticalAlert_TakesTheVoiceFromTheSoftestCue()
    {
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 1);

        Assert.True(budget.Allow(Cue("sfx_ambient", MixPriority.Ambience), 0d));
        Assert.True(budget.Allow(Cue("sfx_alarm", MixPriority.CriticalAlert, AudioKind.Alert), 0d));

        Assert.Equal(1, budget.ActiveVoiceCount);
        Assert.Equal(1, budget.PreemptedVoiceCount);
    }

    [Fact]
    public void Budget_SoftCue_NeverMasksACriticalAlarm()
    {
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 1);

        Assert.True(budget.Allow(Cue("sfx_alarm", MixPriority.CriticalAlert, AudioKind.Alert), 0d));
        Assert.False(budget.Allow(Cue("sfx_ambient", MixPriority.Ambience), 0d));
        Assert.Equal(0, budget.PreemptedVoiceCount);
    }

    [Fact]
    public void Budget_VoicesFreeThemselves_OnceTheLifetimeExpires()
    {
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 1, voiceLifetimeMs: 500d, sameCueCooldownMs: 0d);

        Assert.True(budget.Allow(Cue("sfx_first", MixPriority.Ambience), 0d));
        Assert.False(budget.Allow(Cue("sfx_second", MixPriority.Ambience), 400d));
        Assert.True(budget.Allow(Cue("sfx_second", MixPriority.Ambience), 600d));
    }

    [Fact]
    public void Budget_SameCueTwice_IsTreatedAsSpam_ThenAllowedAfterTheCooldown()
    {
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 6, sameCueCooldownMs: 900d);
        var alarm = Cue("sfx_sla_breach", MixPriority.CriticalAlert, AudioKind.Alert);

        Assert.True(budget.Allow(alarm, 0d));
        Assert.False(budget.Allow(alarm, 300d));
        Assert.True(budget.Allow(alarm, 950d));
    }

    [Fact]
    public void Budget_MusicLoops_BypassThePolyphonyGate()
    {
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 1);

        Assert.True(budget.Allow(new AudioCue("music_a", AudioKind.MusicLoop, MixPriority.MusicBackground), 0d));
        Assert.True(budget.Allow(new AudioCue("music_b", AudioKind.MusicLoop, MixPriority.MusicBackground), 0d));
        Assert.Equal(0, budget.ActiveVoiceCount);
    }

    [Fact]
    public void Budget_Reset_ClearsVoicesAndCooldowns()
    {
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 6, sameCueCooldownMs: 900d);
        var alarm = Cue("sfx_alarm", MixPriority.CriticalAlert, AudioKind.Alert);

        Assert.True(budget.Allow(alarm, 0d));
        Assert.False(budget.Allow(alarm, 100d));

        budget.Reset();

        Assert.Equal(0, budget.ActiveVoiceCount);
        Assert.True(budget.Allow(alarm, 100d));
    }

    [Fact]
    public void Budget_SanitizesOutOfRangeKnobs()
    {
        Assert.Equal(1, new SfxVoiceBudget(maxConcurrentVoices: 0).MaxConcurrentVoices);
        Assert.Equal(SfxVoiceBudget.MaxConcurrentVoicesCeiling, new SfxVoiceBudget(maxConcurrentVoices: 999).MaxConcurrentVoices);
        Assert.Equal(SfxVoiceBudget.DefaultMaxConcurrentVoices, new SfxVoiceBudget().MaxConcurrentVoices);
    }

    [Fact]
    public void Coordinator_CountsDroppedCues_AndStopsTheBudgetFromBlockingUnknownKeys()
    {
        var stub = new AudioStub();
        var budget = new SfxVoiceBudget(maxConcurrentVoices: 1, sameCueCooldownMs: 0d);
        var coordinator = new AudioCoordinator(stub, budget);

        Assert.False(coordinator.Trigger("nope.not.a.cue"));
        Assert.True(coordinator.Trigger(SfxCueTable.SlaBreach));
        Assert.False(coordinator.Trigger(SfxCueTable.SlaBreach));
        Assert.Equal(1, coordinator.DroppedCueCount);
        Assert.Single(stub.Requests);

        coordinator.Advance(800d);
        Assert.True(coordinator.Trigger(SfxCueTable.SlaBreach));
        Assert.Equal(2, stub.Requests.Count);
    }

    [Fact]
    public void Manifest_TracksEveryNewSlaCue_AsAnAssetGap()
    {
        var manifest = new AudioAssetManifest();
        var missing = manifest.MissingCueIds(null);

        Assert.Contains("sfx_sla_deadline_missed", missing, StringComparer.Ordinal);
        Assert.Contains("sfx_sla_breach", missing, StringComparer.Ordinal);
        Assert.Contains("sfx_sla_recovered", missing, StringComparer.Ordinal);
        Assert.Contains("sfx_shared_action_request", missing, StringComparer.Ordinal);
    }

    private static (AudioCoordinator Coordinator, RoundWireBridge Bridge, AudioStub Stub) Wire()
    {
        var objectives = new ObjectiveTracker();
        var bridge = new RoundWireBridge(new RoundFlowModel(), objectives);
        var stub = new AudioStub();
        var coordinator = new AudioCoordinator(stub);

        objectives.OnFeedEntry += entry =>
        {
            var key = FeedAudioRouter.ResolveSfxKey(entry.RefId, entry.Priority == ObjectivePriority.Critical);
            if (key is not null)
            {
                coordinator.Trigger(key);
            }
        };

        return (coordinator, bridge, stub);
    }
}