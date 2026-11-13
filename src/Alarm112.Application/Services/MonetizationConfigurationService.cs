using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

/// <summary>Ładuje konfigurację monetyzacji i egzekwuje warunki dopuszczenia sprzedaży.</summary>
public sealed class MonetizationConfigurationService(IContentBundleLoader loader) : IMonetizationConfigurationService
{
    /// <inheritdoc />
    public Task<MonetizationSettings> GetAsync(CancellationToken cancellationToken = default) =>
        loader.LoadConfigAsync<MonetizationSettings>("monetization.settings.json", cancellationToken);

    /// <inheritdoc />
    public async Task<bool> CanSellAsync(CancellationToken cancellationToken = default)
    {
        var settings = await GetAsync(cancellationToken);
        return settings.IsSellingAllowed;
    }
}
