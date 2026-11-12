// SFX matrix priorities (docs/audio/02) + coordinator dedup/stop semantics (docs/audio/03).
namespace Alarm112.Game.Scripts.Audio;

public sealed class AudioRoutingTests
{
    [Fact]
    public void CriticalIncident_IsCriticalAlert_Vibrates()
    {
        var cue = SfxCueTable.Resolve(SfxCueTable.NewCriticalIncident);
        Assert.NotNull(cue);
        Assert.Equal(MixPriority.CriticalAlert, cue.Priority);
        Assert.True(cue.Vibrate);
    }

    [Fact]
    public void Resolve_UnknownKey_ReturnsNull() =>
        Assert.Null(SfxCueTable.Resolve("nope.not.a.cue"));

    [Fact]
    public void BotTakeover_IsReconnectPriority() =>
        Assert.Equal(MixPriority.Reconnect, SfxCueTable.Resolve(SfxCueTable.BotTakeover)!.Priority);

    [Fact]
    public void Coordinator_DedupsMusic_AndDropsUnknownSfx()
    {
        var bridge = new AudioStub();
        var coordinator = new AudioCoordinator(bridge);

        coordinator.ApplyMenu(MenuMusicState.MenuCalm);
        coordinator.ApplyMenu(MenuMusicState.MenuCalm);
        coordinator.Trigger(SfxCueTable.NewCriticalIncident);
        coordinator.Trigger("nope.not.a.cue");

        Assert.Equal(2, bridge.Requests.Count);
        Assert.Equal(AudioOperation.Music, bridge.Requests[0].Operation);
        Assert.Equal(MusicCue.MenuCalm, bridge.Requests[0].Cue.Id);
        Assert.Equal(AudioOperation.Sfx, bridge.Requests[1].Operation);
    }

    [Fact]
    public void Coordinator_SwitchesMusic_WhenPressureCrossesBand()
    {
        var bridge = new AudioStub();
        var coordinator = new AudioCoordinator(bridge);

        coordinator.ApplyRuntime(10, false, false);
        coordinator.ApplyRuntime(90, false, false);

        Assert.Equal(2, bridge.Requests.Count);
        Assert.Equal(MusicCue.IdleShift, bridge.Requests[0].Cue.Id);
        Assert.Equal(MusicCue.Crisis, bridge.Requests[1].Cue.Id);
    }

    [Fact]
    public void StopAll_ResetsCurrentBed_SoNextApplyReplaysIt()
    {
        var bridge = new AudioStub();
        var coordinator = new AudioCoordinator(bridge);

        coordinator.ApplyRuntime(10, false, false);
        Assert.Equal(MusicCue.IdleShift, coordinator.CurrentMusicCueId);

        coordinator.StopAll();
        Assert.Null(coordinator.CurrentMusicCueId);

        coordinator.ApplyRuntime(10, false, false);

        Assert.Equal(3, bridge.Requests.Count);
        Assert.Equal(AudioOperation.Music, bridge.Requests[0].Operation);
        Assert.Equal(AudioOperation.Stop, bridge.Requests[1].Operation);
        Assert.Equal(AudioOperation.Music, bridge.Requests[2].Operation);
    }
}
