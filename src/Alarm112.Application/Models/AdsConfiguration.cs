namespace Alarm112.Application.Models;

/// <summary>Kontrolowana konfiguracja AdSense/AdMob; identyfikatory nie są sekretami.</summary>
public sealed record AdsConfiguration(
    string Version,
    bool AdsEnabled,
    string AdSensePublisherId,
    bool AdSenseAutoAdsEnabled,
    bool AdsForAnonymousUsers,
    bool AdsForAuthenticatedUsers,
    bool DisableAdsForPaidUsers,
    IReadOnlyCollection<string> DisabledAdsUserRoles,
    IReadOnlyCollection<string> DisabledAdsUserTypes,
    string AdMobPublisherId,
    AdMobPlatformConfiguration Android,
    AdMobPlatformConfiguration Ios,
    bool RewardedAdsEnabled,
    bool RewardedSsvEnabled,
    bool RewardedSsvStrictMode,
    string RewardType,
    int RewardAmount,
    int RewardUnlockDurationMinutes,
    int RewardUnlockUsageLimit,
    string? CmpProvider,
    bool CmpConfiguredForProduction,
    bool TestAdsEnabled,
    string AdsDisabledAccessPolicy);

/// <summary>Identyfikatory dla pojedynczej platformy AdMob.</summary>
public sealed record AdMobPlatformConfiguration(string? AppId, string? RewardedAdUnitId)
{
    /// <summary>Sprawdza format wymagany przez konfigurację Google Mobile Ads.</summary>
    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(AppId) &&
        AppId.StartsWith("ca-app-pub-", StringComparison.Ordinal) &&
        AppId.Contains('~', StringComparison.Ordinal) &&
        !string.IsNullOrWhiteSpace(RewardedAdUnitId) &&
        RewardedAdUnitId.StartsWith("ca-app-pub-", StringComparison.Ordinal) &&
        RewardedAdUnitId.Contains('/', StringComparison.Ordinal);
}
