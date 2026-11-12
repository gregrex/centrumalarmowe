// Menu music states per docs/audio/07 + docs/audio/09 (coop lobby needs 2+ real
// players; reward reveal + crisis preview are one-shot stings).
namespace Alarm112.Game.Scripts.Audio;

public sealed class MenuMusicDirectorTests
{
    [Fact]
    public void Default_IsMenuCalm() =>
        Assert.Equal(MenuMusicState.MenuCalm, MenuMusicDirector.Evaluate(coopLobbyOpen: false, activeRealPlayers: 0, endReport: false));

    [Fact]
    public void RewardPopup_Wins_EvenWhenEndReport() =>
        Assert.Equal(MenuMusicState.RewardReveal, MenuMusicDirector.Evaluate(coopLobbyOpen: false, activeRealPlayers: 0, endReport: true, rewardPopup: true));

    [Fact]
    public void EndReport_IsPostRoundDebrief() =>
        Assert.Equal(MenuMusicState.PostRoundDebrief, MenuMusicDirector.Evaluate(coopLobbyOpen: false, activeRealPlayers: 3, endReport: true));

    [Fact]
    public void CoopLobby_TwoRealPlayers_PlaysLobbyLoop() =>
        Assert.Equal(MenuMusicState.CoopLobby, MenuMusicDirector.Evaluate(coopLobbyOpen: true, activeRealPlayers: 2, endReport: false));

    [Fact]
    public void CoopLobby_SingleRealPlayer_StaysCalm() =>
        Assert.Equal(MenuMusicState.MenuCalm, MenuMusicDirector.Evaluate(coopLobbyOpen: true, activeRealPlayers: 1, endReport: false));

    [Fact]
    public void AlertActive_PlaysMenuTension() =>
        Assert.Equal(MenuMusicState.MenuTension, MenuMusicDirector.Evaluate(coopLobbyOpen: false, activeRealPlayers: 0, endReport: false, alertActive: true));

    [Fact]
    public void RewardRevealCue_IsOneShotSting()
    {
        var cue = new MenuMusicDirector().CueFor(MenuMusicState.RewardReveal);
        Assert.Equal(AudioKind.MusicSting, cue.Kind);
        Assert.True(cue.OneShot);
    }

    [Fact]
    public void CrisisPreviewCue_UsesPreviewStingId() =>
        Assert.Equal(MusicCue.CrisisPreview, new MenuMusicDirector().CueFor(MenuMusicState.CrisisPreview).Id);
}