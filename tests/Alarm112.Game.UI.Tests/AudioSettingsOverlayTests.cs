// Settings overlay audio rules: mute is master gain 0 in the mixer (docs/audio/47), a mute
// keeps the stored volume so unmuting restores it, and the local preference file fails open
// so a broken or unreadable file can never block startup (docs/ui/20, AGENTS.md rule 7).
using System;
using System.IO;
using Alarm112.Game.Scripts.Audio;
using Alarm112.Game.Scripts.Session;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.Tests;

public sealed class AudioSettingsOverlayTests
{
    [Fact]
    public void Mute_EffectiveGainIsZero_AndReachesTheMixer()
    {
        var settings = new AudioSettingsModel();
        var mix = new AudioMixController();

        settings.SetVolume(0.6);
        settings.ToggleMute();
        mix.SetMasterGain((float)settings.EffectiveGain);

        Assert.True(settings.Muted);
        Assert.Equal(0d, settings.EffectiveGain, 3);
        Assert.Equal(0d, (double)mix.MasterGain, 3);
    }

    [Fact]
    public void Unmute_RestoresTheVolumeStoredBeforeMuting()
    {
        var settings = new AudioSettingsModel();
        settings.SetVolume(0.6);
        settings.ToggleMute();
        Assert.Equal(0d, settings.EffectiveGain, 3);

        settings.ToggleMute();
        Assert.False(settings.Muted);
        Assert.Equal(60, settings.VolumePercent);
        Assert.Equal(0.6d, settings.EffectiveGain, 3);
    }

    [Fact]
    public void SetVolume_ClampsToTheMixerRange()
    {
        var settings = new AudioSettingsModel();

        settings.SetVolume(1.7);
        Assert.Equal(100, settings.VolumePercent);
        Assert.Equal(1d, settings.EffectiveGain, 3);

        settings.SetVolume(-0.5);
        Assert.Equal(0, settings.VolumePercent);
        Assert.Equal(0d, settings.EffectiveGain, 3);
    }

    [Fact]
    public void StepVolume_MovesByTenthsAndStopsAtTheEdges()
    {
        var settings = new AudioSettingsModel();
        Assert.Equal(100, settings.VolumePercent);

        settings.StepVolume(-AudioSettingsModel.VolumeStep);
        Assert.Equal(90, settings.VolumePercent);

        settings.StepVolume(-3 * AudioSettingsModel.VolumeStep);
        Assert.Equal(60, settings.VolumePercent);

        settings.SetVolume(0.95);
        settings.StepVolume(AudioSettingsModel.VolumeStep);
        Assert.Equal(100, settings.VolumePercent);
    }

    [Fact]
    public void Flow_StatusLineReportsMuteAndVolume()
    {
        var flow = new MenuFlowController();

        flow.ToggleMute();
        Assert.Equal("AUDIO: WYCISZONE", flow.StatusMessage);

        flow.ToggleMute();
        flow.AdjustVolume(-AudioSettingsModel.VolumeStep);
        Assert.Equal("AUDIO: GLOSNOSC 90%", flow.StatusMessage);
    }

    [Fact]
    public void Flow_LoadedPreferencesKeepMuteButStillDriveTheGain()
    {
        var flow = new MenuFlowController();
        var mix = new AudioMixController();

        flow.ApplyAudioPreferences(new AudioSettingsSnapshot(0.4, true));
        Assert.True(flow.AudioSettings.Muted);
        mix.SetMasterGain((float)flow.AudioSettings.EffectiveGain);
        Assert.Equal(0d, (double)mix.MasterGain, 3);

        flow.ToggleMute();
        mix.SetMasterGain((float)flow.AudioSettings.EffectiveGain);
        Assert.Equal(0.4d, (double)mix.MasterGain, 3);
    }

    [Fact]
    public void Labels_AreFontSafeForTheStrideOverlay()
    {
        var settings = new AudioSettingsModel();
        Assert.Equal("MUTE: WYLACZONY", settings.MuteLabel());

        settings.ToggleMute();
        Assert.Equal("MUTE: WLACZONY", settings.MuteLabel());
        Assert.Equal("AUDIO: WYCISZONE", settings.StatusText());
    }

    [Fact]
    public void Store_RoundTripsVolumeAndMute()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, ClientSettingsStore.FileName);
            Assert.True(new ClientSettingsStore(path).Save(new AudioSettingsSnapshot(0.35, true)));

            var loaded = new ClientSettingsStore(path).Load();
            Assert.True(loaded.Muted);
            Assert.Equal(0.35d, loaded.Volume, 3);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Store_CreatesItsDirectoryAndKeepsTheDefaultFileName()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(Path.Combine(directory, ClientSettingsStore.DirectoryName), ClientSettingsStore.FileName);
            var store = new ClientSettingsStore(path);

            Assert.True(store.Save(new AudioSettingsSnapshot(0.8, false)));
            Assert.True(File.Exists(store.FilePath));

            var loaded = store.Load();
            Assert.False(loaded.Muted);
            Assert.Equal(0.8d, loaded.Volume, 3);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Store_MissingFileFallsBackToTheDefaultPreferences()
    {
        var directory = TempDirectory();
        try
        {
            var loaded = new ClientSettingsStore(Path.Combine(directory, "missing-settings.json")).Load();

            Assert.False(loaded.Muted);
            Assert.Equal(AudioSettingsModel.DefaultVolume, loaded.Volume, 3);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Store_BrokenFileOrUnknownVersionFallsBackToTheDefaultPreferences()
    {
        var directory = TempDirectory();
        try
        {
            var broken = Path.Combine(directory, "broken.json");
            File.WriteAllText(broken, "{ not json");
            var loadedBroken = new ClientSettingsStore(broken).Load();
            Assert.False(loadedBroken.Muted);
            Assert.Equal(AudioSettingsModel.DefaultVolume, loadedBroken.Volume, 3);

            var stale = Path.Combine(directory, "stale.json");
            File.WriteAllText(stale, "{\"Version\":99,\"Volume\":0.2,\"Muted\":true}");
            var loadedStale = new ClientSettingsStore(stale).Load();
            Assert.False(loadedStale.Muted);
            Assert.Equal(AudioSettingsModel.DefaultVolume, loadedStale.Volume, 3);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Store_WriteFailureReturnsFalseAndReadFailsOpen()
    {
        var directory = TempDirectory();
        try
        {
            var blocker = Path.Combine(directory, "blocker.txt");
            File.WriteAllText(blocker, "not a directory");
            var store = new ClientSettingsStore(Path.Combine(blocker, ClientSettingsStore.FileName));

            Assert.False(store.Save(new AudioSettingsSnapshot(0.5, false)));

            var loaded = store.Load();
            Assert.False(loaded.Muted);
            Assert.Equal(AudioSettingsModel.DefaultVolume, loaded.Volume, 3);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "alarm112-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}