// Cue id -> Stride asset address plus the on-disk candidates that prove an asset exists.
// Source of truth: docs/audio/55 (every cue needs an owner, a state name, a level, a
// fallback), AGENTS.md rule 7 (stub the layer and mark the integration point while the
// final wav/ogg/mp3 pack is missing).
//
// The Stride bridge loads beds through Game.Content.Load<Sound>(UrlFor(cueId)); this class
// is what turns a missing asset into a silent, logged path instead of a runtime exception.
// rootFolder is the client project folder (client-stride/Alarm112.Windows) because the
// generated art assets already live under its Assets folder (see Assets/Generated).
using System;
using System.Collections.Generic;
using System.IO;

namespace Alarm112.Game.Scripts.Audio;

public sealed class AudioAssetManifest
{
    public const string AssetFolder = "Assets/Audio";

    private static readonly string[] Extensions = { ".wav", ".ogg", ".mp3" };

    private static readonly IReadOnlyList<string> MusicIds = new List<string>
    {
        MusicCue.IdleShift,
        MusicCue.BusyShift,
        MusicCue.Escalation,
        MusicCue.Crisis,
        MusicCue.Aftermath,
        MusicCue.MenuCalm,
        MusicCue.MenuTension,
        MusicCue.CoopLobby,
        MusicCue.RewardReveal,
        MusicCue.Debrief,
        MusicCue.CrisisPreview,
    };

    private static readonly IReadOnlyList<string> SfxIds = BuildSfxIds();

    private static readonly IReadOnlyList<string> AllIds = BuildAllIds();

    public IReadOnlyList<string> MusicCueIds => MusicIds;

    public IReadOnlyList<string> SfxCueIds => SfxIds;

    public IReadOnlyList<string> AllCueIds => AllIds;

    /// <summary>Stride content address for a cue, e.g. Assets/Audio/menu_calm_loop.</summary>
    public string UrlFor(string cueId) => AssetFolder + "/" + cueId;

    /// <summary>false for empty ids and for the stop sentinel, which has no asset.</summary>
    public bool TryResolve(string? cueId, out string url)
    {
        url = string.Empty;
        if (string.IsNullOrWhiteSpace(cueId) || cueId == AudioCue.StopMarker.Id)
        {
            return false;
        }

        url = UrlFor(cueId);
        return true;
    }

    public IReadOnlyList<string> CandidatesFor(string cueId)
    {
        var candidates = new List<string>(Extensions.Length);
        foreach (var extension in Extensions)
        {
            candidates.Add(AssetFolder + "/" + cueId + extension);
        }

        return candidates;
    }

    /// <summary>First candidate file that exists, or null when the cue has no asset yet.</summary>
    public string? ResolveExisting(string cueId, string? rootFolder)
    {
        if (string.IsNullOrWhiteSpace(cueId) || string.IsNullOrWhiteSpace(rootFolder))
        {
            return null;
        }

        foreach (var extension in Extensions)
        {
            var path = Path.Combine(rootFolder, AssetFolder, cueId + extension);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    public bool IsMissing(string cueId, string? rootFolder) => ResolveExisting(cueId, rootFolder) is null;

    /// <summary>The gap report for the audio pack: every cue id without any candidate file.</summary>
    public IReadOnlyList<string> MissingCueIds(string? rootFolder)
    {
        var missing = new List<string>();
        foreach (var cueId in AllIds)
        {
            if (IsMissing(cueId, rootFolder))
            {
                missing.Add(cueId);
            }
        }

        return missing;
    }

    private static IReadOnlyList<string> BuildSfxIds()
    {
        var ids = new List<string>();
        foreach (var key in SfxCueTable.KnownKeys)
        {
            var cue = SfxCueTable.Resolve(key);
            if (cue is not null && !ids.Contains(cue.Id))
            {
                ids.Add(cue.Id);
            }
        }

        return ids;
    }

    private static IReadOnlyList<string> BuildAllIds()
    {
        var ids = new List<string>();
        foreach (var cueId in MusicIds)
        {
            if (!ids.Contains(cueId))
            {
                ids.Add(cueId);
            }
        }

        foreach (var cueId in SfxIds)
        {
            if (!ids.Contains(cueId))
            {
                ids.Add(cueId);
            }
        }

        return ids;
    }
}
