// Pins the bot-fill refresh cadence (docs/ai/06, docs/implementation/63_BOT_FILL_CLIENT.md):
// correction PULL every 6 s on shift, 0.5 s right after a player envelope.
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.Tests;

public class BotFillRefreshPolicyTests
{
    [Fact]
    public void ShouldPoll_OnlyWhileShiftIsRunning_AndAfterTheWindow()
    {
        Assert.False(BotFillRefreshPolicy.ShouldPoll(5.9, true));
        Assert.True(BotFillRefreshPolicy.ShouldPoll(6.0, true));
        Assert.False(BotFillRefreshPolicy.ShouldPoll(120.0, false));
    }

    [Fact]
    public void NextIntervalSeconds_ShortensRightAfterAPlayerEnvelope()
    {
        Assert.Equal(0.5, BotFillRefreshPolicy.NextIntervalSeconds(true));
        Assert.Equal(6.0, BotFillRefreshPolicy.NextIntervalSeconds(false));
    }

    [Fact]
    public void ClampInterval_RejectsBrokenWindows()
    {
        Assert.Equal(6.0, BotFillRefreshPolicy.ClampInterval(0.0));
        Assert.Equal(6.0, BotFillRefreshPolicy.ClampInterval(-2.0));
        Assert.Equal(BotFillRefreshPolicy.EnvelopeCorrectionSeconds, BotFillRefreshPolicy.ClampInterval(0.5));
        Assert.Equal(8.0, BotFillRefreshPolicy.ClampInterval(8.0));
    }

    [Fact]
    public void Windows_AreFasterThanThePresenceReaper_ButCalmerThanTheSharedActionQueue()
    {
        Assert.True(BotFillRefreshPolicy.PollIntervalSeconds < 10.0);
        Assert.True(BotFillRefreshPolicy.PollIntervalSeconds > CoopSharedActionRefreshPolicy.PollIntervalSeconds);
        Assert.True(BotFillRefreshPolicy.EnvelopeCorrectionSeconds < BotFillRefreshPolicy.PollIntervalSeconds);
    }

    [Fact]
    public void Thresholds_ArePositiveAndFinite()
    {
        Assert.True(BotFillRefreshPolicy.PollIntervalSeconds > 0.0);
        Assert.True(BotFillRefreshPolicy.EnvelopeCorrectionSeconds > 0.0);
        Assert.False(double.IsNaN(BotFillRefreshPolicy.PollIntervalSeconds));
        Assert.False(double.IsInfinity(BotFillRefreshPolicy.PollIntervalSeconds));
    }
}