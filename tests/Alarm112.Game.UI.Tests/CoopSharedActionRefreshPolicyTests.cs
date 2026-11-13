// Tempo odświeżania kolejki wspólnych akcji w trakcie dyżuru.
//
// Silnik nadaje envelope "session.shared-action.*" natychmiast, więc PULL GET jest tylko
// korektą po rejoin/bootstrap. Testy pilnują, żeby klient nie zalewał kolejki ani nie
// zostawiał na ekranie zamrożonego stanu (docs/implementation/62_COOP_SHARED_ACTIONS.md).
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class CoopSharedActionRefreshPolicyTests
{
    [Fact]
    public void Poll_FiresOnlyOnceTheCorrectionWindowHasPassed()
    {
        Assert.False(CoopSharedActionRefreshPolicy.ShouldPoll(0.4, true));
        Assert.False(CoopSharedActionRefreshPolicy.ShouldPoll(CoopSharedActionRefreshPolicy.PollIntervalSeconds - 0.01, true));
        Assert.True(CoopSharedActionRefreshPolicy.ShouldPoll(CoopSharedActionRefreshPolicy.PollIntervalSeconds, true));
    }

    [Fact]
    public void Poll_IsSilent_WhileNoRoundIsRunning()
    {
        Assert.False(CoopSharedActionRefreshPolicy.ShouldPoll(600.0, false));
    }

    [Fact]
    public void Envelope_Justifies_A_Shorter_Correction_Window()
    {
        Assert.Equal(CoopSharedActionRefreshPolicy.EnvelopeCorrectionSeconds, CoopSharedActionRefreshPolicy.NextIntervalSeconds(true));
        Assert.Equal(CoopSharedActionRefreshPolicy.PollIntervalSeconds, CoopSharedActionRefreshPolicy.NextIntervalSeconds(false));
        Assert.True(CoopSharedActionRefreshPolicy.EnvelopeCorrectionSeconds < CoopSharedActionRefreshPolicy.PollIntervalSeconds);
    }

    [Fact]
    public void Clamp_Blocks_Http_Loops_But_Keeps_Sane_Slowdowns()
    {
        Assert.Equal(CoopSharedActionRefreshPolicy.PollIntervalSeconds, CoopSharedActionRefreshPolicy.ClampInterval(0.1));
        Assert.Equal(CoopSharedActionRefreshPolicy.PollIntervalSeconds, CoopSharedActionRefreshPolicy.ClampInterval(0.0));
        Assert.Equal(CoopSharedActionRefreshPolicy.PollIntervalSeconds, CoopSharedActionRefreshPolicy.ClampInterval(-3.0));
        Assert.Equal(6.0, CoopSharedActionRefreshPolicy.ClampInterval(6.0));
    }

    [Fact]
    public void Window_Is_Slower_Than_Lobby_Poll_Yet_Well_Inside_The_Action_Timeout()
    {
        Assert.True(CoopSharedActionRefreshPolicy.PollIntervalSeconds >= CoopLobbyRefreshPolicy.PollIntervalSeconds, "queue poll must not out-run the lobby roster");
        Assert.True(CoopSharedActionRefreshPolicy.PollIntervalSeconds < CoopSharedActionModel.TimeoutSeconds, "state is refreshed before a shared action can expire unseen");
    }
}
