// Runtime music director: maps live round state to a music bed.
// Source of truth: docs/audio/03 (calm <20, rising 20-45, overload 45-70,
// crisis >70 OR a critical incident overdue, end_report at round end).
namespace Alarm112.Game.Scripts.Audio;

public enum RuntimeMusicState
{
    Calm,
    Rising,
    Overload,
    Crisis,
    EndReport,
}

public sealed class AdaptiveMusicDirector
{
    public const int RisingAt = 20;
    public const int OverloadAt = 45;
    public const int CrisisAt = 70;

    public static RuntimeMusicState Evaluate(int cityPressure, bool criticalIncidentOverdue, bool roundEnded)
    {
        if (roundEnded)
        {
            return RuntimeMusicState.EndReport;
        }

        if (cityPressure > CrisisAt || criticalIncidentOverdue)
        {
            return RuntimeMusicState.Crisis;
        }

        if (cityPressure >= OverloadAt)
        {
            return RuntimeMusicState.Overload;
        }

        if (cityPressure >= RisingAt)
        {
            return RuntimeMusicState.Rising;
        }

        return RuntimeMusicState.Calm;
    }

    public AudioCue CueFor(RuntimeMusicState state) => state switch
    {
        RuntimeMusicState.Calm => AudioCue.Loop(MusicCue.IdleShift),
        RuntimeMusicState.Rising => AudioCue.Loop(MusicCue.BusyShift),
        RuntimeMusicState.Overload => AudioCue.Loop(MusicCue.Escalation),
        RuntimeMusicState.Crisis => AudioCue.Loop(MusicCue.Crisis),
        RuntimeMusicState.EndReport => AudioCue.Loop(MusicCue.Aftermath),
        _ => AudioCue.Loop(MusicCue.IdleShift),
    };
}