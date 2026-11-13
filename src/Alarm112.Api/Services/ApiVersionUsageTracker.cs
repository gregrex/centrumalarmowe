using System.Collections.Concurrent;

namespace Alarm112.Api.Services;

/// <summary>
/// Licznik uzycia sciezek API w podziale na kanoniczna, alias i sciezka bez wersji.
/// Dane ida do loga strukturalnego, bo decyzja o usunieciu starych tras /api/ nalezy
/// do wlasciciela produktu i musi byc poparta pomiarem na produkcji.
/// Klucze są normalizowane do dwoch segmentow, zeby GUIDy sesji nie rozpedzaly licznika.
/// </summary>
public sealed class ApiVersionUsageTracker
{
    private const int MaxBuckets = 256;
    private const string OverflowBucket = "overflow";
    private readonly ConcurrentDictionary<string, long> _buckets = new(StringComparer.OrdinalIgnoreCase);

    public void Record(string form, string method, string resource)
    {
        var key = $"{form}|{method.ToUpperInvariant()}|{Normalize(resource)}";
        if (_buckets.Count >= MaxBuckets && !_buckets.ContainsKey(key))
        {
            _buckets.AddOrUpdate(OverflowBucket, 1, (_, current) => current + 1);
            return;
        }

        _buckets.AddOrUpdate(key, 1, (_, current) => current + 1);
    }

    public IReadOnlyDictionary<string, long> Snapshot() =>
        new SortedDictionary<string, long>(_buckets, StringComparer.Ordinal);

    internal static string Normalize(string resource)
    {
        if (string.IsNullOrWhiteSpace(resource))
            return "/";

        var segments = resource.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
            return "/";

        return "/" + string.Join('/', segments.Take(2));
    }
}