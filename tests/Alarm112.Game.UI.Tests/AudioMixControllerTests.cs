// Mix stage rules: bed crossfade timing (docs/audio/09), the one documented duck depth
// (docs/audio/22 = -5 dB under a critical alarm), master gain (docs/audio/47) and the
// asset gap report that keeps the Stride bridge silent until the wav/ogg/mp3 pack lands
// (docs/audio/55, AGENTS.md rule 7).
using System;
using System.IO;

namespace Alarm112.Game.Scripts.Audio;

public sealed class AudioMixControllerTests
{
    [Fact]
    public void Crossfade_Starts_From_The_Silent_Incoming_Bed()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.MenuCalm));
        Assert.Equal(MusicCue.MenuCalm, mix.CurrentBedCueId);
        Assert.False(mix.IsMusicTransitioning);
        Assert.Equal(1f, mix.CurrentMusicGain);

        mix.RequestCue(AudioCue.Loop(MusicCue.MenuTension));
        Assert.True(mix.IsMusicTransitioning);
        Assert.Equal(0f, mix.CurrentMusicGain);
        Assert.Equal(1f, mix.OutgoingMusicGain);
        Assert.Equal(MusicCue.MenuCalm, mix.OutgoingBedCueId);
    }

    [Fact]
    public void Crossfade_Is_Monotonic_And_Ends_At_Full_Gain()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.MenuCalm));
        mix.RequestCue(AudioCue.Loop(MusicCue.Escalation));

        mix.Advance(150);
        var firstIn = mix.CurrentMusicGain;
        var firstOut = mix.OutgoingMusicGain;
        Assert.True(firstIn > 0f && firstIn < 1f);
        Assert.True(firstOut > 0f && firstOut < 1f);

        mix.Advance(150);
        Assert.True(mix.CurrentMusicGain > firstIn);
        Assert.True(mix.OutgoingMusicGain < firstOut);

        mix.Advance(150);
        Assert.False(mix.IsMusicTransitioning);
        Assert.Equal(MusicCue.Escalation, mix.CurrentBedCueId);
        Assert.Null(mix.OutgoingBedCueId);
        Assert.Equal(1f, mix.CurrentMusicGain);
        Assert.Equal(0f, mix.OutgoingMusicGain);
    }

    [Fact]
    public void Same_Bed_Request_Is_Deduped()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.BusyShift));
        mix.RequestCue(AudioCue.Loop(MusicCue.BusyShift));
        Assert.False(mix.IsMusicTransitioning);
        Assert.Null(mix.OutgoingBedCueId);
        Assert.Equal(MusicCue.BusyShift, mix.CurrentBedCueId);
    }

    [Fact]
    public void Critical_Alert_Ducks_The_Bed_By_Five_Decibels()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.IdleShift));
        var cue = SfxCueTable.Resolve(SfxCueTable.NewCriticalIncident);

        Assert.NotNull(cue);
        mix.RequestCue(cue!);
        Assert.True(mix.IsDucked);
        Assert.Equal(AudioMixController.CriticalAlertDuckGain, mix.DuckGain, 4);
        Assert.Equal(0.5623f, mix.EffectiveMusicGain, 4);
    }

    [Fact]
    public void Duck_Releases_After_The_Hold_Window()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.Crisis));
        mix.RequestCue(SfxCueTable.Resolve(SfxCueTable.Blackout)!);

        for (var step = 0; step < 4; step++)
        {
            mix.Advance(250);
        }

        Assert.True(mix.IsDucked);

        mix.Advance(250);
        Assert.False(mix.IsDucked);
        Assert.Equal(1f, mix.DuckGain);
    }

    [Fact]
    public void Duck_Hold_Window_Is_Parameterisable()
    {
        var mix = new AudioMixController(duckHoldMs: 300.0);
        mix.RequestCue(AudioCue.Loop(MusicCue.Crisis));
        mix.RequestCue(SfxCueTable.Resolve(SfxCueTable.RoleLost)!);
        mix.Advance(200);
        Assert.True(mix.IsDucked);
        mix.Advance(200);
        Assert.False(mix.IsDucked);
    }

    [Fact]
    public void Reconnect_Priority_Latches_Without_An_Unspecified_Depth()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.IdleShift));
        mix.RequestCue(SfxCueTable.Resolve(SfxCueTable.Reconnect)!);
        Assert.True(mix.IsDucked);
        Assert.Equal(1f, mix.DuckGain);
        Assert.Equal(1f, mix.EffectiveMusicGain, 4);
    }

    [Fact]
    public void Ambience_Priority_Leaves_The_Mix_Untouched()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.IdleShift));
        mix.RequestCue(SfxCueTable.Resolve(SfxCueTable.UnitArrival)!);
        Assert.False(mix.IsDucked);
        Assert.Equal(1f, mix.EffectiveMusicGain, 4);
    }

    [Fact]
    public void Dispatch_Priority_Latches_But_Holds_No_Depth()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.IdleShift));
        mix.RequestCue(SfxCueTable.Resolve(SfxCueTable.DispatchConfirm)!);
        Assert.True(mix.IsDucked);
        Assert.Equal(1f, mix.DuckGain);
    }

    [Fact]
    public void StopAll_Clears_Beds_Gains_And_Duck()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.Crisis));
        mix.RequestCue(AudioCue.Loop(MusicCue.Aftermath));
        mix.RequestCue(SfxCueTable.Resolve(SfxCueTable.RoleLost)!);
        mix.StopAll();
        Assert.Null(mix.CurrentBedCueId);
        Assert.Null(mix.OutgoingBedCueId);
        Assert.False(mix.IsMusicTransitioning);
        Assert.False(mix.IsDucked);
        Assert.Equal(0f, mix.CurrentMusicGain);
        Assert.Equal(0f, mix.OutgoingMusicGain);
        Assert.Equal(0f, mix.EffectiveMusicGain);
    }

    [Fact]
    public void Stop_Marker_Request_Cuts_The_Mix()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.Debrief));
        mix.RequestCue(AudioCue.StopMarker);
        Assert.Null(mix.CurrentBedCueId);
    }

    [Fact]
    public void MasterGain_Clamps_And_Mutes()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.IdleShift));
        mix.SetMasterGain(1.4f);
        Assert.Equal(1f, mix.MasterGain);
        mix.SetMasterGain(-0.2f);
        Assert.Equal(0f, mix.MasterGain);
        Assert.Equal(0f, mix.EffectiveMusicGain);
        mix.SetMasterGain(0.5f);
        Assert.Equal(0.5f, mix.EffectiveMusicGain, 4);
    }

    [Fact]
    public void Advance_Ignores_Non_Positive_Steps()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.MenuCalm));
        mix.RequestCue(AudioCue.Loop(MusicCue.MenuTension));
        mix.Advance(0);
        mix.Advance(-5);
        Assert.True(mix.IsMusicTransitioning);
        Assert.Equal(0f, mix.CurrentMusicGain);
    }

    [Fact]
    public void Advance_Clamps_A_Spike_To_Max_Step()
    {
        var mix = new AudioMixController();
        mix.RequestCue(AudioCue.Loop(MusicCue.MenuCalm));
        mix.RequestCue(AudioCue.Loop(MusicCue.Crisis));
        mix.Advance(5000);
        Assert.True(mix.IsMusicTransitioning);
        Assert.Equal(250d / 450d, (double)mix.CurrentMusicGain, 3);
    }

    [Fact]
    public void Manifest_Builds_Url_And_Disk_Candidates()
    {
        var manifest = new AudioAssetManifest();
        Assert.True(manifest.TryResolve(MusicCue.MenuCalm, out var url));
        Assert.Equal("Assets/Audio/menu_calm_loop", url);

        var candidates = manifest.CandidatesFor(MusicCue.MenuCalm);
        Assert.Equal(3, candidates.Count);
        Assert.Equal("Assets/Audio/menu_calm_loop.wav", candidates[0]);
        Assert.Equal("Assets/Audio/menu_calm_loop.ogg", candidates[1]);
        Assert.Equal("Assets/Audio/menu_calm_loop.mp3", candidates[2]);
    }

    [Fact]
    public void Manifest_Refuses_Empty_And_Stop_Ids()
    {
        var manifest = new AudioAssetManifest();
        Assert.False(manifest.TryResolve(null, out _));
        Assert.False(manifest.TryResolve(string.Empty, out _));
        Assert.False(manifest.TryResolve("   ", out _));
        Assert.False(manifest.TryResolve(AudioCue.StopMarker.Id, out _));
    }

    [Fact]
    public void Manifest_Reports_Missing_Assets_For_Absent_Root()
    {
        var manifest = new AudioAssetManifest();
        var missing = manifest.MissingCueIds(Path.Combine(Path.GetTempPath(), "alarm112-no-such-root"));
        Assert.Equal(manifest.AllCueIds.Count, missing.Count);
        Assert.True(manifest.IsMissing(MusicCue.Crisis, null));
        Assert.Null(manifest.ResolveExisting(MusicCue.Crisis, null));
        Assert.Null(manifest.ResolveExisting(string.Empty, Path.GetTempPath()));
    }

    [Fact]
    public void Manifest_Finds_A_Registered_File_On_Disk()
    {
        var root = Path.Combine(Path.GetTempPath(), "alarm112-audio-" + Guid.NewGuid().ToString("N"));
        var folder = Path.Combine(root, "Assets", "Audio");
        var file = Path.Combine(folder, MusicCue.MenuCalm + ".ogg");
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(file, "stub");
            var manifest = new AudioAssetManifest();
            var resolved = manifest.ResolveExisting(MusicCue.MenuCalm, root);
            Assert.NotNull(resolved);
            Assert.Equal(Path.GetFullPath(file), Path.GetFullPath(resolved!));
            Assert.False(manifest.IsMissing(MusicCue.MenuCalm, root));
            Assert.DoesNotContain(MusicCue.MenuCalm, manifest.MissingCueIds(root));
            Assert.Contains(MusicCue.Crisis, manifest.MissingCueIds(root));
        }
        finally
        {
            File.Delete(file);
            Directory.Delete(folder);
            Directory.Delete(Path.Combine(root, "Assets"));
            Directory.Delete(root);
        }
    }

    [Fact]
    public void Manifest_Covers_Every_Music_And_Sfx_Cue()
    {
        var manifest = new AudioAssetManifest();
        Assert.Equal(11, manifest.MusicCueIds.Count);
        Assert.Equal(SfxCueTable.KnownKeys.Count, manifest.SfxCueIds.Count);
        Assert.Equal(manifest.MusicCueIds.Count + manifest.SfxCueIds.Count, manifest.AllCueIds.Count);

        foreach (var cueId in manifest.MusicCueIds)
        {
            Assert.Contains(cueId, manifest.AllCueIds);
        }

        foreach (var cueId in manifest.SfxCueIds)
        {
            Assert.Contains(cueId, manifest.AllCueIds);
        }
    }
}
