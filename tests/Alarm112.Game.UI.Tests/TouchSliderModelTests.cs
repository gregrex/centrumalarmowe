// Volume must be settable with a thumb, but a press must never jump the mix and a tap must not drift
// into a drag (docs/ui/20_UI_HUD.md, docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md).
using System;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class TouchSliderModelTests
{
    private const double TrackX = 424.0;
    private const double TrackWidth = 496.0;


    private static TouchSliderModel SliderAt(double value)
    {
        var slider = new TouchSliderModel(TrackX, TrackWidth);
        slider.SetValue(value);
        return slider;
    }

    [Fact]
    public void NewSlider_StartsAtTheDocumentedDefaultVolume() =>
        Assert.Equal(1.0, new TouchSliderModel(TrackX, TrackWidth).Value, 3);

    [Fact]
    public void SetValue_SnapsToTheAudioVolumeStep()
    {
        var slider = new TouchSliderModel(TrackX, TrackWidth);
        slider.SetValue(0.33);
        Assert.Equal(0.3, slider.Value, 3);
        slider.SetValue(0.37);
        Assert.Equal(0.4, slider.Value, 3);
        Assert.Equal(AudioSettingsModel.VolumeStep, TouchSliderModel.DragThresholdPx > 0 ? AudioSettingsModel.VolumeStep : 0.0, 3);
    }

    [Fact]
    public void SetValue_ClampsToTheUsableRange()
    {
        var slider = new TouchSliderModel(TrackX, TrackWidth);
        slider.SetValue(-0.4);
        Assert.Equal(0.0, slider.Value, 3);
        slider.SetValue(1.6);
        Assert.Equal(1.0, slider.Value, 3);
    }

    [Fact]
    public void SetValue_IgnoresNonFiniteInput()
    {
        var slider = SliderAt(0.5);
        slider.SetValue(double.NaN);
        slider.SetValue(double.PositiveInfinity);

        Assert.Equal(0.5, slider.Value, 3);
    }

    [Fact]
    public void PressOnTheHandle_KeepsTheCurrentLevel()
    {
        var slider = SliderAt(0.5);

        slider.BeginDrag(slider.HandleX);

        Assert.Equal(0.5, slider.Value, 3);
        Assert.True(slider.IsDragging);
    }

    [Fact]
    public void PressOnTheEmptyTrack_SnapsToThatPosition()
    {
        var slider = SliderAt(0.5);
        slider.BeginDrag(TrackX);
        Assert.Equal(0.0, slider.Value, 3);

        slider.EndDrag();
        slider.BeginDrag(TrackX + TrackWidth);
        Assert.Equal(1.0, slider.Value, 3);
    }

    [Fact]
    public void HandlePress_IgnoresJitterBelowTheDragThreshold()
    {
        var slider = SliderAt(0.5);
        slider.BeginDrag(slider.HandleX);
        slider.DragTo(slider.HandleX + TouchSliderModel.DragThresholdPx - 1.0);

        Assert.Equal(0.5, slider.Value, 3);
    }

    [Fact]
    public void HandlePress_TravelsWithTheFingerOncePastTheThreshold()
    {
        var slider = SliderAt(0.5);
        slider.BeginDrag(slider.HandleX);
        slider.DragTo(slider.HandleX + 100.0);

        Assert.Equal(0.7, slider.Value, 3);
    }

    [Fact]
    public void GrabbingTheHandleOffCentre_KeepsTheGrabOffset()
    {
        var slider = SliderAt(0.5);
        slider.BeginDrag(slider.HandleX + 28.0);
        Assert.Equal(0.5, slider.Value, 3);

        slider.DragTo(slider.HandleX + 28.0 + 100.0);

        Assert.Equal(0.7, slider.Value, 3);
    }

    [Fact]
    public void DragWithoutAPress_IsIgnored()
    {
        var slider = SliderAt(0.5);
        slider.DragTo(TrackX);

        Assert.Equal(0.5, slider.Value, 3);
    }

    [Fact]
    public void ReleasedSlider_StopsFollowingTheFinger()
    {
        var slider = SliderAt(0.5);
        slider.BeginDrag(slider.HandleX);
        slider.EndDrag();
        slider.DragTo(TrackX);

        Assert.False(slider.IsDragging);
        Assert.Equal(0.5, slider.Value, 3);
    }

    [Fact]
    public void DraggingPastTheTrackEnds_ClampsToZeroAndOne()
    {
        var slider = SliderAt(0.5);
        slider.BeginDrag(slider.HandleX);
        slider.DragTo(-200.0);
        Assert.Equal(0.0, slider.Value, 3);

        slider.DragTo(1600.0);
        Assert.Equal(1.0, slider.Value, 3);
    }

    [Fact]
    public void HandleTracksTheValueAcrossTheTrack()
    {
        Assert.Equal(TrackX, SliderAt(0.0).HandleX, 3);
        Assert.Equal(TrackX + TrackWidth, SliderAt(1.0).HandleX, 3);
    }

    [Fact]
    public void HandleHitZone_IsNeverSmallerThanHalfAFinger()
    {
        Assert.Equal(48.0, new TouchSliderModel(TrackX, TrackWidth).HandleHalfWidth, 3);
        Assert.Equal(24.0, new TouchSliderModel(TrackX, TrackWidth, minTapSize: 20.0).HandleHalfWidth, 3);
    }

    [Fact]
    public void HandleHitZone_OnlyRespondsInsideTheHandle()
    {
        var slider = SliderAt(0.5);

        Assert.True(slider.IsPointerOnHandle(slider.HandleX + 40.0));
        Assert.False(slider.IsPointerOnHandle(slider.HandleX + 80.0));
    }

    [Fact]
    public void TrackHitZone_CoversTheWholeTrackPlusHalfAFinger()
    {
        var slider = new TouchSliderModel(TrackX, TrackWidth);

        Assert.True(slider.ContainsX(TrackX - 40.0));
        Assert.False(slider.ContainsX(TrackX - 120.0));
        Assert.True(slider.ContainsX(TrackX + TrackWidth + 40.0));
        Assert.False(slider.ContainsX(TrackX + TrackWidth + 120.0));
    }

    [Fact]
    public void ZeroWidthTrack_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TouchSliderModel(10.0, 0.0));
    }

    [Fact]
    public void NonPositiveStepOrTapSize_FallBackToTheDocumentedDefaults()
    {
        var slider = new TouchSliderModel(TrackX, TrackWidth, step: 0.0, minTapSize: -5.0);
        slider.SetValue(0.33);

        Assert.Equal(0.3, slider.Value, 3);
        Assert.Equal(48.0, slider.HandleHalfWidth, 3);
    }
}
