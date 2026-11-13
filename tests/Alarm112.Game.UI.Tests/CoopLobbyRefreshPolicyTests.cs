// Cadence of the live coop lobby: too fast burns battery and data on a phone, too slow leaves a
// stale roster on screen (docs/implementation/61_LOBBY_READY_PRESENCE.md, docs/network/04_RECONNECT_RESUME_RULES.md).
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class CoopLobbyRefreshPolicyTests
{
    [Fact]
    public void Poll_FiresOnlyOnceTheIntervalHasPassed()
    {
        Assert.False(CoopLobbyRefreshPolicy.ShouldPoll(0.4, true));
        Assert.False(CoopLobbyRefreshPolicy.ShouldPoll(CoopLobbyRefreshPolicy.PollIntervalSeconds - 0.01, true));
        Assert.True(CoopLobbyRefreshPolicy.ShouldPoll(CoopLobbyRefreshPolicy.PollIntervalSeconds, true));
    }

    [Fact]
    public void Refresh_IsSilent_WhileNoLobbyIsOpen()
    {
        Assert.False(CoopLobbyRefreshPolicy.ShouldPoll(600.0, false));
        Assert.False(CoopLobbyRefreshPolicy.ShouldHeartbeat(600.0, false));
    }

    [Fact]
    public void Heartbeat_FiresOnItsOwnSlowerInterval()
    {
        Assert.False(CoopLobbyRefreshPolicy.ShouldHeartbeat(CoopLobbyRefreshPolicy.HeartbeatIntervalSeconds - 0.01, true));
        Assert.True(CoopLobbyRefreshPolicy.ShouldHeartbeat(CoopLobbyRefreshPolicy.HeartbeatIntervalSeconds, true));
    }

    [Fact]
    public void Heartbeat_IsSlowerThanPoll_YetInsideTheServerReconnectWindow()
    {
        Assert.True(CoopLobbyRefreshPolicy.HeartbeatIntervalSeconds > CoopLobbyRefreshPolicy.PollIntervalSeconds, "heartbeat slower than poll");
        Assert.InRange(CoopLobbyRefreshPolicy.HeartbeatIntervalSeconds, 5.0, 60.0);
        Assert.True(CoopLobbyRefreshPolicy.HeartbeatIntervalSeconds <= 60.0 / 3.0, "at least three heartbeats per window");
    }
}