using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

/// <summary>
/// Egzekwuje kolejność: globalna flaga, kontekst, użytkownik, role/typ i entitlement.
/// Brak systemu subskrypcji oznacza domyślnie brak entitlementu bez reklam.
/// </summary>
public sealed class AdsVisibilityService(IAdsConfigurationService configuration) : IAdsVisibilityService
{
    public async Task<bool> ShouldShowAdsAsync(
        AdsViewerContext viewer,
        AdsPageContext page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        ArgumentNullException.ThrowIfNull(page);
        var settings = await configuration.GetAsync(cancellationToken);

        if (!settings.AdsEnabled || !page.AllowsAds || page.IsInternal)
            return false;

        if (!viewer.IsAuthenticated)
            return settings.AdsForAnonymousUsers;

        if (!settings.AdsForAuthenticatedUsers)
            return false;

        if (settings.DisableAdsForPaidUsers && (viewer.IsPaidSubscriber || viewer.IsAdFree))
            return false;

        if (!string.IsNullOrWhiteSpace(viewer.UserType) &&
            settings.DisabledAdsUserTypes.Contains(viewer.UserType, StringComparer.OrdinalIgnoreCase))
            return false;

        if (viewer.Roles is not null && viewer.Roles.Any(role =>
                settings.DisabledAdsUserRoles.Contains(role, StringComparer.OrdinalIgnoreCase)))
            return false;

        return true;
    }
}
