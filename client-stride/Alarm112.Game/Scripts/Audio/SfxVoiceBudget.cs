// Polyphony gate for one-shot SFX: how many alarm/confirm blips may sound at once, how long
// each one holds a voice, and which cue wins when the pool is full.
// Source of truth: docs/audio/03 (mix priority 1 critical alert .. 5 ambience), docs/audio/05
// (a critical alarm must never be masked by a softer cue), docs/audio/60 (audio must support
// decisions instead of drowning them).
//
// docs/audio gives no voice length and no cooldown number, so both stay constructor
// parameters with named defaults (docs/implementation/55_SLA_FEED_AUDIO.md, same pattern as
// AudioMixController.DefaultDuckHoldMs). AudioCoordinator advances the clock through Advance().
using System;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.Audio;

public sealed class SfxVoiceBudget
{
    /// <summary>Phones only have room for a handful of blips before the mix turns to mud.</summary>
    public const int DefaultMaxConcurrentVoices = 6;

    /// <summary>Safety net so a lost cue release cannot leak a voice forever.</summary>
    public const double DefaultVoiceLifetimeMs = 700.0;

    /// <summary>Repeats of the same cue inside this window are swallowed as alarm spam.</summary>
    public const double DefaultSameCueCooldownMs = 900.0;

    public const int MaxConcurrentVoicesCeiling = 16;

    private readonly int _maxVoices;
    private readonly double _voiceLifetimeMs;
    private readonly double _sameCueCooldownMs;
    private readonly Dictionary<string, ActiveVoice> _active = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _lastPlayedMs = new(StringComparer.Ordinal);

    public SfxVoiceBudget(
        int maxConcurrentVoices = DefaultMaxConcurrentVoices,
        double voiceLifetimeMs = DefaultVoiceLifetimeMs,
        double sameCueCooldownMs = DefaultSameCueCooldownMs)
    {
        _maxVoices = maxConcurrentVoices < 1 ? 1 : (maxConcurrentVoices > MaxConcurrentVoicesCeiling ? MaxConcurrentVoicesCeiling : maxConcurrentVoices);
        _voiceLifetimeMs = voiceLifetimeMs < 0d ? 0d : voiceLifetimeMs;
        _sameCueCooldownMs = sameCueCooldownMs < 0d ? 0d : sameCueCooldownMs;
    }

    public int MaxConcurrentVoices => _maxVoices;

    public int ActiveVoiceCount => _active.Count;

    public int DroppedVoiceCount { get; private set; }

    public int PreemptedVoiceCount { get; private set; }

    /// <summary>
    /// true when the cue may start a voice. Loops bypass the gate because the coordinator
    /// already dedupes beds. A stronger cue takes the voice from the weakest active one.
    /// </summary>
    public bool Allow(AudioCue cue, double nowMs)
    {
        if (cue is null || cue.Kind == AudioKind.MusicLoop)
        {
            return true;
        }

        ReleaseFinished(nowMs);

        if (_lastPlayedMs.TryGetValue(cue.Id, out var lastPlayed) && nowMs - lastPlayed < _sameCueCooldownMs)
        {
            DroppedVoiceCount++;
            return false;
        }

        if (_active.Count >= _maxVoices && !TryPreemptWeakest(cue))
        {
            DroppedVoiceCount++;
            return false;
        }

        _active[cue.Id] = new ActiveVoice(cue.Priority, nowMs + _voiceLifetimeMs);
        _lastPlayedMs[cue.Id] = nowMs;
        return true;
    }

    /// <summary>Frees voices whose lifetime expired; the bridge has no release callback yet.</summary>
    public void ReleaseFinished(double nowMs)
    {
        List<string>? finished = null;
        foreach (var pair in _active)
        {
            if (pair.Value.EndsAtMs <= nowMs)
            {
                finished ??= new List<string>();
                finished.Add(pair.Key);
            }
        }

        if (finished is null)
        {
            return;
        }

        foreach (var cueId in finished)
        {
            _active.Remove(cueId);
        }
    }

    public void Reset()
    {
        _active.Clear();
        _lastPlayedMs.Clear();
    }

    private bool TryPreemptWeakest(AudioCue cue)
    {
        string weakestCueId = string.Empty;
        MixPriority weakestPriority = 0;
        foreach (var pair in _active)
        {
            // MixPriority is 1 (critical) .. 5 (ambience), so the largest value is the softest.
            if (pair.Value.Priority > weakestPriority)
            {
                weakestPriority = pair.Value.Priority;
                weakestCueId = pair.Key;
            }
        }

        if (weakestCueId.Length == 0 || cue.Priority >= weakestPriority)
        {
            return false;
        }

        _active.Remove(weakestCueId);
        PreemptedVoiceCount++;
        return true;
    }

    private readonly record struct ActiveVoice(MixPriority Priority, double EndsAtMs);
}