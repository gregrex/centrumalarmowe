using Alarm112.Application.Interfaces;

namespace Alarm112.Api.Endpoints;

/// <summary>Bezpieczny, odczytowy status reklam i zgód dla panelu administratora.</summary>
public static class AdsAdminEndpoints
{
    public static WebApplication MapAdsAdminEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/ads/readiness",
            async (IAdsConfigurationService service, CancellationToken cancellationToken) =>
            {
                var settings = await service.GetAsync(cancellationToken);
                var canRequestAndroidRewarded = await service.CanRequestAndroidRewardedAdsAsync(cancellationToken);

                return Results.Ok(new
                {
                    settings.Version,
                    settings.AdsEnabled,
                    settings.AdSenseAutoAdsEnabled,
                    settings.RewardedAdsEnabled,
                    settings.RewardedSsvEnabled,
                    settings.RewardedSsvStrictMode,
                    settings.CmpProvider,
                    settings.CmpConfiguredForProduction,
                    AndroidIdsConfigured = settings.Android.IsComplete,
                    IosIdsConfigured = settings.Ios.IsComplete,
                    CanRequestAndroidRewardedAds = canRequestAndroidRewarded,
                    settings.AdsDisabledAccessPolicy
                });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        return app;
    }
}
