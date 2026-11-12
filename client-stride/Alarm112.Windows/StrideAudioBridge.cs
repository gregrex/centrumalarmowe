// Stride.Audio bridge: turns the engine-free mix decisions into live SoundInstance voices.
// Source of truth: docs/audio/03 (mix priority 1..5), docs/audio/09 (fade in 250-600 ms,
// fade out 200-500 ms), docs/audio/22 (a critical alarm lowers the bed by 5 dB),
// docs/audio/55 + AGENTS.md rule 7 (a missing asset stays silent and logged, never fatal).
//
// Integration points:
// - Assets/Audio/<cue id>.wav|.ogg|.mp3 do not exist yet, so AudioAssetManifest gates every
//   load; a cue without a file never reaches Game.Content.Load and no exception is possible.
// - A file on disk is not enough: the cue must also be registered in the Stride asset pipeline
//   (docs/art/23 pattern), otherwise the loader reports a missing address in the game log.
// - One-shot SFX use the mix ducking only; a real SFX voice pool needs the final asset pack.
using Alarm112.Game.Scripts.Audio;
using Stride.Audio;
using System;
using System.Collections.Generic;
using System.Runtime.Versioning;

namespace Alarm112.Windows;

/// <summary>Owns the music bed voices and pushes AudioMixController gains into them.</summary>
[SupportedOSPlatform("windows7.0")]
internal sealed class StrideAudioBridge : IAudioBridge
{
    private const int MaxLogEntries = 16;

    private readonly Stride.Engine.Game? _game;
    private readonly AudioMixController _mix;
    private readonly AudioAssetManifest _manifest = new();
    private readonly Dictionary<string, SoundInstance> _voices = new(StringComparer.Ordinal);
    private readonly List<string> _log = new();

    private string? _assetRoot = AppContext.BaseDirectory;

    public StrideAudioBridge(Stride.Engine.Game? game, AudioMixController mix)
    {
        _game = game;
        _mix = mix ?? throw new ArgumentNullException(nameof(mix));
    }

    public AudioMixController Mix => _mix;

    public string Status { get; private set; } = "audio: idle";

    public IReadOnlyList<string> Log => _log;

    public int VoiceCount => _voices.Count;

    public int MissingAssetCount { get; private set; }

    public void SetAssetRootFolder(string? rootFolder) => _assetRoot = rootFolder;

    public void PlaySfx(AudioCue cue)
    {
        if (cue is null)
        {
            return;
        }

        _mix.RequestCue(cue);
        Status = "sfx queued: " + cue.Id;
        Note(Status);
    }

    public void SwitchMusic(AudioCue cue)
    {
        if (cue is null)
        {
            return;
        }

        _mix.RequestCue(cue);
        StartBed(cue);
    }

    /// <summary>Frame step: fade/duck bookkeeping first, then the gains, then the voice cleanup.</summary>
    public void Advance(double elapsedMs)
    {
        _mix.Advance(elapsedMs);
        ApplyGains();
        RetireFinishedBeds();
    }

    public void StopAll()
    {
        _mix.StopAll();
        foreach (var voice in _voices.Values)
        {
            voice.Stop();
        }

        _voices.Clear();
        Status = "audio: stopped";
        Note(Status);
    }

    private void StartBed(AudioCue cue)
    {
        if (!_manifest.TryResolve(cue.Id, out var url))
        {
            Status = "audio: no asset address for " + cue.Id;
            Note(Status);
            return;
        }

        if (_manifest.ResolveExisting(cue.Id, _assetRoot) is null)
        {
            MissingAssetCount++;
            Status = "audio: missing asset " + url;
            Note(Status);
            return;
        }

        if (_game is null)
        {
            Status = "audio: no game instance for " + cue.Id;
            Note(Status);
            return;
        }

        var sound = _game.Content.Load<Sound>(url);
        if (sound is null)
        {
            MissingAssetCount++;
            Status = "audio: content load returned null for " + url;
            Note(Status);
            return;
        }

        var voice = sound.CreateInstance();
        voice.Volume = 0f;
        voice.Play();
        _voices[cue.Id] = voice;
        Status = "audio: bed " + cue.Id;
        Note(Status);
    }

    private void ApplyGains()
    {
        if (_mix.CurrentBedCueId is { } current && _voices.TryGetValue(current, out var incoming))
        {
            incoming.Volume = _mix.EffectiveMusicGain;
        }

        if (_mix.OutgoingBedCueId is { } outgoing && _voices.TryGetValue(outgoing, out var leaving))
        {
            leaving.Volume = _mix.EffectiveOutgoingGain;
        }
    }

    private void RetireFinishedBeds()
    {
        if (_mix.IsMusicTransitioning)
        {
            return;
        }

        var keep = _mix.CurrentBedCueId;
        List<string>? retiring = null;
        foreach (var cueId in _voices.Keys)
        {
            if (!string.Equals(cueId, keep, StringComparison.Ordinal))
            {
                retiring ??= new List<string>();
                retiring.Add(cueId);
            }
        }

        if (retiring is null)
        {
            return;
        }

        foreach (var cueId in retiring)
        {
            _voices[cueId].Stop();
            _voices.Remove(cueId);
        }
    }

    private void Note(string message)
    {
        _log.Add(message);
        while (_log.Count > MaxLogEntries)
        {
            _log.RemoveAt(0);
        }
    }
}
