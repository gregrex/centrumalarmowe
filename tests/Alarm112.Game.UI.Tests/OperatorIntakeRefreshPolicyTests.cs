// Kadencja odswiezania panelu zgloszen operatora (docs/implementation/66_OPERATOR_INTAKE_PANEL.md):
// korekcyjny PULL co 7 s na dyzurze i 0,5 s zaraz po envelope z deltami sesji. To najwolniejszy
// z czterech feedow HUD, bo migawka operatora zmienia sie rzadziej niz kolejki akcji i jednostek.
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.Tests;

public class OperatorIntakeRefreshPolicyTests
{
    [Fact]
    public void ShouldPoll_OnlyWhileTheSessionIsJoined_AndAfterTheWindow()
    {
        Assert.False(OperatorIntakeRefreshPolicy.ShouldPoll(6.9, true));
        Assert.True(OperatorIntakeRefreshPolicy.ShouldPoll(7.0, true));
        Assert.False(OperatorIntakeRefreshPolicy.ShouldPoll(120.0, false));
    }

    [Fact]
    public void NextInterval_ShortensRightAfterTheEnvelope()
    {
        Assert.Equal(OperatorIntakeRefreshPolicy.EnvelopeCorrectionSeconds, OperatorIntakeRefreshPolicy.NextIntervalSeconds(true));
        Assert.Equal(OperatorIntakeRefreshPolicy.PollIntervalSeconds, OperatorIntakeRefreshPolicy.NextIntervalSeconds(false));
    }

    [Fact]
    public void ClampInterval_RefusesZero_AndAnythingBelowTheCorrectionFloor()
    {
        Assert.Equal(OperatorIntakeRefreshPolicy.PollIntervalSeconds, OperatorIntakeRefreshPolicy.ClampInterval(-1));
        Assert.Equal(OperatorIntakeRefreshPolicy.PollIntervalSeconds, OperatorIntakeRefreshPolicy.ClampInterval(0));
        Assert.Equal(OperatorIntakeRefreshPolicy.PollIntervalSeconds, OperatorIntakeRefreshPolicy.ClampInterval(0.4));
        Assert.Equal(9.0, OperatorIntakeRefreshPolicy.ClampInterval(9.0));
    }

    [Fact]
    public void PollWindow_IsTheSlowestOfTheFourHudFeeds()
    {
        Assert.Equal(7.0, OperatorIntakeRefreshPolicy.PollIntervalSeconds);
        Assert.True(CoopSharedActionRefreshPolicy.PollIntervalSeconds < DispatchRefreshPolicy.PollIntervalSeconds);
        Assert.True(DispatchRefreshPolicy.PollIntervalSeconds < BotFillRefreshPolicy.PollIntervalSeconds);
        Assert.True(BotFillRefreshPolicy.PollIntervalSeconds < OperatorIntakeRefreshPolicy.PollIntervalSeconds);
    }

    [Fact]
    public void CorrectionFloor_MatchesTheOtherHudFeeds()
    {
        Assert.Equal(DispatchRefreshPolicy.EnvelopeCorrectionSeconds, OperatorIntakeRefreshPolicy.EnvelopeCorrectionSeconds);
        Assert.Equal(BotFillRefreshPolicy.EnvelopeCorrectionSeconds, OperatorIntakeRefreshPolicy.EnvelopeCorrectionSeconds);
    }
}
