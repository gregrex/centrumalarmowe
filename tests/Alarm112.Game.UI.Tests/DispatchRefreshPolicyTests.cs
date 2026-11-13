// Pins the dispatch panel refresh cadence (docs/implementation/65_DISPATCH_PANEL.md):
// correction PULL every 5 s on shift, 0.5 s right after the action envelope - between the
// shared-action poll and the bot audit poll so neither feed starves the other.
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.Tests;

public class DispatchRefreshPolicyTests
{
    [Fact]
    public void ShouldPoll_OnlyWhileTheSessionIsJoined_AndAfterTheWindow()
    {
        Assert.False(DispatchRefreshPolicy.ShouldPoll(4.9, true));
        Assert.True(DispatchRefreshPolicy.ShouldPoll(5.0, true));
        Assert.False(DispatchRefreshPolicy.ShouldPoll(120.0, false));
    }

    [Fact]
    public void NextInterval_ShortensRightAfterTheEnvelope()
    {
        Assert.Equal(DispatchRefreshPolicy.EnvelopeCorrectionSeconds, DispatchRefreshPolicy.NextIntervalSeconds(true));
        Assert.Equal(DispatchRefreshPolicy.PollIntervalSeconds, DispatchRefreshPolicy.NextIntervalSeconds(false));
    }

    [Fact]
    public void ClampInterval_RefusesZero_AndNegativeLoopsBackToTheWindow()
    {
        Assert.Equal(DispatchRefreshPolicy.PollIntervalSeconds, DispatchRefreshPolicy.ClampInterval(-1));
        Assert.Equal(DispatchRefreshPolicy.PollIntervalSeconds, DispatchRefreshPolicy.ClampInterval(0));
        Assert.Equal(DispatchRefreshPolicy.PollIntervalSeconds, DispatchRefreshPolicy.ClampInterval(0.4));
        Assert.Equal(8.0, DispatchRefreshPolicy.ClampInterval(8.0));
    }

    [Fact]
    public void PollWindow_SitsBetweenSharedActionsAndTheBotAudit()
    {
        Assert.True(CoopSharedActionRefreshPolicy.PollIntervalSeconds < DispatchRefreshPolicy.PollIntervalSeconds);
        Assert.True(DispatchRefreshPolicy.PollIntervalSeconds < BotFillRefreshPolicy.PollIntervalSeconds);
    }
}
