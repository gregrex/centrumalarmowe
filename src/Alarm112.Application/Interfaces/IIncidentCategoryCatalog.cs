using Alarm112.Application.Services;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Slownik kategorii zgloszen dla panelu operatora i akcji eskalacji (R2.15).
/// </summary>
public interface IIncidentCategoryCatalog
{
    Task<IncidentCategoryRules> GetRulesAsync(CancellationToken cancellationToken = default);
}
