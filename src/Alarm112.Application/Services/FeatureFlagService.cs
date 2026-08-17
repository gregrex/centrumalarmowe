using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Ładuje feature flagi z data/config/feature_flags.json przez <see cref="IContentBundleLoader"/>.
/// Runtime overrides (SetOverride/ClearOverride) są przechowywane w pamięci i resetowane przy restarcie.
/// Thread-safe dzięki ConcurrentDictionary dla overrides + lazy load z double-checked locking.
/// </summary>
public sealed class FeatureFlagService : IFeatureFlagService
{
    private readonly IContentBundleLoader _loader;
    private readonly ConcurrentDictionary<string, bool> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<FeatureFlagDto>? _loaded;
    private readonly SemaphoreSlim _loadLock = new(1, 1);

    public FeatureFlagService(IContentBundleLoader loader)
    {
        _loader = loader;
    }

    public async Task<IReadOnlyList<FeatureFlagDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var base_ = await LoadBaseAsync(cancellationToken);

        // Merge overrides: jeśli override istnieje, podmień value w odpowiednich flagach
        if (_overrides.IsEmpty)
            return base_;

        return base_
            .Select(f => _overrides.TryGetValue(f.Key, out var ov)
                ? f with { Value = ov }
                : f)
            .ToList();
    }

    public async Task<bool> IsEnabledAsync(string key, bool defaultValue = false, CancellationToken cancellationToken = default)
    {
        if (_overrides.TryGetValue(key, out var ov))
            return ov;

        var flags = await LoadBaseAsync(cancellationToken);
        var match = flags.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));
        return match?.Value ?? defaultValue;
    }

    public void SetOverride(string key, bool value)
        => _overrides[key] = value;

    public void ClearOverride(string key)
        => _overrides.TryRemove(key, out _);

    private async Task<IReadOnlyList<FeatureFlagDto>> LoadBaseAsync(CancellationToken cancellationToken)
    {
        if (_loaded is not null) return _loaded;

        await _loadLock.WaitAsync(cancellationToken);
        try
        {
            if (_loaded is not null) return _loaded;

            var raw = await _loader.LoadConfigAsync<FeatureFlagsJson>("feature_flags.json", cancellationToken);
            _loaded = raw?.Flags
                .Select(f => new FeatureFlagDto(f.Key, f.Value, f.Description ?? string.Empty))
                .ToList()
                ?? [];
            return _loaded;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    private sealed record FeatureFlagsJson(FeatureFlagEntry[] Flags);
    private sealed record FeatureFlagEntry(string Key, bool Value, string? Description);
}
