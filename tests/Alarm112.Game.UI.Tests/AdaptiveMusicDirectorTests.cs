// Adaptive music thresholds per docs/audio/03 (calm <20, rising 20-45,
// overload 45-70, crisis >70 OR critical overdue, end_report at round end).
namespace Alarm112.Game.Scripts.Audio;

public sealed class AdaptiveMusicDirectorTests
{
    [Theory]
    [InlineData(0, RuntimeMusicState.Calm)]
    [InlineData(19, RuntimeMusicState.Calm)]
    [InlineData(20, RuntimeMusicState.Rising)]
    [InlineData(44, RuntimeMusicState.Rising)]
    [InlineData(45, RuntimeMusicState.Overload)]
    [InlineData(70, RuntimeMusicState.Overload)]
    [InlineData(71, RuntimeMusicState.Crisis)]
    [InlineData(100, RuntimeMusicState.Crisis)]
    public void Evaluate_MapsCityPressureToBand(int pressure, RuntimeMusicState expected) =>
        Assert.Equal(expected, AdaptiveMusicDirector.Evaluate(pressure, criticalIncidentOverdue: false, roundEnded: false));

    [Fact]
    public void CriticalOverdue_ForcesCrisis_EvenAtLowPressure() =>
        Assert.Equal(RuntimeMusicState.Crisis, AdaptiveMusicDirector.Evaluate(10, criticalIncidentOverdue: true, roundEnded: false));

    [Fact]
    public void RoundEnded_Wins_OverCrisis() =>
        Assert.Equal(RuntimeMusicState.EndReport, AdaptiveMusicDirector.Evaluate(100, criticalIncidentOverdue: true, roundEnded: true));

    [Fact]
    public void CrisisCue_IsLoopBed_WithDocFades()
    {
        var cue = new AdaptiveMusicDirector().CueFor(RuntimeMusicState.Crisis);
        Assert.Equal(MusicCue.Crisis, cue.Id);
        Assert.Equal(AudioKind.MusicLoop, cue.Kind);
        Assert.InRange(cue.FadeInMs, 250, 600);
        Assert.InRange(cue.FadeOutMs, 200, 500);
    }
}