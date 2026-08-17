using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

/// <summary>Ładuje konfigurację reklam i egzekwuje bezpieczny warunek dopuszczenia reklamy Android.</summary>
public sealed class AdsConfigurationService(IContentBundleLoader loader) : IAdsConfigurationService
{
    /// <inheritdoc />
    public Task<AdsConfiguration> GetAsync(CancellationToken cancellationToken = default) =>
        loader.LoadConfigAsync<AdsConfiguration>("ads.settings.json", cancellationToken);

    /// <inheritdoc />
    public async Task<bool> CanRequestAndroidRewardedAdsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await GetAsync(cancellationToken);
        return settings.AdsEnabled &&
            settings.RewardedAdsEnabled &&
            settings.RewardedSsvEnabled &&
            settings.RewardedSsvStrictMode &&
            settings.CmpConfiguredForProduction &&
            !string.IsNullOrWhiteSpace(settings.CmpProvider) &&
            settings.Android.IsComplete;
    }
}
