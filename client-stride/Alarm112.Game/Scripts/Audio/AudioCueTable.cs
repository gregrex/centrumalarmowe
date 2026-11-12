// Named cue ids for the adaptive music beds and the SFX matrix.
// Source of truth: docs/audio/01 (shift layers), docs/audio/02 (SFX matrix),
// docs/audio/07 (menu states), docs/audio/09 (cue ids).
using System;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.Audio;

/// <summary>Music bed / sting ids per docs/audio/01 + docs/audio/09.</summary>
public static class MusicCue
{
    public const string IdleShift = "music_idle_shift";
    public const string BusyShift = "music_busy_shift";
    public const string Escalation = "music_escalation";
    public const string Crisis = "music_crisis";
    public const string Aftermath = "music_aftermath";
    public const string MenuCalm = "menu_calm_loop";
    public const string MenuTension = "menu_tension_loop";
    public const string CoopLobby = "coop_lobby_loop";
    public const string RewardReveal = "reward_reveal_sting";
    public const string Debrief = "debrief_loop";
    public const string CrisisPreview = "escalation_preview_sting";
}

/// <summary>SFX key -> cue map (docs/audio/02 critical/info matrix, docs/audio/03 mix).</summary>
public static class SfxCueTable
{
    public const string NewCriticalIncident = "incident.new.critical";
    public const string NewMediumIncident = "incident.new.medium";
    public const string RoleLost = "role.lost";
    public const string Blackout = "system.blackout";
    public const string TimerLastMinute = "timer.last_minute";
    public const string BotTakeover = "session.bot_takeover";
    public const string Reconnect = "session.reconnect";
    public const string DispatchConfirm = "dispatch.confirm";
    public const string DispatchReject = "dispatch.reject";
    public const string UnitArrival = "unit.arrival";
    public const string IncidentClosed = "incident.closed";
    public const string SystemLoadRise = "system.load_rise";
    public const string SlaDeadlineMissed = "incident.sla.deadline_missed";
    public const string SlaBreach = "incident.sla.breach";
    public const string SlaRecovered = "incident.sla.recovered";
    public const string SharedActionRequest = "shared.action.request";

    private static readonly Dictionary<string, AudioCue> Cues = new(StringComparer.OrdinalIgnoreCase)
    {
        [NewCriticalIncident] = new AudioCue("sfx_alarm_three_tone", AudioKind.Alert, MixPriority.CriticalAlert, Vibrate: true),
        [RoleLost] = new AudioCue("sfx_role_lost", AudioKind.Alert, MixPriority.CriticalAlert, Vibrate: true),
        [Blackout] = new AudioCue("sfx_blackout", AudioKind.Alert, MixPriority.CriticalAlert, Vibrate: true),
        [TimerLastMinute] = new AudioCue("sfx_timer_last_minute", AudioKind.Alert, MixPriority.CriticalAlert),
        [NewMediumIncident] = new AudioCue("sfx_medium_incident", AudioKind.Sfx, MixPriority.DispatchConfirm),
        [DispatchConfirm] = new AudioCue("sfx_dispatch_confirm", AudioKind.Sfx, MixPriority.DispatchConfirm),
        [DispatchReject] = new AudioCue("sfx_dispatch_reject", AudioKind.Sfx, MixPriority.DispatchConfirm),
        [BotTakeover] = new AudioCue("sfx_bot_takeover", AudioKind.Voice, MixPriority.Reconnect),
        [Reconnect] = new AudioCue("sfx_reconnect", AudioKind.Voice, MixPriority.Reconnect),
        [UnitArrival] = new AudioCue("sfx_unit_arrival", AudioKind.Sfx, MixPriority.Ambience),
        [IncidentClosed] = new AudioCue("sfx_incident_closed", AudioKind.Sfx, MixPriority.Ambience),
        [SystemLoadRise] = new AudioCue("sfx_system_load_rise", AudioKind.Sfx, MixPriority.Ambience),
        [SlaDeadlineMissed] = new AudioCue("sfx_sla_deadline_missed", AudioKind.Alert, MixPriority.CriticalAlert, Vibrate: true),
        [SlaBreach] = new AudioCue("sfx_sla_breach", AudioKind.Alert, MixPriority.CriticalAlert, Vibrate: true),
        [SlaRecovered] = new AudioCue("sfx_sla_recovered", AudioKind.Sfx, MixPriority.DispatchConfirm),
        [SharedActionRequest] = new AudioCue("sfx_shared_action_request", AudioKind.Alert, MixPriority.DispatchConfirm),
    };

    public static AudioCue? Resolve(string key) =>
        key is not null && Cues.TryGetValue(key, out var cue) ? cue : null;

    public static IReadOnlyCollection<string> KnownKeys => Cues.Keys;
}