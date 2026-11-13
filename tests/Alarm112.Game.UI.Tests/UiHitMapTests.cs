// Pointer input is only trustworthy if the hit test keeps its two documented guarantees: the topmost
// drawn target wins and thin rows stay tappable because small rects grow around their centre
// (docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md).
using System;
using System.Linq;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class UiHitMapTests
{
    private static UiTarget Target(string id, float x, float y, float w, float h) =>
        new(id, UiAction.SelectWidget, x, y, w, h);

    [Fact]
    public void ZeroAndNegativeSizedTargets_AreNeverHittable()
    {
        var map = new UiHitMap();
        map.Rebuild(new[] { Target("zero", 10f, 10f, 0f, 40f), Target("negative", 20f, 20f, -5f, 40f), Target("ok", 100f, 100f, 200f, 120f) });

        Assert.Single(map.Targets);
        Assert.Equal("ok", map.HitTest(150f, 150f)?.Id);
    }

    [Fact]
    public void OverlappingTargets_LastRebuiltWins_BecauseOverlaysDrawOnTop()
    {
        var map = new UiHitMap();
        map.Rebuild(new[] { Target("screen", 0f, 0f, 1080f, 1800f), Target("settings-close", 160f, 1160f, 760f, 72f) });

        Assert.Equal("settings-close", map.HitTest(500f, 1190f)?.Id);
        Assert.Equal("screen", map.HitTest(500f, 300f)?.Id);
    }

    [Fact]
    public void BlockedHitMap_IsIgnored_WhileASceneTransitionRuns()
    {
        var map = new UiHitMap();
        map.Rebuild(new[] { Target("cta", 56f, 360f, 968f, 168f) });
        map.IsBlocked = true;

        Assert.Null(map.HitTest(500f, 400f));
        map.IsBlocked = false;
        Assert.NotNull(map.HitTest(500f, 400f));
    }

    [Fact]
    public void ThinRow_GrowsAroundItsCentre_SoAFingerStillHitsIt()
    {
        var map = new UiHitMap(minTapSize: 96f);
        map.Rebuild(new[] { Target("widget-row", 56f, 748f, 968f, 64f) });

        Assert.Equal("widget-row", map.HitTest(56f, 732f)?.Id);
        Assert.Null(map.HitTest(56f, 700f));
    }

    [Fact]
    public void ExpandedBounds_AreSymmetricAroundTheRectCentre()
    {
        var map = new UiHitMap(minTapSize: 120f);
        var target = Target("chip", 300f, 100f, 40f, 20f);

        var bounds = map.ExpandedBounds(target);

        Assert.Equal(260f, bounds.Left);
        Assert.Equal(380f, bounds.Right);
        Assert.Equal(50f, bounds.Top);
        Assert.Equal(170f, bounds.Bottom);
    }

    [Fact]
    public void ExpandedBounds_NeverShrinkALargerTarget()
    {
        var map = new UiHitMap(minTapSize: 96f);
        var bounds = map.ExpandedBounds(Target("cta", 56f, 360f, 968f, 168f));

        Assert.Equal(56f, bounds.Left);
        Assert.Equal(1024f, bounds.Right);
        Assert.Equal(360f, bounds.Top);
        Assert.Equal(528f, bounds.Bottom);
    }

    [Fact]
    public void RectEdges_CountAsHits_SoAdjacentCtasLeaveNoDeadPixels()
    {
        var map = new UiHitMap(minTapSize: 1f);
        map.Rebuild(new[] { Target("cta", 100f, 100f, 100f, 100f) });

        Assert.NotNull(map.HitTest(100f, 100f));
        Assert.NotNull(map.HitTest(200f, 200f));
        Assert.Null(map.HitTest(201f, 200f));
    }

    [Fact]
    public void TapOutsideEveryTarget_ReturnsNull()
    {
        var map = new UiHitMap();
        map.Rebuild(new[] { Target("cta", 56f, 360f, 968f, 168f) });

        Assert.Null(map.HitTest(20f, 1700f));
    }

    [Fact]
    public void Rebuild_ReplacesThePreviousScreen_SoStaleRectsCannotBeTapped()
    {
        var map = new UiHitMap();
        map.Rebuild(new[] { Target("briefing-start", 96f, 1330f, 888f, 160f) });
        map.Rebuild(new[] { Target("home-cta", 56f, 360f, 968f, 168f) });

        Assert.Null(map.HitTest(500f, 1400f));
        Assert.Equal("home-cta", map.HitTest(500f, 400f)?.Id);
    }

    [Fact]
    public void Clear_EmptiesTheMap_BetweenScreens()
    {
        var map = new UiHitMap();
        map.Rebuild(new[] { Target("cta", 0f, 0f, 10f, 10f) });
        map.Clear();

        Assert.Empty(map.Targets);
        Assert.Null(map.HitTest(5f, 5f));
    }

    [Fact]
    public void NonPositiveMinTapSize_FallsBackToTheDocumentedFingerMinimum()
    {
        Assert.Equal(UiHitMap.DefaultMinTapSize, new UiHitMap(0f).MinTapSize);
        Assert.Equal(UiHitMap.DefaultMinTapSize, new UiHitMap(-40f).MinTapSize);
        Assert.Equal(96f, UiHitMap.DefaultMinTapSize);
    }

    [Fact]
    public void PayloadSurvivesTheHitTest_SoAWidgetRowKnowsWhatToOpen()
    {
        var map = new UiHitMap();
        map.Rebuild(new[] { new UiTarget("row", UiAction.SelectWidget, 56f, 748f, 968f, 64f, "incident-feed") });

        Assert.Equal("incident-feed", map.HitTest(400f, 780f)?.Payload);
    }
    [Fact]
    public void ThinRowsThatOverlap_AfterGrowth_PickTheNearestRow()
    {
        var map = new UiHitMap(minTapSize: 96f);
        map.Rebuild(new[] { Target("row-0", 56f, 748f, 968f, 64f), Target("row-1", 56f, 826f, 968f, 64f) });

        Assert.Equal("row-0", map.HitTest(500f, 814f)?.Id);
        Assert.Equal("row-1", map.HitTest(500f, 822f)?.Id);
    }

    [Fact]
    public void ARectDrawnUnderTheFinger_BeatsNeighbouringGrownBands()
    {
        var map = new UiHitMap(minTapSize: 96f);
        map.Rebuild(new[] { Target("icon", 100f, 100f, 40f, 40f), Target("label-row", 140f, 140f, 60f, 20f) });

        Assert.Equal("label-row", map.HitTest(145f, 145f)?.Id);
    }
}
