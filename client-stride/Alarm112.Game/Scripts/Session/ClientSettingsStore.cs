// Local preference file behind the settings overlay: volume and mute survive restarts.
//
// Session state stays in the backend, so this file only carries audio intent for one
// machine. Any read or write problem falls back to defaults rather than blocking startup.
using System.Text.Json;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.Scripts.Session;

/// <summary>Reads and writes the client audio preferences as JSON.</summary>
public sealed class ClientSettingsStore
{
    public const string DirectoryName = "centrumalarmowe";
    public const string FileName = "client-settings.json";

    private const int SchemaVersion = 1;
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public ClientSettingsStore(string? filePath = null)
    {
        FilePath = filePath ?? DefaultFilePath();
    }

    public string FilePath { get; }

    public AudioSettingsSnapshot Load()
    {
        try
        {
            if (!System.IO.File.Exists(FilePath))
                return DefaultSnapshot();

            var file = JsonSerializer.Deserialize<SettingsFile>(System.IO.File.ReadAllText(FilePath), ReadOptions);
            if (file is null || file.Version != SchemaVersion)
                return DefaultSnapshot();

            return new AudioSettingsSnapshot(Math.Clamp(file.Volume, 0.0, 1.0), file.Muted);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is JsonException)
        {
            return DefaultSnapshot();
        }
    }

    public bool Save(AudioSettingsSnapshot snapshot)
    {
        try
        {
            var directory = System.IO.Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
                System.IO.Directory.CreateDirectory(directory);

            var payload = new SettingsFile(SchemaVersion, Math.Clamp(snapshot.Volume, 0.0, 1.0), snapshot.Muted);
            System.IO.File.WriteAllText(FilePath, JsonSerializer.Serialize(payload, WriteOptions));
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is JsonException)
        {
            return false;
        }
    }

    public static AudioSettingsSnapshot DefaultSnapshot() => new(AudioSettingsModel.DefaultVolume, false);

    private static string DefaultFilePath()
    {
        return System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            DirectoryName,
            FileName);
    }

    private sealed record SettingsFile(int Version, double Volume, bool Muted);
}