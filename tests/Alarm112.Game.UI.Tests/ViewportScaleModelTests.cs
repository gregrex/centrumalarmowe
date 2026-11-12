// Unit tests for the engine-free letterbox/scale math (docs/ui/51_SAFE_AREAS).
namespace Alarm112.Game.Scripts.UI;

public class ViewportScaleModelTests
{
    [Fact]
    public void Compute_LandscapeBuffer_LettersBoxesHorizontally()
    {
        var model = new ViewportScaleModel();

        model.Compute(1920, 1080);

        Assert.Equal(0.6f, model.Scale, 4);
        Assert.Equal(636f, model.OffsetX, 4);
        Assert.Equal(0f, model.OffsetY, 4);
    }

    [Fact]
    public void Compute_PortraitBuffer_FitsDesignHeightExactly()
    {
        var model = new ViewportScaleModel();

        model.Compute(1080, 1800);

        Assert.Equal(1f, model.Scale, 4);
        Assert.Equal(0f, model.OffsetX, 4);
        Assert.Equal(0f, model.OffsetY, 4);
    }

    [Fact]
    public void Compute_TallBuffer_LettersBoxesVertically()
    {
        var model = new ViewportScaleModel();

        model.Compute(1080, 2700);

        Assert.Equal(1f, model.Scale, 4);
        Assert.Equal(0f, model.OffsetX, 4);
        Assert.Equal(450f, model.OffsetY, 4);
    }

    [Fact]
    public void Compute_NonPositiveBuffer_KeepsPreviousValues()
    {
        var model = new ViewportScaleModel();

        model.Compute(0, 0);

        Assert.Equal(1f, model.Scale, 4);
        Assert.Equal(0f, model.OffsetX, 4);
        Assert.Equal(0f, model.OffsetY, 4);

        model.Compute(1920, 1080);
        model.Compute(-5, 400);

        Assert.Equal(0.6f, model.Scale, 4);
        Assert.Equal(636f, model.OffsetX, 4);
    }

    [Fact]
    public void GetMinTapSize_UnknownDpi_FallsBackToDesignDpi()
    {
        var model = new ViewportScaleModel();

        Assert.Equal(160f, model.GetMinTapSize(0f), 4);
        Assert.Equal(160f, model.GetMinTapSize(-1f), 4);
    }

    [Fact]
    public void GetMinTapSize_DesignDpi_ReturnsDesignTarget()
    {
        var model = new ViewportScaleModel();

        Assert.Equal(96f, model.GetMinTapSize(160f), 4);
    }

    [Fact]
    public void GetMinTapSize_LowDensityScreen_ScalesUpTarget()
    {
        var model = new ViewportScaleModel();

        Assert.Equal(192f, model.GetMinTapSize(80f), 4);
    }

    [Fact]
    public void DesignSize_IsNineBySixteenPortrait()
    {
        Assert.Equal(1080f, ViewportScaleModel.DesignWidth);
        Assert.Equal(1800f, ViewportScaleModel.DesignHeight);
    }
}
