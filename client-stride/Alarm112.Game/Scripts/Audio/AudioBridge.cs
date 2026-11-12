// Audio bridge abstraction + the headless stub used until real assets exist.
// AGENTS.md rule 7: when audio is missing, create stubs and mark integration points.
//
// Integration point: the Stride side swaps AudioStub for a Stride.Audio bridge in
// client-stride/Alarm112.Windows/StrideHudRenderSystem.cs.
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.Audio;

public enum AudioOperation
{
    Music,
    Sfx,
    Stop,
}

public sealed record AudioRequest(AudioOperation Operation, AudioCue Cue);

public interface IAudioBridge
{
    void PlaySfx(AudioCue cue);
    void SwitchMusic(AudioCue cue);
    void StopAll();
}

/// <summary>Records every request so tests + the debug HUD can see the cue stream.</summary>
public sealed class AudioStub : IAudioBridge
{
    private readonly List<AudioRequest> _requests = new();

    public IReadOnlyList<AudioRequest> Requests => _requests;

    public void PlaySfx(AudioCue cue)
    {
        if (cue is not null)
        {
            _requests.Add(new AudioRequest(AudioOperation.Sfx, cue));
        }
    }

    public void SwitchMusic(AudioCue cue)
    {
        if (cue is not null)
        {
            _requests.Add(new AudioRequest(AudioOperation.Music, cue));
        }
    }

    public void StopAll() => _requests.Add(new AudioRequest(AudioOperation.Stop, AudioCue.StopMarker));

    public void Clear() => _requests.Clear();
}