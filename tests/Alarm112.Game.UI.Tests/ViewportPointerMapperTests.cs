// A tap must land on the rect that was drawn. The renderer maps design space to the backbuffer with
// the letterbox scale plus the transition scale and parallax, so the pointer mapper has to be the
// exact inverse or every tap drifts during an animation
// (docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md).
using System;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class ViewportPointerMapperTests
{
    private const float PivotX = ViewportScaleModel.DesignWidth / 2f;
    private const float PivotY = ViewportScaleModel.DesignHeight / 2f;

    private static (float Nx, float Ny) ForwardToNormalized(float designX, float designY, ViewportScaleModel viewport, int bufferWidth, int bufferHeight, float transitionScale, float parallaxX, float sheetOffsetY) =>
        new(
            (viewport.OffsetX + (PivotX + (designX - PivotX) * transitionScale + parallaxX) * viewport.Scale) / bufferWidth,
            (viewport.OffsetY + (PivotY + (designY - PivotY) * transitionScale + sheetOffsetY) * viewport.Scale) / bufferHeight);

    [Fact]
    public void AnUnconfiguredMapper_NeverGuessesACoordinate()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());

        Assert.False(mapper.IsConfigured);
        Assert.False(mapper.TryMapToDesign(0.5f, 0.5f, out _, out _));
    }

    [Fact]
    public void NonPositiveBufferSize_LeavesThePreviousConfigurationIntact()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(1080, 1920, 1f, 0f, 0f);
        mapper.Configure(0, 0, 1f, 0f, 0f);

        Assert.True(mapper.IsConfigured);
        Assert.True(mapper.TryMapToDesign(0.5f, 0.5f, out var designX, out var designY));
        Assert.Equal(PivotX, designX, 3);
        Assert.Equal(PivotY, designY, 3);
    }

    [Fact]
    public void AnExactFitBuffer_MapsTheCornersAndTheCentre()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(1080, 1800, 1f, 0f, 0f);

        Assert.True(mapper.TryMapToDesign(0f, 0f, out var left, out var top));
        Assert.Equal(0f, left, 3);
        Assert.Equal(0f, top, 3);
        Assert.True(mapper.TryMapToDesign(1f, 1f, out var right, out var bottom));
        Assert.Equal(ViewportScaleModel.DesignWidth, right, 3);
        Assert.Equal(ViewportScaleModel.DesignHeight, bottom, 3);
    }

    [Fact]
    public void TheSharedViewportModel_LearnstheLetterboxScale()
    {
        var viewport = new ViewportScaleModel();
        new ViewportPointerMapper(viewport).Configure(1080, 1080, 1f, 0f, 0f);

        Assert.Equal(0.6f, viewport.Scale, 3);
        Assert.Equal(216f, viewport.OffsetX, 3);
        Assert.Equal(0f, viewport.OffsetY, 3);
    }

    [Fact]
    public void TapsInTheLetterboxBars_AreDroppedInsteadOfReachingTheGame()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(1080, 1080, 1f, 0f, 0f);

        Assert.False(mapper.TryMapToDesign(0.05f, 0.5f, out _, out _));
        Assert.False(mapper.TryMapToDesign(0.95f, 0.5f, out _, out _));
    }

    [Fact]
    public void TheLetterboxEdge_IsStillAValidTapOnTheGameEdge()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(1080, 1080, 1f, 0f, 0f);

        Assert.True(mapper.TryMapToDesign(216f / 1080f, 0.5f, out var designX, out _));
        Assert.Equal(0f, designX, 3);
    }

    [Fact]
    public void OutOfRangeAndNonFiniteInput_AreRejected()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(1080, 1800, 1f, 0f, 0f);

        Assert.False(mapper.TryMapToDesign(-0.01f, 0.5f, out _, out _));
        Assert.False(mapper.TryMapToDesign(0.5f, 1.01f, out _, out _));
        Assert.False(mapper.TryMapToDesign(float.NaN, 0.5f, out _, out _));
        Assert.False(mapper.TryMapToDesign(0.5f, float.PositiveInfinity, out _, out _));
    }

    [Theory]
    [InlineData(540f, 900f)]
    [InlineData(300f, 400f)]
    [InlineData(900f, 1500f)]
    public void TransitionAndParallax_RoundTripAgainstTheRendererFormula(float pointX, float pointY)
    {
        const int bufferWidth = 1080;
        const int bufferHeight = 1920;
        const float transitionScale = 0.85f;
        const float parallaxX = 120f;
        const float sheetOffsetY = -60f;
        var viewport = new ViewportScaleModel();
        viewport.Compute(bufferWidth, bufferHeight);
        var normalized = ForwardToNormalized(pointX, pointY, viewport, bufferWidth, bufferHeight, transitionScale, parallaxX, sheetOffsetY);
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(bufferWidth, bufferHeight, transitionScale, parallaxX, sheetOffsetY);

        Assert.True(mapper.TryMapToDesign(normalized.Nx, normalized.Ny, out var designX, out var designY));
        Assert.Equal(pointX, designX, 2);
        Assert.Equal(pointY, designY, 2);
    }

    [Fact]
    public void ADesignPointClippedByTheTransition_IsNotTapable()
    {
        const int bufferWidth = 1080;
        const int bufferHeight = 1920;
        var viewport = new ViewportScaleModel();
        viewport.Compute(bufferWidth, bufferHeight);
        var normalized = ForwardToNormalized(1080f, 900f, viewport, bufferWidth, bufferHeight, 0.85f, 120f, 0f);
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(bufferWidth, bufferHeight, 0.85f, 120f, 0f);

        Assert.True(normalized.Nx > 1f);
        Assert.False(mapper.TryMapToDesign(normalized.Nx, normalized.Ny, out _, out _));
    }

    [Fact]
    public void ACollapsedTransitionScale_FallsBackToNoScaling()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(1080, 1800, 0f, 0f, 0f);

        Assert.True(mapper.TryMapToDesign(0.5f, 0.5f, out var designX, out var designY));
        Assert.Equal(PivotX, designX, 3);
        Assert.Equal(PivotY, designY, 3);
    }

    [Fact]
    public void MidAnimationTaps_StayInsideTheVisibleDesignArea()
    {
        var mapper = new ViewportPointerMapper(new ViewportScaleModel());
        mapper.Configure(1080, 1920, 0.6f, 300f, 0f);

        Assert.True(mapper.TryMapToDesign(0.5f, 0.5f, out var centre, out _));
        Assert.InRange(centre, 0f, ViewportScaleModel.DesignWidth);
        Assert.False(mapper.TryMapToDesign(0.02f, 0.5f, out _, out _));
    }
}
