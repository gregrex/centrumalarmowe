// Motion profiles for every documented visual effect: which layer it owns, how long it lives,
// how strong it peaks and how often an ambient loop repeats. Every number lives in
// data/config/vfx-motion-profiles.v1.json and never in C#, so the Stride renderer cannot invent
// its own thresholds (docs/PLAN-DOKONCZENIA-PROJEKTU.md R1.2 and R1.6).
// Effect list source of truth: docs/art/26 (menu motion), docs/art/30 (animated backgrounds and
// menu motion), docs/art/08 (runtime FX), docs/art/41 and docs/art/65 (scene continuity).
//
// Effects marked "drivenBy": "sceneTransition" carry durationMs = 0 and peakAlpha = 0 on purpose:
// SceneRouter already owns their timing and alpha (docs/ui/21 caps transitions at 250 ms), so the
// profile contributes only the identity of the effect. That avoids a second numeric source and is
// written down in docs/implementation/56_VFX_AND_SCENE_CONTINUITY.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Alarm112.Game.Scripts.UI;

public enum VfxLayer
{
    Background,
    Map,
    Hud,
    Overlay,
}

public sealed record VfxMotionProfile(
    string Id,
    string DocsRef,
    VfxLayer Layer,
    bool IsLoop,
    int DurationMs,
    int PeriodMs,
    double PeakAlpha,
    double ScaleFrom,
    double ScaleTo,
    double OffsetYPx,
    bool DrivenBySceneTransition);

/// <summary>
/// Concurrency guard rails read from the same config file. Same shape as
/// Alarm112.Game.Scripts.Audio.SfxVoiceBudget, because docs/art/34 requires one visual focus per
/// screen change instead of a pile of overlapping effects.
/// </summary>
public sealed record VfxMotionBudget(
    int MaxConcurrentEffects,
    int MaxConcurrentEffectsCeiling,
    double SameEffectCooldownMs,
    double EffectLifetimeMs,
    double ReducedMotionAlphaScale);

public sealed class VfxMotionProfileSet
{
    private readonly Dictionary<string, VfxMotionProfile> _byId;

    public VfxMotionProfileSet(IReadOnlyList<VfxMotionProfile> effects, VfxMotionBudget budget)
    {
        _byId = new Dictionary<string, VfxMotionProfile>(StringComparer.Ordinal);
        foreach (var profile in effects)
        {
            _byId[profile.Id] = profile;
        }

        Effects = effects;
        Budget = budget;
    }

    public IReadOnlyList<VfxMotionProfile> Effects { get; }

    public VfxMotionBudget Budget { get; }

    public int Count => _byId.Count;

    public bool TryGet(string? cueId, out VfxMotionProfile profile) =>
        _byId.TryGetValue(cueId ?? string.Empty, out profile!);

    /// <summary>
    /// Cue ids used by routers and continuity rules that have no motion profile. Mirrors
    /// AudioAssetManifest.MissingCueIds: a cue without a profile must never be invented by the
    /// renderer, so the test suite requires this list to stay empty.
    /// </summary>
    public IReadOnlyList<string> MissingCueIds(IEnumerable<string> cueIds)
    {
        var missing = new List<string>();
        foreach (var cueId in cueIds)
        {
            if (string.IsNullOrWhiteSpace(cueId) || !_byId.ContainsKey(cueId))
            {
                missing.Add(cueId ?? string.Empty);
            }
        }

        return missing;
    }

    /// <summary>No config file means no effects at all; the renderer draws only the base HUD.</summary>
    public static VfxMotionProfileSet Empty { get; } =
        new VfxMotionProfileSet(Array.Empty<VfxMotionProfile>(), new VfxMotionBudget(0, 0, 0d, 0d, 0d));
}

public static class VfxMotionProfiles
{
    public static string RelativeConfigPath =>
        Path.Combine("data", "config", "vfx-motion-profiles.v1.json");

    /// <summary>
    /// Walks up from the running assembly looking for the config file, so the same loader works
    /// from the client bin folder and from a test bin folder. Missing file = Empty set (AGENTS.md
    /// rule 7: the effect layer is optional, the HUD is not).
    /// </summary>
    public static VfxMotionProfileSet Load()
    {
        var path = FindConfigFile();
        return path is null ? VfxMotionProfileSet.Empty : Parse(File.ReadAllText(path));
    }

    public static VfxMotionProfileSet LoadFrom(string configPath) => Parse(File.ReadAllText(configPath));

    private static string? FindConfigFile()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, RelativeConfigPath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }

    private static VfxMotionProfileSet Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var budgetElement = root.GetProperty("budget");
        var budget = new VfxMotionBudget(
            budgetElement.GetProperty("maxConcurrentEffects").GetInt32(),
            budgetElement.GetProperty("maxConcurrentEffectsCeiling").GetInt32(),
            budgetElement.GetProperty("sameEffectCooldownMs").GetDouble(),
            budgetElement.GetProperty("effectLifetimeMs").GetDouble(),
            budgetElement.GetProperty("reducedMotionAlphaScale").GetDouble());

        var effects = new List<VfxMotionProfile>();
        foreach (var element in root.GetProperty("effects").EnumerateArray())
        {
            var id = element.GetProperty("id").GetString() ?? string.Empty;
            if (id.Length == 0)
            {
                continue;
            }

            effects.Add(new VfxMotionProfile(
                id,
                element.GetProperty("docsRef").GetString() ?? string.Empty,
                ParseLayer(element.GetProperty("layer").GetString()),
                element.GetProperty("loop").GetBoolean(),
                element.GetProperty("durationMs").GetInt32(),
                element.GetProperty("periodMs").GetInt32(),
                element.GetProperty("peakAlpha").GetDouble(),
                element.GetProperty("scaleFrom").GetDouble(),
                element.GetProperty("scaleTo").GetDouble(),
                element.GetProperty("offsetYPx").GetDouble(),
                string.Equals(element.GetProperty("drivenBy").GetString(), "sceneTransition", StringComparison.Ordinal)));
        }

        return new VfxMotionProfileSet(effects, budget);
    }

    private static VfxLayer ParseLayer(string? layer) => layer switch
    {
        "background" => VfxLayer.Background,
        "map" => VfxLayer.Map,
        "overlay" => VfxLayer.Overlay,
        _ => VfxLayer.Hud,
    };
}
