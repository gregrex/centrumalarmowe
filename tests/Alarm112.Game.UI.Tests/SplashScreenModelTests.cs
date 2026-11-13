// Tests for the engine-free boot splash content model (docs/implementation/71). The splash rides on
// the initial Home state as a presentation gate, so tests assert the branding/build/cue content and
// the honest default backend cue plus its reachable toggle. The renderer holds no second copy.
namespace Alarm112.Game.Scripts.UI;

public class SplashScreenModelTests
{
    [Fact]
    public void Branding_IsNonEmptyAndStable()
    {
        Assert.Equal("112", SplashScreenModel.Title);
        Assert.Equal("CENTRUM ALARMOWE", SplashScreenModel.Subtitle);
        Assert.False(string.IsNullOrWhiteSpace(SplashScreenModel.Tagline));
        Assert.Equal("DALEJ", SplashScreenModel.CtaLabel);
        Assert.Equal("vertical-slice", SplashScreenModel.BuildLabel);
    }

    [Fact]
    public void VersionLabel_MatchesBuildTag()
    {
        Assert.Equal("0.1.0", SplashScreenModel.VersionLabel);
    }

    [Fact]
    public void DefaultBackendCue_IsLocalAndHonest()
    {
        var model = new SplashScreenModel();
        Assert.Contains("LOKALNY", model.BackendModeLabel);
        Assert.DoesNotContain("POLACZONY", model.BackendModeLabel);
    }

    [Fact]
    public void NoteBackendReachable_True_FlipsCueToConnected()
    {
        var model = new SplashScreenModel();
        model.NoteBackendReachable(true);
        Assert.Contains("POLACZONY", model.BackendModeLabel);
    }

    [Fact]
    public void NoteBackendReachable_False_StaysLocal()
    {
        var model = new SplashScreenModel();
        model.NoteBackendReachable(true);
        model.NoteBackendReachable(false);
        Assert.Contains("LOKALNY", model.BackendModeLabel);
    }

    [Fact]
    public void Cues_HasFourOrderedLinesWithValues()
    {
        var cues = new SplashScreenModel().Cues();
        Assert.Equal(4, cues.Count);
        foreach (var cue in cues)
        {
            Assert.False(string.IsNullOrWhiteSpace(cue.Label));
            Assert.False(string.IsNullOrWhiteSpace(cue.Value));
        }
    }

    [Fact]
    public void Cues_StatusLineTracksBackendToggle()
    {
        var model = new SplashScreenModel();
        model.NoteBackendReachable(true);
        var status = model.Cues().First(c => c.Label == "STATUS");
        Assert.Contains("POLACZONY", status.Value);
    }
}
