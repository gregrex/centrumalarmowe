using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Centralny odczyt konfiguracji reklam. Ustawienia są fail-closed: brak CMP,
/// SSV lub wymaganych identyfikatorów nie może dopuścić żądania reklamy.
/// </summary>
public interface IAdsConfigurationService
{
    /// <summary>Odczytuje aktualną konfigurację z bundle konfiguracji.</summary>
    Task<AdsConfiguration> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Sprawdza, czy środowisko może w ogóle żądać reklam nagradzanych Android.</summary>
    Task<bool> CanRequestAndroidRewardedAdsAsync(CancellationToken cancellationToken = default);
}
