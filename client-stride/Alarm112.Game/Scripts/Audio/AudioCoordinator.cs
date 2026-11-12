// Facade the UI/Stride layer calls; it keeps the music bed deduped and routes SFX.
// The coordinator is the single entry point so the HUD and menu never switch beds twice.
// SFX pass the SfxVoiceBudget gate (docs/audio/03 + docs/audio/05 + docs/implementation/55),
// which needs a clock: the Stride loop calls Advance() next to the bridge advance.
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.Audio;

public sealed class AudioCoordinator
{
    private readonly IAudioBridge _bridge;
    private readonly List<AudioRequest> _noBridgeSink = new();
    private readonly SfxVoiceBudget _budget;
    private string? _currentMusicCueId;
    private double _clockMs;

    public AudioCoordinator(IAudioBridge bridge, SfxVoiceBudget? budget = null)
    {
        _bridge = bridge ?? new RecordingBridge(_noBridgeSink);
        _budget = budget ?? new SfxVoiceBudget();
    }

    public SfxVoiceBudget VoiceBudget => _budget;

    public double ClockMs => _clockMs;

    /// <summary>SFX swallowed by the voice budget; debug HUD + telemetry read this.</summary>
    public int DroppedCueCount => _budget.DroppedVoiceCount;

    public MenuMusicDirector Menu { get; } = new();

    public AdaptiveMusicDirector Runtime { get; } = new();

    public string? CurrentMusicCueId => _currentMusicCueId;

    public void ApplyMenu(MenuMusicState state) => SwitchMusic(Menu.CueFor(state));

    public void ApplyRuntime(int cityPressure, bool criticalIncidentOverdue, bool roundEnded) =>
        SwitchMusic(Runtime.CueFor(AdaptiveMusicDirector.Evaluate(cityPressure, criticalIncidentOverdue, roundEnded)));

    /// <summary>Drives the voice budget cooldowns; callers pass elapsed milliseconds.</summary>
    public void Advance(double elapsedMs)
    {
        if (elapsedMs > 0d)
        {
            _clockMs += elapsedMs;
        }
    }

    /// <summary>Returns false for unknown keys and for cues the voice budget dropped.</summary>
    public bool Trigger(string sfxKey)
    {
        var cue = SfxCueTable.Resolve(sfxKey);
        if (cue is null)
        {
            return false;
        }

        if (!_budget.Allow(cue, _clockMs))
        {
            return false;
        }

        _bridge.PlaySfx(cue);
        return true;
    }

    public void StopAll()
    {
        _currentMusicCueId = null;
        _budget.Reset();
        _bridge.StopAll();
    }

    private void SwitchMusic(AudioCue cue)
    {
        if (_currentMusicCueId == cue.Id)
        {
            return;
        }

        _currentMusicCueId = cue.Id;
        _bridge.SwitchMusic(cue);
    }

    private sealed class RecordingBridge : IAudioBridge
    {
        private readonly List<AudioRequest> _sink;

        public RecordingBridge(List<AudioRequest> sink) => _sink = sink;

        public void PlaySfx(AudioCue cue) => _sink.Add(new AudioRequest(AudioOperation.Sfx, cue));

        public void SwitchMusic(AudioCue cue) => _sink.Add(new AudioRequest(AudioOperation.Music, cue));

        public void StopAll() => _sink.Add(new AudioRequest(AudioOperation.Stop, AudioCue.StopMarker));
    }
}