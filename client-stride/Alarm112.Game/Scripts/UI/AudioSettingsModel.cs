// Audio intent behind the settings overlay (docs/ui/20 settings panel, docs/audio/47 start volume and mute).
//
// The model owns intent only: volume plus mute. The real gain reaches the mixer through
// AudioMixController.SetMasterGain, where mute is master gain 0, so no renderer or audio
// class keeps its own volume thresholds.
namespace Alarm112.Game.Scripts.UI;

/// <summary>Preferences written to the local client settings file between sessions.</summary>
public sealed record AudioSettingsSnapshot(double Volume, bool Muted);

/// <summary>
/// Volume plus mute for the settings overlay. Mute keeps the stored volume so unmuting
/// restores the previous level instead of jumping back to the default.
/// </summary>
public sealed class AudioSettingsModel
{
    public const double DefaultVolume = 1.0;
    public const double VolumeStep = 0.1;

    private double _volume = DefaultVolume;

    public bool Muted { get; private set; }

    public double Volume => _volume;

    /// <summary>The value pushed into AudioMixController.SetMasterGain.</summary>
    public double EffectiveGain => Muted ? 0.0 : _volume;

    public int VolumePercent => (int)Math.Round(_volume * 100.0, MidpointRounding.AwayFromZero);

    public void SetVolume(double volume)
    {
        _volume = Math.Clamp(volume, 0.0, 1.0);
    }

    public void StepVolume(double delta)
    {
        SetVolume(_volume + delta);
    }

    public void ToggleMute()
    {
        Muted = !Muted;
    }

    public void Apply(AudioSettingsSnapshot snapshot)
    {
        Muted = snapshot.Muted;
        SetVolume(snapshot.Volume);
    }

    public AudioSettingsSnapshot Snapshot() => new(_volume, Muted);

    public string StatusText()
    {
        return Muted ? "AUDIO: WYCISZONE" : "AUDIO: GLOSNOSC " + VolumePercent + "%";
    }

    public string MuteLabel()
    {
        return Muted ? "MUTE: WLACZONY" : "MUTE: WYLACZONY";
    }
}