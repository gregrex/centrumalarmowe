using Alarm112.Application.Interfaces;

namespace Alarm112.Api.Endpoints;

/// <summary>
/// Odczytowy status monetyzacji dla panelu administratora oraz reczne cofniecie
/// zakupu. Ten ostatni jest jedyna dzialajaca sciezka refundu, dopoki nie ma
/// polaczenia z powiadomieniami wydawcy.
///
/// PUNKT INTEGRACJI: webhook Real Time Developer Notifications (Pub/Sub) powinien
/// wywolac te sama sciezke IEntitlementService.RevokePurchaseAsync po odczycie
/// zdarzenia refund/revoked z poprawna weryfikacja sygnatury.
/// </summary>
public static class MonetizationAdminEndpoints
{
    public static WebApplication MapMonetizationAdminEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/monetization/readiness",
            async (IMonetizationConfigurationService configuration,
                   IPurchaseVerifier verifier,
                   CancellationToken cancellationToken) =>
            {
                var settings = await configuration.GetAsync(cancellationToken);
                return Results.Ok(new
                {
                    settings.Version,
                    settings.MonetizationEnabled,
                    settings.KillSwitch,
                    settings.PlayPackageName,
                    settings.PlayBillingConfiguredForProduction,
                    settings.PlayServiceAccountConfigured,
                    settings.RealTimeDeveloperNotificationConfigured,
                    settings.IsProductionConfigured,
                    canSell = settings.IsSellingAllowed,
                    verifierConfigured = verifier.IsConfigured,
                    configuredProducts = settings.Products.Count(product => product.IsConfiguredForProduction),
                    totalProducts = settings.Products.Count,
                    settings.MissingProductionRequirements,
                    products = settings.Products
                        .Select(product => new
                        {
                            productKey = product.ProductKey,
                            entitlementKey = product.EntitlementKey,
                            platform = product.Platform,
                            playProductIdConfigured = !string.IsNullOrWhiteSpace(product.PlayProductId),
                            durationDays = product.DurationDays,
                            isConsumable = product.IsConsumable,
                            priceLabelPln = product.PriceLabelPln,
                            isConfiguredForProduction = product.IsConfiguredForProduction
                        })
                        .ToArray()
                });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        app.MapPost("/api/admin/monetization/purchases/revoke",
            async (RevokePurchaseBody? body, IEntitlementService service, CancellationToken cancellationToken) =>
            {
                if (body is null || string.IsNullOrWhiteSpace(body.ProductKey) ||
                    string.IsNullOrWhiteSpace(body.OrderId))
                    return Results.BadRequest(new { error = "product_key_and_order_id_required" });

                var reason = string.IsNullOrWhiteSpace(body.Reason) ? "payment_reversed" : body.Reason.Trim();
                var decision = await service.RevokePurchaseAsync(
                    body.ProductKey.Trim(), body.OrderId.Trim(), reason, cancellationToken);
                return Results.Ok(decision);
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        return app;
    }

    private sealed record RevokePurchaseBody(string ProductKey, string OrderId, string? Reason);
}
