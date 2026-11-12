// Mix stage for the adaptive soundtrack: bed crossfade, priority ducking, master gain.
// Source of truth: docs/audio/03 (mix priority 1..5), docs/audio/09 (fade in 250-600 ms,
// fade out 200-500 ms), docs/audio/22 (a critical alarm lowers the ambience by 5 dB),
// docs/audio/60 (music must never cover decisions or action feedback).
//
// Engine-free on purpose: the Stride bridge
// (client-stride/Alarm112.Windows/StrideAudioBridge.cs) only pushes the gains computed
// here into Stride.Audio.SoundInstance.Volume, so the mix rules stay testable headless.
using System;

namespace Alarm112.Game.Scripts.Audio;

public sealed class AudioMixController
{
    /// <summary>docs/audio/22: a critical alarm lowers the bed by 5 dB = 0.5623 linear.</summary>
    public const float CriticalAlertDuckGain = 0.5623f;

    /// <summary>
    /// How long a one-shot cue keeps the bed ducked. docs/audio has no number for this, so it
    /// stays a parameter to balance once the real wav/ogg/mp3 assets land (docs/audio/60).
    /// </summary>
    public const double DefaultDuckHoldMs = 1200.0;

    /// <summary>Clamps one step so an alt-tab spike cannot skip a whole fade.</summary>
    public const double MaxStepMs = 250.0;

    private readonly double _duckHoldMs;
    private AudioCue? _bed;
    private AudioCue? _outgoingBed;
    private double _fadeElapsedMs;
    private double _duckElapsedMs;
    private MixPriority? _duckedBy;
    private float _masterGain = 1f;

    public AudioMixController(double duckHoldMs = DefaultDuckHoldMs)
    {
        _duckHoldMs = duckHoldMs < 0d ? 0d : duckHoldMs;
    }

    public string? CurrentBedCueId => _bed?.Id;

    public string? OutgoingBedCueId => _outgoingBed?.Id;

    public bool IsMusicTransitioning => _outgoingBed is not null;

    public bool IsDucked => _duckedBy is not null;

    public float MasterGain => _masterGain;

    /// <summary>Gain of the incoming bed; 0 before its fade-in moves.</summary>
    public float CurrentMusicGain
    {
        get
        {
            if (_bed is null)
            {
                return 0f;
            }

            if (_outgoingBed is null)
            {
                return 1f;
            }

            return _bed.FadeInMs <= 0 ? 1f : (float)Math.Min(1d, _fadeElapsedMs / _bed.FadeInMs);
        }
    }

    /// <summary>Gain of the bed being replaced; 0 once its fade-out finished.</summary>
    public float OutgoingMusicGain
    {
        get
        {
            if (_outgoingBed is null)
            {
                return 0f;
            }

            return _outgoingBed.FadeOutMs <= 0
                ? 0f
                : (float)Math.Max(0d, 1d - _fadeElapsedMs / _outgoingBed.FadeOutMs);
        }
    }

    /// <summary>
    /// docs/audio/22 gives one number: -5 dB under a critical alarm. docs/audio/03 ranks
    /// priorities 2-3 above the beds but leaves their duck depth unspecified, so only the
    /// critical band ducks until the mix pass has real assets.
    /// </summary>
    public float DuckGain => _duckedBy switch
    {
        MixPriority.CriticalAlert => CriticalAlertDuckGain,
        _ => 1f,
    };

    /// <summary>The value the bridge pushes into the live bed voice.</summary>
    public float EffectiveMusicGain => CurrentMusicGain * DuckGain * _masterGain;

    /// <summary>The value the bridge pushes into the leaving voice; it is not ducked.</summary>
    public float EffectiveOutgoingGain => OutgoingMusicGain * _masterGain;

    /// <summary>docs/audio/47 checks start volume and mute: mute is master gain 0.</summary>
    public void SetMasterGain(float gain)
    {
        _masterGain = gain switch
        {
            < 0f => 0f,
            > 1f => 1f,
            _ => gain,
        };
    }

    public void RequestCue(AudioCue cue)
    {
        if (cue is null)
        {
            return;
        }

        if (cue.Id == AudioCue.StopMarker.Id)
        {
            StopAll();
            return;
        }

        if (cue.Kind == AudioKind.MusicLoop)
        {
            if (_bed is not null && _bed.Id == cue.Id)
            {
                return;
            }

            _outgoingBed = _bed;
            _bed = cue;
            _fadeElapsedMs = 0d;
            return;
        }

        StartDuck(cue);
    }

    public void Advance(double elapsedMs)
    {
        if (elapsedMs <= 0d)
        {
            return;
        }

        var step = elapsedMs > MaxStepMs ? MaxStepMs : elapsedMs;

        if (_outgoingBed is not null)
        {
            _fadeElapsedMs += step;
            var span = Math.Max(_bed!.FadeInMs, Math.Max(_outgoingBed.FadeOutMs, 0));
            if (span <= 0 || _fadeElapsedMs >= span)
            {
                _outgoingBed = null;
                _fadeElapsedMs = 0d;
            }
        }

        if (_duckedBy is not null)
        {
            _duckElapsedMs += step;
            if (_duckElapsedMs >= _duckHoldMs)
            {
                _duckedBy = null;
                _duckElapsedMs = 0d;
            }
        }
    }

    public void StopAll()
    {
        _bed = null;
        _outgoingBed = null;
        _fadeElapsedMs = 0d;
        _duckedBy = null;
        _duckElapsedMs = 0d;
    }

    private void StartDuck(AudioCue cue)
    {
        if (cue.Priority > MixPriority.Reconnect)
        {
            return;
        }

        _duckedBy = cue.Priority;
        _duckElapsedMs = 0d;
    }
}
