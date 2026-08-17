using System.Collections.Concurrent;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Api.Localization;

internal interface IUiLocalizationService
{
    string NormalizeCulture(string? lang);
    Task<LocalizedTextBundleDto> GetBundleAsync(string? lang, CancellationToken cancellationToken);
    string Translate(string? lang, string key);
    string TranslateRole(string? lang, string roleId);
    IReadOnlyList<LocalizedKeyTextDto> TranslateKeys(string? lang, IEnumerable<string> keys);
}

internal sealed class UiLocalizationService : IUiLocalizationService
{
    private const string FallbackCulture = "en-US";

    private static readonly IReadOnlyDictionary<string, string> CultureMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["pl"] = "pl-PL",
        ["en"] = "en-US",
        ["de"] = "de-DE",
        ["es"] = "es-ES",
        ["fr"] = "fr-FR",
        ["cs"] = "cs-CZ",
        ["uk"] = "uk-UA",
        ["bg"] = FallbackCulture,
        ["hr"] = FallbackCulture,
        ["da"] = FallbackCulture,
        ["nl"] = FallbackCulture,
        ["et"] = FallbackCulture,
        ["fi"] = FallbackCulture,
        ["el"] = FallbackCulture,
        ["hu"] = FallbackCulture,
        ["ga"] = FallbackCulture,
        ["it"] = FallbackCulture,
        ["lv"] = FallbackCulture,
        ["lt"] = FallbackCulture,
        ["mt"] = FallbackCulture,
        ["pt"] = FallbackCulture,
        ["ro"] = FallbackCulture,
        ["sk"] = FallbackCulture,
        ["sl"] = FallbackCulture,
        ["sv"] = FallbackCulture
    };

    private readonly string _uiRoot;
    private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> _cache = new(StringComparer.OrdinalIgnoreCase);

    public UiLocalizationService(IContentBundleLoader loader)
    {
        _uiRoot = Path.Combine(loader.DataRoot, "ui");
    }

    public string NormalizeCulture(string? lang)
    {
        var raw = string.IsNullOrWhiteSpace(lang) ? "en" : lang.Trim().Replace('_', '-');
        var code = raw.Split('-', 2, StringSplitOptions.RemoveEmptyEntries)[0];
        return CultureMap.TryGetValue(code, out var culture) ? culture : FallbackCulture;
    }

    public Task<LocalizedTextBundleDto> GetBundleAsync(string? lang, CancellationToken cancellationToken)
    {
        var culture = NormalizeCulture(lang);
        var entries = LoadEntries(culture);
        return Task.FromResult(new LocalizedTextBundleDto(culture, FallbackCulture, entries));
    }

    public string Translate(string? lang, string key)
    {
        var culture = NormalizeCulture(lang);
        var entries = LoadEntries(culture);
        if (entries.TryGetValue(key, out var localized))
            return localized;

        var fallbackEntries = LoadEntries(FallbackCulture);
        return fallbackEntries.TryGetValue(key, out localized) ? localized : key;
    }

    public string TranslateRole(string? lang, string roleId)
        => Translate(lang, ResolveRoleKey(roleId));

    public IReadOnlyList<LocalizedKeyTextDto> TranslateKeys(string? lang, IEnumerable<string> keys)
        => keys.Select(key => new LocalizedKeyTextDto(key, Translate(lang, key))).ToArray();

    private IReadOnlyDictionary<string, string> LoadEntries(string culture)
    {
        if (_cache.TryGetValue(culture, out var cached))
            return cached;

        var path = Path.Combine(_uiRoot, $"ui-texts.{culture}.json");
        if (!File.Exists(path) && !string.Equals(culture, FallbackCulture, StringComparison.OrdinalIgnoreCase))
            path = Path.Combine(_uiRoot, $"ui-texts.{FallbackCulture}.json");

        var json = File.ReadAllText(path);
        var payload = JsonSerializer.Deserialize<UiTextBundleFile>(json)
            ?? new UiTextBundleFile(culture, new Dictionary<string, string>());
        _cache[culture] = payload.Entries;
        return payload.Entries;
    }

    private static string ResolveRoleKey(string roleId)
    {
        var normalized = roleId.Trim().ToLowerInvariant();
        return normalized switch
        {
            "dispatcher" => "role.dispatcher.name",
            "operator" or "calloperator" => "role.operator.name",
            "operationscoordinator" or "coordinator" => "role.coordinator.name",
            "crisisofficer" or "crisis_officer" => "role.crisis_officer.name",
            _ => $"role.{normalized}.name"
        };
    }

    private sealed record UiTextBundleFile(string Culture, Dictionary<string, string> Entries);
}
