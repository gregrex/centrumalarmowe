// Menu music director: picks the loop/sting for each menu screen.
// Source of truth: docs/audio/07 (states), docs/audio/09 (coop_lobby only when 2+ real
// players; reward reveal + crisis preview are stings, others loops).
namespace Alarm112.Game.Scripts.Audio;

public enum MenuMusicState
{
    MenuCalm,
    MenuTension,
    CoopLobby,
    RewardReveal,
    PostRoundDebrief,
    CrisisPreview,
}

public sealed class MenuMusicDirector
{
    public static MenuMusicState Evaluate(
        bool coopLobbyOpen,
        int activeRealPlayers,
        bool endReport,
        bool rewardPopup = false,
        bool crisisPreview = false,
        bool alertActive = false)
    {
        if (rewardPopup)
        {
            return MenuMusicState.RewardReveal;
        }

        if (endReport)
        {
            return MenuMusicState.PostRoundDebrief;
        }

        if (coopLobbyOpen && activeRealPlayers >= 2)
        {
            return MenuMusicState.CoopLobby;
        }

        if (crisisPreview)
        {
            return MenuMusicState.CrisisPreview;
        }

        if (alertActive)
        {
            return MenuMusicState.MenuTension;
        }

        return MenuMusicState.MenuCalm;
    }

    public AudioCue CueFor(MenuMusicState state) => state switch
    {
        MenuMusicState.MenuCalm => AudioCue.Loop(MusicCue.MenuCalm),
        MenuMusicState.MenuTension => AudioCue.Loop(MusicCue.MenuTension),
        MenuMusicState.CoopLobby => AudioCue.Loop(MusicCue.CoopLobby),
        MenuMusicState.PostRoundDebrief => AudioCue.Loop(MusicCue.Debrief),
        MenuMusicState.RewardReveal => AudioCue.Sting(MusicCue.RewardReveal),
        MenuMusicState.CrisisPreview => AudioCue.Sting(MusicCue.CrisisPreview),
        _ => AudioCue.Loop(MusicCue.MenuCalm),
    };
}