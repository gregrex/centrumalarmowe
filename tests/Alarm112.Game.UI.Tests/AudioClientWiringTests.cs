// Ties the live HUD + menu screens to the audio layer (docs/audio/03 + docs/audio/09).
// Proves the integration surface the Stride render layer (StrideHudRenderSystem.cs) reads.
using Alarm112.Game.Scripts.Audio;

namespace Alarm112.Game.Scripts.UI;

public sealed class AudioClientWiringTests
{
    [Fact]
    public void Menu_Music_Follows_Flow_State()
    {
        var flow = new MenuFlowController();
        Assert.Equal(MusicCue.MenuCalm, flow.MusicCueId());

        for (var step = 0; step < 4 && flow.State != MenuFlowState.Report; step++)
        {
            flow.Advance();
        }

        Assert.Equal(MenuFlowState.Report, flow.State);
        Assert.Equal(MusicCue.Debrief, flow.MusicCueId());
    }

    [Fact]
    public void LiveHud_CriticalRoute_SwitchesMusicToCrisis()
    {
        var live = new LiveRouteRenderer();
        live.SetMission("DYŻUR", 300);
        live.SetCityPressure(10);
        Assert.Equal(MusicCue.IdleShift, live.AudioMusicCueId());

        live.AddRoute(new RouteLine(
            "r1", "inc1", "JRG-1", "n0", "n1",
            IsPrimary: true,
            Display: RouteDisplayState.Preview,
            Traffic: RouteTrafficState.Clear,
            Severity: RouteSeverity.Critical,
            EtaSeconds: 30,
            DistanceMeters: 500,
            Segments: System.Array.Empty<RouteSegment>()));

        Assert.True(live.HasCriticalRoute);
        Assert.Equal(MusicCue.Crisis, live.AudioMusicCueId());
    }

    [Fact]
    public void LiveHud_LastMinuteTimer_FiresSfxCue()
    {
        var live = new LiveRouteRenderer();
        live.SetMission("DYŻUR", 30);
        Assert.Equal(string.Empty, live.AudioSfxCueId());

        live.StartRound();
        Assert.Equal(SfxCueTable.Resolve(SfxCueTable.TimerLastMinute)!.Id, live.AudioSfxCueId());
    }

    [Fact]
    public void LiveHud_CityPressureDrivesMusicWithoutRoutes()
    {
        var live = new LiveRouteRenderer();
        live.SetMission("SHIFT", 300);

        live.SetCityPressure(10);
        Assert.Equal(MusicCue.IdleShift, live.AudioMusicCueId());

        live.SetCityPressure(30);
        Assert.Equal(MusicCue.BusyShift, live.AudioMusicCueId());

        live.SetCityPressure(80);
        Assert.Equal(MusicCue.Crisis, live.AudioMusicCueId());
    }
}
