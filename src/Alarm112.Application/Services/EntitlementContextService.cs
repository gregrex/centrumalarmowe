using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

/// <summary>
/// Lacznik monetyzacji z warstwa reklam. Uzywane przez endpointy, zeby decyzja o
/// uzyciu nie opierala sie na flagach zgloszonych przez klienta.
///
/// PUNKT INTEGRACJI: AdsViewerContext (panel i strona www) nie nosi tozsamosci,
/// dlatego subject musi przekazac warstwa transportu. Dopoki panel nie ma sesji
/// gracza, web nie otrzyma uprawnien i zostanie fail-closed z reklamami.
/// </summary>
public sealed class EntitlementContextService(IEntitlementService entitlements) : IEntitlementContextService
{
    /// <inheritdoc />
    public async Task<RewardedAdViewerContext> ApplyToRewardedAdViewerAsync(
        RewardedAdViewerContext viewer,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(viewer);

        if (string.IsNullOrWhiteSpace(viewer.UserId))
            return viewer;

        var keys = await LoadEntitlementKeysAsync(viewer.UserId!, cancellationToken);
        if (keys.Count == 0)
            return viewer;

        return viewer with
        {
            IsAdFree = viewer.IsAdFree || keys.Contains(EntitlementKeys.AdsFree),
            IsPaidSubscriber = viewer.IsPaidSubscriber || keys.Contains(EntitlementKeys.ContentPremium)
        };
    }

    /// <inheritdoc />
    public async Task<AdsViewerContext> ApplyToAdsViewerAsync(
        string? subjectId,
        AdsViewerContext viewer,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(viewer);

        if (string.IsNullOrWhiteSpace(subjectId))
            return viewer;

        var keys = await LoadEntitlementKeysAsync(subjectId.Trim(), cancellationToken);
        if (keys.Count == 0)
            return viewer;

        return viewer with
        {
            IsAdFree = viewer.IsAdFree || keys.Contains(EntitlementKeys.AdsFree),
            IsPaidSubscriber = viewer.IsPaidSubscriber || keys.Contains(EntitlementKeys.ContentPremium)
        };
    }

    private async Task<HashSet<string>> LoadEntitlementKeysAsync(
        string subjectId,
        CancellationToken cancellationToken)
    {
        var active = await entitlements.GetEntitlementsAsync(subjectId, cancellationToken);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entitlement in active)
            keys.Add(entitlement.EntitlementKey);
        return keys;
    }
}
