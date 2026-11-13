using System.Security.Claims;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Api.Endpoints;

/// <summary>
/// Endpointy monetyzacji dla klienta. Tozsamosc bierzemy wylacznie z tokena JWT,
/// a zakup weryfikujemy u wydawcy - platnosc zgloszona przez aplikacje kliencka
/// nigdy nie przyznaje dostepu.
/// </summary>
public static class MonetizationEndpoints
{
    private const int MaxRestoreTokens = 50;

    public static WebApplication MapMonetizationEndpoints(this WebApplication app)
    {
        app.MapGet("/api/monetization/catalog",
            async (IMonetizationConfigurationService configuration,
                   IEntitlementService service,
                   CancellationToken cancellationToken) =>
            {
                var settings = await configuration.GetAsync(cancellationToken);
                var products = await service.GetCatalogAsync(cancellationToken);
                return Results.Ok(new
                {
                    canSell = settings.IsSellingAllowed,
                    products = products
                        .Select(product => new
                        {
                            productKey = product.ProductKey,
                            platform = product.Platform,
                            playProductId = product.PlayProductId,
                            entitlementKey = product.EntitlementKey,
                            durationDays = product.DurationDays,
                            priceLabelPln = product.PriceLabelPln
                        })
                        .ToArray()
                });
            })
            .RequireRateLimiting("fixed");

        app.MapGet("/api/monetization/entitlements",
            async (HttpContext context, IEntitlementService service, CancellationToken cancellationToken) =>
            {
                var subjectId = ResolveSubjectId(context);
                if (subjectId is null)
                    return Unauthorized();

                var entitlements = await service.GetEntitlementsAsync(subjectId, cancellationToken);
                return Results.Ok(new
                {
                    entitlements = entitlements
                        .Select(entitlement => new
                        {
                            entitlementKey = entitlement.EntitlementKey,
                            source = entitlement.Source.ToString(),
                            grantedAtUtc = entitlement.GrantedAtUtc,
                            expiresAtUtc = entitlement.ExpiresAtUtc
                        })
                        .ToArray()
                });
            })
            .RequireRateLimiting("fixed");

        app.MapPost("/api/monetization/purchases/verify",
            async (HttpContext context, VerifyPurchaseBody? body,
                   IMonetizationConfigurationService configuration,
                   IPurchaseVerifier verifier,
                   IEntitlementService service,
                   CancellationToken cancellationToken) =>
            {
                var subjectId = ResolveSubjectId(context);
                if (subjectId is null)
                    return Unauthorized();

                if (body is null || string.IsNullOrWhiteSpace(body.ProductKey))
                    return Results.BadRequest(new { error = "product_key_required" });

                if (!await configuration.CanSellAsync(cancellationToken) || !verifier.IsConfigured)
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

                var decision = await service.VerifyPurchaseAsync(
                    new VerifyPurchaseRequest(
                        subjectId,
                        body.ProductKey.Trim(),
                        ResolvePlatform(body.Platform),
                        body.PurchaseToken,
                        body.OrderId),
                    cancellationToken);
                return Results.Ok(decision);
            })
            .RequireRateLimiting("fixed");

        app.MapPost("/api/monetization/purchases/restore",
            async (HttpContext context, RestorePurchasesBody? body,
                   IMonetizationConfigurationService configuration,
                   IEntitlementService service,
                   CancellationToken cancellationToken) =>
            {
                var subjectId = ResolveSubjectId(context);
                if (subjectId is null)
                    return Unauthorized();

                if (body is null || body.PurchaseTokens is null || body.PurchaseTokens.Count == 0)
                    return Results.BadRequest(new { error = "purchase_tokens_required" });
                if (body.PurchaseTokens.Count > MaxRestoreTokens)
                    return Results.BadRequest(new { error = "too_many_purchase_tokens" });

                var decisions = await service.RestorePurchasesAsync(
                    subjectId,
                    ResolvePlatform(body.Platform),
                    body.PurchaseTokens,
                    cancellationToken);
                return Results.Ok(new { decisions });
            })
            .RequireRateLimiting("fixed");

        return app;
    }

    private static IResult Unauthorized() =>
        Results.Json(new { error = "subject_required" }, statusCode: StatusCodes.Status401Unauthorized);

    /// <summary>Tozsamosc tylko z claimow uwierzytelniania; cialo zapytania nie ma prawa jej nadawac.</summary>
    private static string? ResolveSubjectId(HttpContext context)
    {
        var subjectId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        return string.IsNullOrWhiteSpace(subjectId) ? null : subjectId.Trim();
    }

    private static string ResolvePlatform(string? platform) =>
        string.IsNullOrWhiteSpace(platform) ? "android" : platform.Trim();

    private sealed record VerifyPurchaseBody(
        string ProductKey,
        string? Platform,
        string? PurchaseToken,
        string? OrderId);

    private sealed record RestorePurchasesBody(
        string? Platform,
        IReadOnlyList<string>? PurchaseTokens);
}
