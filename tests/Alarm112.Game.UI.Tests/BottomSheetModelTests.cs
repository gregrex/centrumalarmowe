// Tests for the engine-free bottom sheet placement/height model (docs/ui/33).
namespace Alarm112.Game.Scripts.UI;

public class BottomSheetModelTests
{
    [Fact]
    public void NewSheet_StartsCollapsedWithoutPayload()
    {
        var sheet = new BottomSheetModel();

        Assert.Equal(SheetPlacement.Collapsed, sheet.Placement);
        Assert.Equal(120f, sheet.Height, 4);
        Assert.False(sheet.IsDetailsVisible);
        Assert.Equal(string.Empty, sheet.Title);
        Assert.Equal(string.Empty, sheet.Details);
    }

    [Fact]
    public void PresentCard_ExpandsAndStoresPayload()
    {
        var sheet = new BottomSheetModel();

        sheet.PresentCard("ZGLOSZENIE 1042", "Wysadzenie gazu w kamienicy");

        Assert.Equal(SheetPlacement.Expanded, sheet.Placement);
        Assert.Equal(480f, sheet.Height, 4);
        Assert.Equal("ZGLOSZENIE 1042", sheet.Title);
        Assert.Equal("Wysadzenie gazu w kamienicy", sheet.Details);
        Assert.True(sheet.IsDetailsVisible);
    }

    [Fact]
    public void PresentCard_NullArguments_BecomeEmptyStrings()
    {
        var sheet = new BottomSheetModel();

        sheet.PresentCard(null!, null!);

        Assert.Equal(string.Empty, sheet.Title);
        Assert.Equal(string.Empty, sheet.Details);
        Assert.Equal(SheetPlacement.Expanded, sheet.Placement);
    }

    [Fact]
    public void CycleState_WalksCollapsedExpandedFullThenWraps()
    {
        var sheet = new BottomSheetModel();

        sheet.CycleState();
        Assert.Equal(SheetPlacement.Expanded, sheet.Placement);
        Assert.Equal(480f, sheet.Height, 4);

        sheet.CycleState();
        Assert.Equal(SheetPlacement.Full, sheet.Placement);
        Assert.Equal(850f, sheet.Height, 4);

        sheet.CycleState();
        Assert.Equal(SheetPlacement.Collapsed, sheet.Placement);
        Assert.Equal(120f, sheet.Height, 4);
    }

    [Fact]
    public void SetState_Full_UsesFullHeight()
    {
        var sheet = new BottomSheetModel();

        sheet.SetState(SheetPlacement.Full);

        Assert.Equal(SheetPlacement.Full, sheet.Placement);
        Assert.Equal(850f, sheet.Height, 4);
        Assert.True(sheet.IsDetailsVisible);
    }

    [Fact]
    public void Collapse_FromFull_HidesDetails()
    {
        var sheet = new BottomSheetModel();

        sheet.SetState(SheetPlacement.Full);
        sheet.Collapse();

        Assert.Equal(SheetPlacement.Collapsed, sheet.Placement);
        Assert.Equal(120f, sheet.Height, 4);
        Assert.False(sheet.IsDetailsVisible);
    }

    [Fact]
    public void Height_FollowsCustomHeights()
    {
        var sheet = new BottomSheetModel
        {
            CollapsedHeight = 100f,
            ExpandedHeight = 400f,
            FullHeight = 900f,
        };

        sheet.SetState(SheetPlacement.Expanded);
        Assert.Equal(400f, sheet.Height, 4);

        sheet.SetState(SheetPlacement.Full);
        Assert.Equal(900f, sheet.Height, 4);

        sheet.Collapse();
        Assert.Equal(100f, sheet.Height, 4);
    }
}
