// Tests for the shared FTUE step sequence and step cursor (docs/ui/56).
namespace Alarm112.Game.Scripts.UI;

public class FtueStepSequenceTests
{
    [Fact]
    public void Steps_ContainsFiveTutorialTexts()
    {
        Assert.Equal(5, FtueStepSequence.Steps.Count);
    }

    [Fact]
    public void TextAt_OutOfRange_ReturnsNull()
    {
        Assert.Null(FtueStepSequence.TextAt(-1));
        Assert.Null(FtueStepSequence.TextAt(FtueStepSequence.Steps.Count));
    }

    [Fact]
    public void TextAt_InRange_ReturnsCatalogEntry()
    {
        Assert.Equal(FtueStepSequence.Steps[0], FtueStepSequence.TextAt(0));
        Assert.Equal(FtueStepSequence.Steps[4], FtueStepSequence.TextAt(4));
    }

    [Fact]
    public void Progress_StartsNotRunning()
    {
        var progress = new FtueProgress();

        Assert.Equal(FtueStepSequence.NotStarted, progress.CurrentIndex);
        Assert.False(progress.IsRunning);
        Assert.Null(progress.CurrentText);
    }

    [Fact]
    public void Start_MovesCursorToFirstStep()
    {
        var progress = new FtueProgress();

        progress.Start();

        Assert.Equal(0, progress.CurrentIndex);
        Assert.True(progress.IsRunning);
        Assert.Equal(FtueStepSequence.Steps[0], progress.CurrentText);
    }

    [Fact]
    public void Advance_WalksForwardWhileRunning()
    {
        var progress = new FtueProgress();

        progress.Start();

        Assert.True(progress.Advance());
        Assert.Equal(1, progress.CurrentIndex);

        Assert.True(progress.Advance());
        Assert.Equal(2, progress.CurrentIndex);

        Assert.True(progress.Advance());
        Assert.Equal(3, progress.CurrentIndex);
        Assert.Equal(FtueStepSequence.Steps[3], progress.CurrentText);
    }

    [Fact]
    public void Advance_LastStep_CompletesAndStops()
    {
        var progress = new FtueProgress();

        progress.Start();
        progress.Advance();
        progress.Advance();
        progress.Advance();
        Assert.True(progress.Advance());
        Assert.Equal(4, progress.CurrentIndex);

        Assert.False(progress.Advance());
        Assert.Equal(FtueStepSequence.NotStarted, progress.CurrentIndex);
        Assert.False(progress.IsRunning);
        Assert.Null(progress.CurrentText);
    }

    [Fact]
    public void Advance_WithoutStart_ReturnsFalse()
    {
        var progress = new FtueProgress();

        Assert.False(progress.Advance());
        Assert.Equal(FtueStepSequence.NotStarted, progress.CurrentIndex);
    }

    [Fact]
    public void Complete_ResetsCursor()
    {
        var progress = new FtueProgress();

        progress.Start();
        progress.Complete();

        Assert.Equal(FtueStepSequence.NotStarted, progress.CurrentIndex);
        Assert.False(progress.IsRunning);
    }
}
