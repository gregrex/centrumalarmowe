// Runtime state of the VFX layer: which effects are alive right now, at what alpha, and how many
// may overlap. The model reads numbers only from VfxMotionProfileSet
// (data/config/vfx-motion-profiles.v1.json), so every value the Stride renderer draws has already
// been proven head-less (docs/PLAN-DOKONCZENIA-PROJEKTU.md R1.6: no thresholds in the renderer).
//
// Same gate shape as Alarm112.Game.Scripts.Audio.SfxVoiceBudget: same-effect cooldown, hard
// concurrency cap, lifetime safety net, drop counters. docs/art/34 requires one visual focus plus
// one short animation per screen change, and docs/art + docs/ui give no priority ladder for
// effects, so the cap here is hard: an over-budget effect is dropped instead of stealing a slot.
// Dropping never touches game state, feed or score (same rule as the audio budget).
using System;
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

/// <summary>One live effect with the draw parameters the renderer is allowed to use.</summary>
public sealed record ActiveVfx(
    VfxMotionProfile Profile,
    double Progress,
    double Alpha,
    double Scale,
    double OffsetYPx,
    bool RendererOwnsMotion);

public sealed class VisualEffectModel
{
    private readonly VfxMotionProfileSet _profiles;
    private readonly Dictionary<string, ActiveEffect> _active = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _lastStartedMs = new(StringComparer.Ordinal);
    private readonly List<ActiveVfx> _snapshot = new();
    private double _clockMs;
    private string? _transitionCueId;

    public VisualEffectModel(VfxMotionProfileSet? profiles = null)
    {
        _profiles = profiles ?? VfxMotionProfiles.Load();
    }

    /// <summary>
    /// Mirrors SceneRouter.ReducedMotion. docs/ui/21 forbids heavy full-screen animation when
    /// reduced motion is on, so overlay-layer effects are skipped and the rest is faded by
    /// budget.reducedMotionAlphaScale.
    /// </summary>
    public bool ReducedMotion { get; set; }

    public IReadOnlyList<ActiveVfx> ActiveEffects => _snapshot;

    public int ActiveEffectCount => _active.Count;

    public int DroppedEffectCount { get; private set; }

    public string? HeldTransitionCueId => _transitionCueId;

    public bool IsActive(string? cueId) => cueId is not null && _active.ContainsKey(cueId);

    /// <summary>
    /// Starts a reactive effect. A loop cue played this way runs exactly one cycle and then
    /// expires; its repeating form belongs to EnsureAmbient. False when the cue has no profile,
    /// when the same cue is already running, when it repeats inside the cooldown window
    /// (docs/art/34: no overlapping pile of the same flash) or when the concurrency budget is full.
    /// </summary>
    public bool Trigger(string? cueId)
    {
        if (!_profiles.TryGet(cueId, out var profile) || profile.DrivenBySceneTransition)
        {
            DroppedEffectCount++;
            return false;
        }

        if (_active.ContainsKey(profile.Id))
        {
            // A reactive pulse must not steal the slot of the same cue already held as ambience,
            // otherwise the ambient entry would lose its hold flag and the screen ambience dies.
            DroppedEffectCount++;
            return false;
        }

        if (_lastStartedMs.TryGetValue(profile.Id, out var lastStarted) &&
            _clockMs - lastStarted < _profiles.Budget.SameEffectCooldownMs)
        {
            DroppedEffectCount++;
            return false;
        }

        if (!HasRoom())
        {
            DroppedEffectCount++;
            return false;
        }

        _active[profile.Id] = new ActiveEffect(profile, _clockMs, false);
        _lastStartedMs[profile.Id] = _clockMs;
        RebuildSnapshot();
        return true;
    }

    /// <summary>
    /// Keeps an ambient loop alive for as long as the host wants it (menu ambience, map ambience).
    /// Idempotent, so the render loop may call it every frame.
    /// </summary>
    public bool EnsureAmbient(string? cueId)
    {
        if (!_profiles.TryGet(cueId, out var profile) || !profile.IsLoop)
        {
            DroppedEffectCount++;
            return false;
        }

        if (_active.TryGetValue(profile.Id, out var running))
        {
            if (running.IsAmbient)
            {
                return true;
            }

            // A reactive pulse of the same loop cue is already running, so upgrade it in place:
            // the documented ambience of the screen survives without drawing the effect twice.
            _active[profile.Id] = new ActiveEffect(profile, running.StartedAtMs, true);
            return true;
        }

        if (!HasRoom())
        {
            DroppedEffectCount++;
            return false;
        }

        _active[profile.Id] = new ActiveEffect(profile, _clockMs, true);
        RebuildSnapshot();
        return true;
    }

    public bool ReleaseAmbient(string? cueId)
    {
        if (cueId is null || !_active.TryGetValue(cueId, out var effect) || !effect.IsAmbient)
        {
            return false;
        }

        _active.Remove(cueId);
        RebuildSnapshot();
        return true;
    }

    /// <summary>
    /// Holds the one effect whose timing SceneRouter already owns (route wipe, quick play flash).
    /// Passing null frees the slot when the transition ends. The profile must be marked
    /// drivenBy sceneTransition, otherwise a coding mistake would pin a one-shot forever.
    /// </summary>
    public bool SetTransitionCue(string? cueId)
    {
        var wanted = string.IsNullOrWhiteSpace(cueId) ? null : cueId;
        if (string.Equals(_transitionCueId, wanted, StringComparison.Ordinal))
        {
            return _transitionCueId is not null;
        }

        if (_transitionCueId is not null)
        {
            _active.Remove(_transitionCueId);
            _transitionCueId = null;
        }

        if (wanted is not null)
        {
            if (!_profiles.TryGet(wanted, out var profile) || !profile.DrivenBySceneTransition)
            {
                DroppedEffectCount++;
                RebuildSnapshot();
                return false;
            }

            _transitionCueId = wanted;
            _active[wanted] = new ActiveEffect(profile, _clockMs, true);
        }

        RebuildSnapshot();
        return _transitionCueId is not null;
    }

    /// <summary>Advances the internal clock, ages one-shots and rebuilds the draw list.</summary>
    public void Advance(double elapsedMs)
    {
        _clockMs += elapsedMs < 0d ? 0d : elapsedMs;

        List<string>? expired = null;
        foreach (var pair in _active)
        {
            if (pair.Value.IsAmbient)
            {
                continue;
            }

            var age = _clockMs - pair.Value.StartedAtMs;
            var finished = pair.Value.Profile.DurationMs > 0d
                ? age >= pair.Value.Profile.DurationMs
                : age >= _profiles.Budget.EffectLifetimeMs;
            if (finished)
            {
                expired ??= new List<string>();
                expired.Add(pair.Key);
            }
        }

        if (expired is not null)
        {
            foreach (var cueId in expired)
            {
                _active.Remove(cueId);
            }
        }

        RebuildSnapshot();
    }

    public void Reset()
    {
        _active.Clear();
        _lastStartedMs.Clear();
        _transitionCueId = null;
        _snapshot.Clear();
    }

    private bool HasRoom() => _active.Count < _profiles.Budget.MaxConcurrentEffects;

    private void RebuildSnapshot()
    {
        _snapshot.Clear();
        foreach (var pair in _active)
        {
            var profile = pair.Value.Profile;
            var progress = ProgressFor(pair.Value);
            var alpha = profile.PeakAlpha * Math.Sin(Math.PI * progress);
            if (ReducedMotion)
            {
                if (profile.Layer == VfxLayer.Overlay)
                {
                    continue;
                }

                alpha *= _profiles.Budget.ReducedMotionAlphaScale;
            }

            var scale = profile.ScaleFrom + (profile.ScaleTo - profile.ScaleFrom) * progress;
            _snapshot.Add(new ActiveVfx(
                profile,
                progress,
                alpha,
                scale,
                profile.OffsetYPx * (1d - progress),
                profile.DrivenBySceneTransition));
        }

        _snapshot.Sort((left, right) =>
        {
            var byLayer = left.Profile.Layer.CompareTo(right.Profile.Layer);
            return byLayer != 0 ? byLayer : string.CompareOrdinal(left.Profile.Id, right.Profile.Id);
        });
    }

    private double ProgressFor(ActiveEffect effect)
    {
        if (effect.Profile.DrivenBySceneTransition)
        {
            return 0d;
        }

        var age = _clockMs - effect.StartedAtMs;
        if (effect.Profile.IsLoop)
        {
            if (effect.Profile.PeriodMs <= 0 || effect.Profile.DurationMs <= 0)
            {
                return 1d;
            }

            var insideCycle = age % effect.Profile.PeriodMs;
            var progress = insideCycle / (double)effect.Profile.DurationMs;
            return progress > 1d ? 1d : progress;
        }

        if (effect.Profile.DurationMs <= 0)
        {
            return 1d;
        }

        var oneShot = age / (double)effect.Profile.DurationMs;
        return oneShot > 1d ? 1d : oneShot;
    }

    private readonly record struct ActiveEffect(VfxMotionProfile Profile, double StartedAtMs, bool IsAmbient);
}
