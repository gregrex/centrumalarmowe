using System.Collections.Concurrent;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

/// <summary>
/// Loads and caches typed content bundles. When an admin content workflow store is present,
/// a Released CMS payload wins over the checked-in file, so the runtime hot-reloads after a
/// publish without a restart. The file is the fallback whenever no version is Released.
/// </summary>
public sealed class JsonContentBundleLoader : IContentBundleLoader
{
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new();
    private readonly IAdminContentWorkflowStore? _workflowStore;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    // Role ids are hard-coded in the runtime, so roles.json never hot-reloads from the CMS.
    private static readonly string[] ReleaseAwareExcludedBundles =
    [
        ContentBundleSchemaRules.RoleBundle
    ];

    public JsonContentBundleLoader(string dataRoot, IAdminContentWorkflowStore? workflowStore = null)
    {
        DataRoot = dataRoot;
        _workflowStore = workflowStore;
    }

    public string DataRoot { get; }

    public Task<T> LoadContentAsync<T>(string fileName, CancellationToken cancellationToken = default)
        => LoadAsync<T>(Path.Combine(DataRoot, "content", fileName), cancellationToken);

    public Task<T> LoadConfigAsync<T>(string fileName, CancellationToken cancellationToken = default)
        => LoadAsync<T>(Path.Combine(DataRoot, "config", fileName), cancellationToken);

    public Task<T> LoadReferenceAsync<T>(string fileName, CancellationToken cancellationToken = default)
        => LoadAsync<T>(Path.Combine(DataRoot, "reference", fileName), cancellationToken);

    private async Task<T> LoadAsync<T>(string fullPath, CancellationToken cancellationToken)
    {
        var key = fullPath.ToLowerInvariant();
        var bundleKey = ToBundleKey(fullPath);

        if (_workflowStore is not null && !IsReleaseExcluded(bundleKey))
        {
            AdminContentVersionRecord? released;
            try
            {
                released = await _workflowStore.GetReleasedVersionAsync(bundleKey, cancellationToken);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException)
            {
                released = null;
            }

            if (released is not null && !string.IsNullOrWhiteSpace(released.PayloadJson))
            {
                if (_cache.TryGetValue(key, out var cachedRelease) &&
                    cachedRelease.ReleasedVersionId == released.Id)
                {
                    return (T)cachedRelease.Value;
                }

                var fromRelease = Deserialize<T>(released.PayloadJson, bundleKey);
                _cache[key] = new CacheEntry(released.Id, fromRelease!);
                return fromRelease;
            }
        }

        if (_cache.TryGetValue(key, out var cached))
            return (T)cached.Value;

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Content bundle not found: {fullPath}");

        await using var stream = File.OpenRead(fullPath);
        var fromFile = await JsonSerializer.DeserializeAsync<T>(stream, _jsonOptions, cancellationToken)
            ?? throw new InvalidOperationException($"Failed to deserialize {fullPath} as {typeof(T).Name}");

        _cache[key] = new CacheEntry(0L, fromFile);
        return fromFile;
    }

    private static T Deserialize<T>(string json, string source)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, _jsonOptions)
                ?? throw new InvalidOperationException($"Released bundle {source} is empty as {typeof(T).Name}");
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"Released content bundle {source} is invalid JSON: {exception.Message}", exception);
        }
    }

    private string ToBundleKey(string fullPath)
        => Path.GetRelativePath(DataRoot, fullPath)
            .Replace(Path.DirectorySeparatorChar, '/')
            .Replace(Path.AltDirectorySeparatorChar, '/');

    private static bool IsReleaseExcluded(string bundleKey)
        => ReleaseAwareExcludedBundles.Contains(bundleKey, StringComparer.OrdinalIgnoreCase);

    private sealed record CacheEntry(long ReleasedVersionId, object Value);
}