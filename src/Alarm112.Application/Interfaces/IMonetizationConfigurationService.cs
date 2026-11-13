using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Centralny odczyt konfiguracji monetyzacji. Warunki są fail-closed: brak
/// kill switcha, brak konfiguracji Play lub brak powiadomień RTDN blokuje sprzedaż.
/// </summary>
public interface IMonetizationConfigurationService
{
    /// <summary>Odczytuje aktualną konfigurację z bundle konfiguracji.</summary>
    Task<MonetizationSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Sprawdza, czy środowisko w ogóle może sprzedać produkt cyfrowy.</summary>
    Task<bool> CanSellAsync(CancellationToken cancellationToken = default);
}
