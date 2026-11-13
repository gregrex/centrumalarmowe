using Alarm112.Application.Interfaces;

namespace Alarm112.Application.Services;

/// <summary>
/// Slownik kategorii z data/config/incident_categories.json. Fail-safe: brak lub uszkodzony plik
/// daje defaulty MVP, tak jak progi SLA w <see cref="RoundRuntimeService"/> (AGENTS.md punkt 5).
/// </summary>
public sealed class IncidentCategoryCatalog : IIncidentCategoryCatalog
{
    private readonly IContentBundleLoader? _configLoader;
    private IncidentCategoryRules? _resolvedRules;

    public IncidentCategoryCatalog(IContentBundleLoader? configLoader = null)
    {
        _configLoader = configLoader;
    }

    public async Task<IncidentCategoryRules> GetRulesAsync(CancellationToken cancellationToken = default)
    {
        if (_resolvedRules is not null)
        {
            return _resolvedRules;
        }

        var resolved = IncidentCategoryPolicy.Default();
        if (_configLoader is not null)
        {
            try
            {
                var table = await _configLoader.LoadConfigAsync<IncidentCategoriesFile>("incident_categories.json", cancellationToken);
                resolved = IncidentCategoryPolicy.FromRows(table?.Categories);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Text.Json.JsonException)
            {
                resolved = IncidentCategoryPolicy.Default();
            }
        }

        _resolvedRules = resolved;
        return _resolvedRules;
    }

    private sealed record IncidentCategoriesFile(IReadOnlyList<IncidentCategoryRow>? Categories);
}
