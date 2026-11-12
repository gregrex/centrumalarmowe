// R1.5 audio pack coverage: every cue id of the cue table must have a placeholder file on disk
// (AGENTS.md rule 7), every placeholder must be a valid mono 16-bit PCM WAV that is not silent,
// and every cue must own distinct bytes so the generated pack stays diffable.
// Stubs come from tools/generate-audio-stubs.ps1; the Stride asset pipeline entry is still open
// (docs/implementation/50), so this suite guards the on-disk half of the contract only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Alarm112.Game.Scripts.Audio;

namespace Alarm112.Game.Tests;

public sealed class AudioAssetStubTests
{
    private const int ExpectedSampleRate = 16000;

    [Fact]
    public void StubFolder_ExistsUnderTheClientProject()
    {
        Assert.True(Directory.Exists(ClientProjectRoot), "expected " + Path.Combine(ClientProjectRoot, AudioAssetManifest.AssetFolder));
    }

    [Fact]
    public void MissingCueIds_IsEmptyOnceStubsAreGenerated()
    {
        var manifest = new AudioAssetManifest();

        Assert.Empty(manifest.MissingCueIds(ClientProjectRoot));
    }

    [Fact]
    public void ResolveExisting_FindsAWavForEveryCueId()
    {
        var manifest = new AudioAssetManifest();

        foreach (var cueId in manifest.AllCueIds)
        {
            var path = manifest.ResolveExisting(cueId, ClientProjectRoot);
            Assert.NotNull(path);
            Assert.EndsWith(".wav", path, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(path));
        }
    }

    [Fact]
    public void EveryStub_IsValidMonoSignedPcmAtSixteenKilohertz()
    {
        foreach (var file in StubFiles())
        {
            var wav = ParseWav(file);

            Assert.Equal((short)1, wav.Format);
            Assert.Equal((short)1, wav.Channels);
            Assert.Equal(ExpectedSampleRate, wav.SampleRate);
            Assert.Equal((short)16, wav.Bits);
            Assert.True(wav.DataLength > 0, "empty data chunk in " + Path.GetFileName(file));
        }
    }

    [Fact]
    public void EveryStub_HasAtLeastOneNonSilentSample()
    {
        foreach (var file in StubFiles())
        {
            var wav = ParseWav(file);

            Assert.True(PeakAmplitude(wav) > 0, "silent stub: " + Path.GetFileName(file));
        }
    }

    [Fact]
    public void EveryCue_GetsItsOwnStubBytes()
    {
        var fingerprints = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in StubFiles())
        {
            fingerprints.Add(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))));
        }

        Assert.Equal(StubFiles().Count, fingerprints.Count);
    }

    [Fact]
    public void StubFolder_HasOneFilePerCueAndNoOrphans()
    {
        var manifest = new AudioAssetManifest();
        var known = new HashSet<string>(manifest.AllCueIds, StringComparer.Ordinal);

        Assert.Equal(known.Count, StubFiles().Count);
        foreach (var file in StubFiles())
        {
            Assert.True(known.Contains(Path.GetFileNameWithoutExtension(file)), "orphan stub: " + Path.GetFileName(file));
        }
    }

    private static string ClientProjectRoot
    {
        get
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

            return Path.Combine(current.FullName, "client-stride", "Alarm112.Windows");
        }
    }

    private static IReadOnlyList<string> StubFiles()
    {
        var folder = Path.Combine(ClientProjectRoot, AudioAssetManifest.AssetFolder);
        if (!Directory.Exists(folder))
        {
            return Array.Empty<string>();
        }

        return Directory.EnumerateFiles(folder)
            .Where(path => path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
    }

    private static ParsedWav ParseWav(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 12
            || ReadTag(bytes, 0) != "RIFF"
            || ReadTag(bytes, 8) != "WAVE")
        {
            throw new InvalidDataException("not a RIFF/WAVE file: " + Path.GetFileName(path));
        }

        short format = 0;
        short channels = 0;
        short bits = 0;
        int sampleRate = 0;
        int dataOffset = -1;
        int dataLength = -1;
        var offset = 12;

        while (offset + 8 <= bytes.Length)
        {
            var tag = ReadTag(bytes, offset);
            var size = BitConverter.ToInt32(bytes, offset + 4);
            var body = offset + 8;
            if (size < 0 || body + size > bytes.Length)
            {
                throw new InvalidDataException("chunk " + tag + " runs past the end of " + Path.GetFileName(path));
            }

            if (tag == "fmt " && size >= 16)
            {
                format = BitConverter.ToInt16(bytes, body);
                channels = BitConverter.ToInt16(bytes, body + 2);
                sampleRate = BitConverter.ToInt32(bytes, body + 4);
                bits = BitConverter.ToInt16(bytes, body + 14);
            }
            else if (tag == "data")
            {
                dataOffset = body;
                dataLength = size;
            }

            offset = body + size + (size % 2);
        }

        if (dataOffset < 0)
        {
            throw new InvalidDataException("no data chunk in " + Path.GetFileName(path));
        }

        return new ParsedWav(bytes, dataOffset, dataLength, format, channels, sampleRate, bits);
    }

    private static int PeakAmplitude(ParsedWav wav)
    {
        var peak = 0;
        var samples = wav.DataLength / 2;
        for (var index = 0; index < samples; index++)
        {
            var value = Math.Abs(BitConverter.ToInt16(wav.Bytes, wav.DataOffset + (index * 2)));
            if (value > peak)
            {
                peak = value;
            }
        }

        return peak;
    }

    private static string ReadTag(byte[] bytes, int offset)
    {
        return System.Text.Encoding.ASCII.GetString(bytes, offset, 4);
    }

    private sealed record ParsedWav(byte[] Bytes, int DataOffset, int DataLength, short Format, short Channels, int SampleRate, short Bits);
}