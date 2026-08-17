using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Odczytuje feature flagi z data/config/feature_flags.json.
/// Flagi mogą być nadpisywane w runtime (per-process, nie persystowane).
/// </summary>
public interface IFeatureFlagService
{
    /// <summary>Zwraca wszystkie zdefiniowane flagi.</summary>
    Task<IReadOnlyList<FeatureFlagDto>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Zwraca wartość flagi. Jeśli klucz nie istnieje, zwraca <paramref name="defaultValue"/>.
    /// </summary>
    Task<bool> IsEnabledAsync(string key, bool defaultValue = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Nadpisuje wartość flagi w runtime (nie persystuje do pliku).
    /// Użyteczne dla admin override i testów.
    /// </summary>
    void SetOverride(string key, bool value);

    /// <summary>Usuwa runtime override dla danej flagi.</summary>
    void ClearOverride(string key);
}
