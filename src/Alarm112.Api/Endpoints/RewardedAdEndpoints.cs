using System.Security.Claims;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

/// <summary>Endpointy próby reklamy nagradzanej i publiczny callback AdMob SSV.</summary>
public static class RewardedAdEndpoints
{
    public static WebApplication MapRewardedAdEndpoints(this WebApplication app)
    {
        app.MapGet("/api/rewarded-ads/access",
            async (HttpContext context, string contentKey, string? anonymousInstallationId,
                   IRewardedAdAccessService service, IEntitlementContextService entitlements, CancellationToken cancellationToken) =>
            {
                var viewer = await entitlements.ApplyToRewardedAdViewerAsync(BuildViewer(context, anonymousInstallationId), cancellationToken);
                return Results.Ok(await service.GetAccessAsync(contentKey, viewer, cancellationToken));
            })
            .RequireRateLimiting("fixed");

        app.MapPost("/api/rewarded-ads/attempts",
            async (HttpContext context, CreateAttemptBody body, IAdsConfigurationService configuration,
                   IRewardedAdAccessService service, IEntitlementContextService entitlements, CancellationToken cancellationToken) =>
            {
                if (body is null || string.IsNullOrWhiteSpace(body.ContentKey) ||
                    string.IsNullOrWhiteSpace(body.AnonymousInstallationId))
                    return Results.BadRequest(new { error = "content_key_and_installation_id_required" });

                var settings = await configuration.GetAsync(cancellationToken);
                var viewer = BuildViewer(context, body.AnonymousInstallationId);
                var request = new CreateAdRewardAttemptRequest(
                    viewer.UserId,
                    viewer.AnonymousInstallationId,
                    body.ContentKey,
                    "android",
                    settings.Android.RewardedAdUnitId ?? string.Empty,
                    body.ClientAppVersion,
                    body.DeviceInstallationIdHash,
                    await entitlements.ApplyToRewardedAdViewerAsync(viewer with { Consent = body.Consent }, cancellationToken));
                var issued = await service.CreateAttemptAsync(request, cancellationToken);
                return issued is null
                    ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
                    : Results.Ok(new
                    {
                        attemptId = issued.Attempt.Id,
                        customData = issued.CustomData,
                        rewardUserId = issued.RewardUserId,
                        expectedRewardType = issued.Attempt.ExpectedRewardType,
                        expectedRewardAmount = issued.Attempt.ExpectedRewardAmount,
                        expiresAtUtc = issued.Attempt.ExpiresAtUtc
                    });
            })
            .RequireRateLimiting("fixed");

        app.MapGet("/api/rewarded-ads/attempts/{attemptId}/status",
            async (HttpContext context, string attemptId, IRewardedAdAccessService service, CancellationToken cancellationToken) =>
            {
                var attempt = await service.GetAttemptAsync(attemptId, cancellationToken);
                if (attempt is null || !OwnsAttempt(context, attempt))
                    return Results.NotFound();
                return Results.Ok(new
                {
                    attemptId = attempt.Id,
                    contentKey = attempt.ContentKey,
                    status = attempt.Status.ToString(),
                    expiresAtUtc = attempt.ExpiresAtUtc,
                    completedAtUtc = attempt.CompletedAtUtc
                });
            })
            .RequireRateLimiting("fixed");

        app.MapPost("/api/rewarded-ads/attempts/{attemptId}/client-reward",
            async (HttpContext context, string attemptId, IRewardedAdAccessService service, CancellationToken cancellationToken) =>
            {
                var existing = await service.GetAttemptAsync(attemptId, cancellationToken);
                if (existing is null || !OwnsAttempt(context, existing))
                    return Results.NotFound();
                var attempt = await service.MarkClientRewardReportedAsync(attemptId, cancellationToken);
                return attempt is null ? Results.NotFound() : Results.Ok(new
                {
                    attemptId = attempt.Id,
                    status = attempt.Status.ToString(),
                    accessGranted = false
                });
            })
            .RequireRateLimiting("fixed");

        app.MapPost("/api/rewarded-ads/attempts/{attemptId}/cancel",
            async (HttpContext context, string attemptId, IRewardedAdAccessService service, CancellationToken cancellationToken) =>
            {
                var existing = await service.GetAttemptAsync(attemptId, cancellationToken);
                if (existing is null || !OwnsAttempt(context, existing))
                    return Results.NotFound();
                var attempt = await service.CancelAttemptAsync(attemptId, cancellationToken);
                return attempt is null
                    ? Results.NotFound()
                    : Results.Ok(new { attemptId = attempt.Id, status = attempt.Status.ToString() });
            })
            .RequireRateLimiting("fixed");

        // Google calls this endpoint without a user session or CSRF token.
        app.MapGet("/api/admob/ssv/reward",
            async (HttpRequest request, IRewardedAdAccessService service, CancellationToken cancellationToken) =>
            {
                var callback = new AdMobSsvCallback(
                    request.QueryString.Value ?? string.Empty,
                    Query(request, "ad_network"),
                    Query(request, "ad_unit"),
                    Query(request, "custom_data"),
                    Query(request, "key_id"),
                    Query(request, "reward_amount"),
                    Query(request, "reward_item"),
                    Query(request, "signature"),
                    Query(request, "timestamp"),
                    Query(request, "transaction_id"),
                    Query(request, "user_id"));
                var result = await service.ProcessSsvAsync(callback, cancellationToken);
                return result.Accepted || result.Duplicate
                    ? Results.Ok(result)
                    : Results.BadRequest(result);
            })
            .RequireRateLimiting("fixed");

        return app;
    }

    private static RewardedAdViewerContext BuildViewer(HttpContext context, string? anonymousInstallationId)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        var roles = context.User.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray();
        return new RewardedAdViewerContext(
            userId,
            anonymousInstallationId,
            !string.IsNullOrWhiteSpace(userId),
            Roles: roles);
    }

    private static bool OwnsAttempt(HttpContext context, AdRewardAttempt attempt)
    {
        var viewer = BuildViewer(
            context,
            context.Request.Headers["X-Anonymous-Installation-Id"].FirstOrDefault());
        if (viewer.IsAuthenticated)
            return !string.IsNullOrWhiteSpace(attempt.UserId) &&
                   string.Equals(viewer.UserId, attempt.UserId, StringComparison.Ordinal);

        return string.IsNullOrWhiteSpace(attempt.UserId) &&
               !string.IsNullOrWhiteSpace(viewer.AnonymousInstallationId) &&
               string.Equals(viewer.AnonymousInstallationId, attempt.AnonymousInstallationId, StringComparison.Ordinal);
    }

    private static string? Query(HttpRequest request, string key) =>
        request.Query.TryGetValue(key, out var value) ? value.ToString() : null;

    private sealed record CreateAttemptBody(
        string ContentKey,
        string AnonymousInstallationId,
        string? ClientAppVersion,
        string? DeviceInstallationIdHash,
        AdvertisingConsentState? Consent);
}
