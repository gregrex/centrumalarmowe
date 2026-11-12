// Every effect named in the art documents must have exactly one motion profile, and every number
// the Stride renderer may draw must come from data/config/vfx-motion-profiles.v1.json. These tests
// pin that single source of truth (docs/PLAN-DOKONCZENIA-PROJEKTU.md R1.6) plus the doc references
// from docs/art/26, docs/art/30, docs/art/08 and docs/ui/21.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class VfxMotionProfileTests
{
    private static readonly VfxMotionProfileSet Config = VfxMotionProfiles.Load();

    [Fact]
    public void Config_IsFoundFromTheTestBinFolder_AndIsNotEmpty()
    {
        Assert.NotEmpty(Config.Effects);
        Assert.Equal(Config.Effects.Count, Config.Count);
    }

    [Fact]
    public void Ids_AreUniqueAndCarryTheVfxPrefix()
    {
        Assert.Equal(Config.Count, Config.Effects.Select(effect => effect.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(Config.Effects, effect => Assert.StartsWith("vfx_", effect.Id, StringComparison.Ordinal));
    }

    [Fact]
    public void EveryProfile_CitesItsArtOrUiDocument()
    {
        Assert.All(Config.Effects, effect =>
        {
            Assert.StartsWith("docs/", effect.DocsRef, StringComparison.Ordinal);
            Assert.False(effect.DocsRef.Contains("TODO", StringComparison.Ordinal), "unresolved doc ref: " + effect.Id);
        });
    }

    [Fact]
    public void LoopInvariant_LoopsDeclareAPeriod_OneShotsDoNot()
    {
        Assert.All(Config.Effects, effect =>
        {
            Assert.Equal(effect.IsLoop, effect.PeriodMs > 0);
            if (effect.DrivenBySceneTransition)
            {
                return;
            }

            Assert.True(effect.DurationMs > 0, "one-shot without a duration: " + effect.Id);
            if (effect.IsLoop)
            {
                Assert.True(effect.PeriodMs >= effect.DurationMs, "period shorter than its own cycle: " + effect.Id);
            }
        });
    }

    [Fact]
    public void Durations_ComeFromTheDesignTokenLadder()
    {
        var ladder = new HashSet<int> { 0, DesignTokens.DurationFast, DesignTokens.DurationBase, DesignTokens.DurationSlow };
        Assert.All(Config.Effects, effect => Assert.Contains(effect.DurationMs, ladder));
        Assert.Contains(Config.Effects, effect => effect.DurationMs == DesignTokens.DurationFast);
        Assert.Contains(Config.Effects, effect => effect.DurationMs == DesignTokens.DurationBase);
        Assert.Contains(Config.Effects, effect => effect.DurationMs == DesignTokens.DurationSlow);
    }

    [Fact]
    public void ConfigTokens_MirrorDesignTokensSoTheTwoFilesCannotDrift()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepoConfigPath()));
        var root = document.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("vfx-motion-profiles.v1", root.GetProperty("id").GetString());

        var tokens = root.GetProperty("tokenDurationsMs");
        Assert.Equal(DesignTokens.DurationFast, tokens.GetProperty("fast").GetInt32());
        Assert.Equal(DesignTokens.DurationBase, tokens.GetProperty("base").GetInt32());
        Assert.Equal(DesignTokens.DurationSlow, tokens.GetProperty("slow").GetInt32());
        Assert.Equal(Config.Count, root.GetProperty("effects").GetArrayLength());
    }

    [Fact]
    public void LayerVocabulary_StaysInsideTheFourDocumentedLayers()
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal) { "background", "map", "hud", "overlay" };
        using var document = JsonDocument.Parse(File.ReadAllText(RepoConfigPath()));
        foreach (var effect in document.RootElement.GetProperty("effects").EnumerateArray())
        {
            Assert.Contains(effect.GetProperty("layer").GetString() ?? string.Empty, allowed);
        }
    }

    [Fact]
    public void UnknownLayer_FallsBackToHud_WithoutThrowing()
    {
        var path = Path.Combine(Path.GetTempPath(), "vfx-unknown-layer-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, """
                {
                  "budget": { "maxConcurrentEffects": 4, "maxConcurrentEffectsCeiling": 8,
                              "sameEffectCooldownMs": 400, "effectLifetimeMs": 800,
                              "reducedMotionAlphaScale": 0.5 },
                  "effects": [ { "id": "vfx_probe", "docsRef": "docs/art/26", "layer": "sprite",
                                 "loop": false, "durationMs": 100, "periodMs": 0, "peakAlpha": 0.3,
                                 "scaleFrom": 1, "scaleTo": 1, "offsetYPx": 0, "drivenBy": "self" } ]
                }
                """);

            var parsed = VfxMotionProfiles.LoadFrom(path);
            Assert.True(parsed.TryGet("vfx_probe", out var probe));
            Assert.Equal(VfxLayer.Hud, probe.Layer);
            Assert.Equal(4, parsed.Budget.MaxConcurrentEffects);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MissingConfig_FallsBackToAnEmptySet_TheHudIsNotOptional()
    {
        Assert.Empty(VfxMotionProfileSet.Empty.Effects);
        Assert.False(VfxMotionProfileSet.Empty.TryGet("vfx_global_alarm", out _));
        Assert.Equal(new[] { "vfx_global_alarm" }, VfxMotionProfileSet.Empty.MissingCueIds(new[] { "vfx_global_alarm" }));
    }

    [Fact]
    public void SceneTransitionProfiles_BringIdentityNotTiming()
    {
        var owned = new HashSet<string>(StringComparer.Ordinal)
        {
            SceneContinuityRules.TransitionCueIdFor(TransitionStyle.RouteToSessionWipe)!,
            SceneContinuityRules.TransitionCueIdFor(TransitionStyle.QuickPlayFlash)!,
        };

        var marked = Config.Effects.Where(effect => effect.DrivenBySceneTransition).Select(effect => effect.Id).ToList();
        Assert.Equal(owned.Count, marked.Count);
        Assert.True(owned.SetEquals(marked));
        Assert.All(Config.Effects.Where(effect => effect.DrivenBySceneTransition), effect =>
        {
            Assert.Equal(0, effect.DurationMs);
            Assert.Equal(0d, effect.PeakAlpha);
            Assert.False(effect.IsLoop);
        });
    }

    [Fact]
    public void Alphas_ScalesAndOffsets_StayInsideDrawableRanges()
    {
        Assert.All(Config.Effects, effect =>
        {
            Assert.InRange(effect.PeakAlpha, 0d, 1d);
            Assert.InRange(effect.ScaleFrom, 0.5d, 1.5d);
            Assert.InRange(effect.ScaleTo, 0.5d, 1.5d);
            Assert.InRange(effect.OffsetYPx, -64d, 160d);
        });
    }

    [Fact]
    public void Budget_FollowsTheOneVisualFocusRule()
    {
        var budget = Config.Budget;
        Assert.Equal(6, budget.MaxConcurrentEffects);
        Assert.Equal(16, budget.MaxConcurrentEffectsCeiling);
        Assert.Equal(480d, budget.SameEffectCooldownMs);
        Assert.Equal(900d, budget.EffectLifetimeMs);
        Assert.Equal(0.4d, budget.ReducedMotionAlphaScale);
        Assert.True(budget.MaxConcurrentEffects <= budget.MaxConcurrentEffectsCeiling);
        Assert.True(budget.EffectLifetimeMs >= Config.Effects.Max(effect => effect.DurationMs));
    }

    [Fact]
    public void EveryRoutedAndContinuityCue_HasAProfile()
    {
        var wanted = FeedVfxRouter.KnownCueIds.Concat(SceneContinuityRules.KnownCueIds).ToList();
        Assert.NotEmpty(wanted);
        Assert.Empty(Config.MissingCueIds(wanted));
    }

    private static string RepoConfigPath()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "Alarm112.sln")))
        {
            current = current.Parent;
        }

        if (current is null)
        {
            throw new DirectoryNotFoundException("Alarm112.sln was not found above the test assembly folder.");
        }

        return Path.Combine(current.FullName, VfxMotionProfiles.RelativeConfigPath);
    }
}
