using System.Collections.Concurrent;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Alarm112.Infrastructure.Advertising;

/// <summary>Odczytuje oficjalne klucze weryfikacyjne AdMob i przechowuje je krótko w pamięci.</summary>
public sealed class AdMobPublicKeyProvider(
    HttpClient httpClient,
    IOptions<AdMobSsvOptions> options,
    ILogger<AdMobPublicKeyProvider> logger) : IAdMobPublicKeyProvider
{
    private sealed record CacheEntry(string Pem, DateTimeOffset ExpiresAtUtc);
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public async Task<string?> GetPublicKeyPemAsync(string keyId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(keyId)) return null;
        var now = DateTimeOffset.UtcNow;
        if (_cache.TryGetValue(keyId, out var cached) && cached.ExpiresAtUtc > now)
            return cached.Pem;

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (_cache.TryGetValue(keyId, out cached) && cached.ExpiresAtUtc > DateTimeOffset.UtcNow)
                return cached.Pem;

            if (!Uri.TryCreate(options.Value.PublicKeyUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return null;

            using var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!document.RootElement.TryGetProperty("keys", out var keys) || keys.ValueKind != JsonValueKind.Array)
                return null;

            foreach (var key in keys.EnumerateArray())
            {
                var id = ReadString(key, "keyId") ?? ReadString(key, "key_id");
                var pem = ReadString(key, "pem") ?? ReadString(key, "publicKey");
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(pem)) continue;
                _cache[id] = new CacheEntry(pem, DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(options.Value.PublicKeyCacheSeconds, 60, 86_400)));
            }

            return _cache.TryGetValue(keyId, out var refreshed) ? refreshed.Pem : null;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "AdMob SSV public-key fetch failed");
            return null;
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "AdMob SSV public-key response was invalid");
            return null;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
