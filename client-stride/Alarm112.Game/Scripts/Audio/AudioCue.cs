// Audio cue model for the adaptive soundtrack + SFX layers.
// Source of truth: docs/audio/01 (layers), docs/audio/03 (states + mix priority),
// docs/audio/07 (menu states), docs/audio/09 (cue ids + fades).
//
// Engine-free on purpose: the Stride side
// (client-stride/Alarm112.Windows/StrideHudRenderSystem.cs) feeds these cues into an
// IAudioBridge. Keeping the cue model free of Stride.Audio lets the adaptive logic run
// headless in tests.
namespace Alarm112.Game.Scripts.Audio;

public enum AudioKind
{
    MusicLoop,
    MusicSting,
    Sfx,
    Alert,
    Voice,
    Ambience,
}

/// <summary>Mix precedence (docs/audio/03: 1 critical alert .. 5 ambience).</summary>
public enum MixPriority
{
    CriticalAlert = 1,
    DispatchConfirm = 2,
    Reconnect = 3,
    MusicBackground = 4,
    Ambience = 5,
}

public sealed record AudioCue(
    string Id,
    AudioKind Kind,
    MixPriority Priority,
    int FadeInMs = 0,
    int FadeOutMs = 0,
    bool OneShot = false,
    bool Vibrate = false)
{
    /// <summary>A looping bed with the doc-mandated fades (250-600 in, 200-500 out).</summary>
    public static AudioCue Loop(string id) =>
        new(id, AudioKind.MusicLoop, MixPriority.MusicBackground, FadeInMs: 450, FadeOutMs: 350);

    /// <summary>A one-shot musical sting that sits above the bed.</summary>
    public static AudioCue Sting(string id) =>
        new(id, AudioKind.MusicSting, MixPriority.CriticalAlert, FadeInMs: 0, FadeOutMs: 300, OneShot: true);

    /// <summary>Sentinel used by the bridge to cut the current bed/loop.</summary>
    public static readonly AudioCue StopMarker =
        new("__stop__", AudioKind.Sfx, MixPriority.Ambience, OneShot: true);
}