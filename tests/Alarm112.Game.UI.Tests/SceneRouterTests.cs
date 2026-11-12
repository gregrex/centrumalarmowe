// Source of truth: docs/ui/20_MAIN_MENU_META_PROGRESS_AND_SCENE_FLOW.md, docs/ui/21_MENU_WIDGETS_CARDS_AND_TRANSITIONS.md, docs/art/23_MAIN_MENU_SCENE_RENDERER_PACK.md, docs/art/26_UI_ANIMATIONS_TRANSITIONS_VFX.md
namespace Alarm112.Game.Scripts.UI;

public sealed class SceneRouterTests
{
    [Fact]
    public void MaxTransitionSeconds_CapsDefaultDurationToQuarterSecond()
    {
        var router = new SceneRouter();

        Assert.Equal(0.25f, SceneRouter.MaxTransitionSeconds);
        Assert.Equal(SceneRouter.MaxTransitionSeconds, router.DurationSeconds);
    }

    [Fact]
    public void RequestNavigateFromIdle_ActivatesSceneImmediatelyWithoutAnimation()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.OverlayFade);

        Assert.True(router.RequestNavigate("Home"));
        Assert.Equal("Home", router.ActiveKey);
        Assert.Null(router.PendingKey);
        Assert.False(router.IsAnimating);
        Assert.Equal(TransitionPhase.None, router.Phase);
        Assert.Equal(TransitionStyle.None, router.ActiveStyle);
        Assert.Equal(0f, router.Progress);
    }

    [Fact]
    public void RequestNavigateToActiveUnknownOrBlankTarget_IsRejected()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.OverlayFade);
        router.RequestNavigate("Home");

        Assert.False(router.RequestNavigate("Home"));
        Assert.False(router.RequestNavigate("Ghost"));
        Assert.False(router.RequestNavigate(string.Empty));
        Assert.False(router.RequestNavigate("   "));
        Assert.Equal("Home", router.ActiveKey);
        Assert.False(router.IsAnimating);
    }

    [Fact]
    public void HasScene_IsCaseInsensitive_WhileRegistrationKeepsOriginalKey()
    {
        var router = new SceneRouter();
        router.Register("Briefing", "briefing-scene", TransitionStyle.CardExpand);

        Assert.True(router.HasScene("briefing"));
        Assert.True(router.HasScene("BRIEFING"));
        Assert.False(router.HasScene("Report"));
        Assert.Equal("Briefing", router.Scenes["briefing"].Key);
        Assert.Equal("briefing-scene", router.Scenes["BRIEFING"].SceneId);
    }

    [Fact]
    public void RequiresAuthoredScene_FlagsRegisteredSceneIds()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.Register("Briefing", string.Empty, TransitionStyle.CardExpand);

        Assert.True(router.RequiresAuthoredScene("Home"));
        Assert.False(router.RequiresAuthoredScene("Briefing"));
        Assert.False(router.RequiresAuthoredScene("Ghost"));
    }

    [Fact]
    public void RequestNavigateFromActiveScene_StartsFadeOutWithTargetStyle()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("Briefing", "briefing-scene", TransitionStyle.CardExpand);

        Assert.True(router.RequestNavigate("Briefing"));
        Assert.Equal(TransitionPhase.FadeOut, router.Phase);
        Assert.Equal(TransitionStyle.CardExpand, router.ActiveStyle);
        Assert.Equal(0f, router.Progress);
        Assert.Equal("Briefing", router.PendingKey);
        Assert.Equal("Home", router.ActiveKey);
        Assert.True(router.IsAnimating);
    }

    [Fact]
    public void HalfDurationUpdate_ReportsMidProgressWithoutCommitting()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("Briefing", "briefing-scene", TransitionStyle.CardExpand);
        router.RequestNavigate("Briefing");

        router.Update(0.125f);

        Assert.Equal(0.5, (double)router.Progress, 6);
        Assert.Equal(TransitionPhase.FadeOut, router.Phase);
        Assert.Equal("Home", router.ActiveKey);
        Assert.Equal("Briefing", router.PendingKey);
    }

    [Fact]
    public void UpdateCompletesFadeOutThenFadeIn_AndClearsState()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("Briefing", "briefing-scene", TransitionStyle.CardExpand);
        router.RequestNavigate("Briefing");

        router.Update(0.25f);

        Assert.Equal("Briefing", router.ActiveKey);
        Assert.Null(router.PendingKey);
        Assert.Equal(TransitionPhase.FadeIn, router.Phase);
        Assert.Equal(TransitionStyle.CardExpand, router.ActiveStyle);
        Assert.Equal(0f, router.Progress);

        router.Update(0.25f);

        Assert.Equal(TransitionPhase.None, router.Phase);
        Assert.Equal(TransitionStyle.None, router.ActiveStyle);
        Assert.Equal(0f, router.Progress);
        Assert.False(router.IsAnimating);
    }

    [Fact]
    public void RegisterStyleNone_CommitsNavigationImmediately()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("Report", string.Empty, TransitionStyle.None);

        Assert.True(router.RequestNavigate("Report"));
        Assert.Equal("Report", router.ActiveKey);
        Assert.Null(router.PendingKey);
        Assert.Equal(TransitionPhase.None, router.Phase);
        Assert.Equal(TransitionStyle.None, router.ActiveStyle);
        Assert.False(router.IsAnimating);
    }

    [Fact]
    public void ReducedMotion_OverridesTargetStyleWithOverlayFade()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("CampaignSelect", string.Empty, TransitionStyle.ParallaxShift);
        router.ReducedMotion = true;

        Assert.True(router.RequestNavigate("CampaignSelect"));
        Assert.Equal(TransitionStyle.OverlayFade, router.ActiveStyle);
        Assert.Equal(TransitionPhase.FadeOut, router.Phase);
    }

    [Fact]
    public void SecondNavigateWhileAnimating_QueuesPending_AndKeepsFirstActiveStyle()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("Briefing", "briefing-scene", TransitionStyle.CardExpand);
        router.RequestNavigate("Briefing");
        router.Register("Report", string.Empty, TransitionStyle.QuickPlayFlash);

        Assert.True(router.RequestNavigate("Report"));
        Assert.Equal("Report", router.PendingKey);
        Assert.Equal(TransitionStyle.CardExpand, router.ActiveStyle);
        Assert.Equal(TransitionPhase.FadeOut, router.Phase);
        Assert.Equal("Home", router.ActiveKey);

        router.Update(0.25f);

        Assert.Equal("Report", router.ActiveKey);
        Assert.Null(router.PendingKey);
        Assert.Equal(TransitionPhase.FadeIn, router.Phase);

        router.Update(0.25f);

        Assert.Equal(TransitionPhase.None, router.Phase);
    }

    [Fact]
    public void OverlayFadeRenderer_RampsAlphaAtMidTransition()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("RoleSelection", string.Empty, TransitionStyle.OverlayFade);
        router.RequestNavigate("RoleSelection");

        router.Update(0.125f);

        Assert.Equal(0.425, (double)router.OverlayAlpha, 6);
        Assert.Equal(1f, router.CardScale);
        Assert.Equal(0f, router.SheetOffsetY);
        Assert.Equal(0f, router.ParallaxOffsetX);
        Assert.Equal(0f, router.WipeProgress);
    }

    [Fact]
    public void QuickPlayFlashRenderer_PeaksAboveOverlayFade()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("QuickPlay", string.Empty, TransitionStyle.QuickPlayFlash);
        router.RequestNavigate("QuickPlay");

        router.Update(0.125f);

        Assert.Equal(0.475, (double)router.OverlayAlpha, 6);
        Assert.Equal(0f, router.WipeProgress);
    }

    [Fact]
    public void FadeInPhase_RampsAlphaBackToZero()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("Briefing", string.Empty, TransitionStyle.OverlayFade);
        router.RequestNavigate("Briefing");

        router.Update(0.25f);

        Assert.Equal(TransitionPhase.FadeIn, router.Phase);
        Assert.Equal(0.85, (double)router.OverlayAlpha, 6);

        router.Update(0.125f);
        Assert.Equal(0.425, (double)router.OverlayAlpha, 6);

        router.Update(0.125f);
        Assert.Equal(0f, router.OverlayAlpha);
        Assert.False(router.IsAnimating);
    }

    [Fact]
    public void RouteToSessionWipeRenderer_DrivesAlphaAndWipe()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("ActiveShift", string.Empty, TransitionStyle.RouteToSessionWipe);
        router.RequestNavigate("ActiveShift");

        router.Update(0.125f);

        Assert.Equal(0.325, (double)router.OverlayAlpha, 6);
        Assert.Equal(0.5, (double)router.WipeProgress, 6);
    }

    [Fact]
    public void CardExpandRenderer_ScalesFromOneToOnePointTen()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("Briefing", string.Empty, TransitionStyle.CardExpand);
        router.RequestNavigate("Briefing");

        router.Update(0.125f);

        Assert.Equal(1.05, (double)router.CardScale, 5);
        Assert.Equal(0.175, (double)router.OverlayAlpha, 6);
    }

    [Fact]
    public void BottomSheetSlideRenderer_SlidesOffsetToSixtyAtMidpoint()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("CoopSelect", string.Empty, TransitionStyle.BottomSheetSlide);
        router.RequestNavigate("CoopSelect");

        router.Update(0.125f);

        Assert.Equal(60.0, (double)router.SheetOffsetY, 5);
        Assert.Equal(0.175, (double)router.OverlayAlpha, 6);
    }

    [Fact]
    public void ParallaxShiftRenderer_ShiftsMinusTwentyFourAtMidpoint()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("CampaignSelect", string.Empty, TransitionStyle.ParallaxShift);
        router.RequestNavigate("CampaignSelect");

        router.Update(0.125f);

        Assert.Equal(-24.0, (double)router.ParallaxOffsetX, 5);
    }

    [Fact]
    public void IdleRouter_ExposesNeutralRenderValues()
    {
        var router = new SceneRouter();

        Assert.Equal(0f, router.OverlayAlpha);
        Assert.Equal(0f, router.WipeProgress);
        Assert.Equal(1f, router.CardScale);
        Assert.Equal(0f, router.SheetOffsetY);
        Assert.Equal(0f, router.ParallaxOffsetX);
        Assert.Equal(0f, router.Progress);
        Assert.Null(router.ActiveKey);
        Assert.False(router.IsAnimating);
        Assert.Empty(router.Scenes);
    }

    [Fact]
    public void UpdateOutsideTransition_IsNoOp()
    {
        var router = new SceneRouter();

        router.Update(10f);

        Assert.Null(router.ActiveKey);
        Assert.Equal(TransitionPhase.None, router.Phase);
        Assert.Equal(0f, router.Progress);
    }

    [Fact]
    public void ZeroDurationSeconds_FallsBackToOneHundredthStep()
    {
        var router = new SceneRouter();
        router.Register("Home", "home-scene", TransitionStyle.None);
        router.RequestNavigate("Home");
        router.Register("ActiveShift", string.Empty, TransitionStyle.OverlayFade);
        router.RequestNavigate("ActiveShift");
        router.DurationSeconds = 0f;

        Assert.Equal(TransitionPhase.FadeOut, router.Phase);

        router.Update(0.01f);

        Assert.Equal("ActiveShift", router.ActiveKey);
        Assert.Null(router.PendingKey);
        Assert.Equal(TransitionPhase.FadeIn, router.Phase);
    }
}
