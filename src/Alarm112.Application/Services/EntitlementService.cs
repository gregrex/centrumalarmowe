using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

/// <summary>
/// Maszyna stanów monetyzacji zgodna z dokumentacją płatności:
/// PENDING nigdy nie udostępnia treści, zakup wymaga potwierdzenia u wydawcy,
/// refund/revoked cofa uprawnienia, a weryfikacja i restore są idempotentne.
/// </summary>
public sealed class EntitlementService(
    IMonetizationConfigurationService configuration,
    IPurchaseVerifier verifier,
    IEntitlementStore store,
    TimeProvider timeProvider) : IEntitlementService
{
    private const string CreatedBy = "monetization-api";

    /// <inheritdoc />
    public async Task<IReadOnlyList<MonetizationProduct>> GetCatalogAsync(CancellationToken cancellationToken = default)
    {
        var settings = await configuration.GetAsync(cancellationToken);
        if (!settings.IsSellingAllowed)
            return [];

        return settings.Products
            .Where(product => product.IsConfiguredForProduction)
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PlayerEntitlement>> GetEntitlementsAsync(
        string subjectId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId))
            return [];

        return await store.ListActiveEntitlementsAsync(subjectId.Trim(), timeProvider.GetUtcNow(), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> HasEntitlementAsync(
        string subjectId,
        string entitlementKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId) || string.IsNullOrWhiteSpace(entitlementKey))
            return false;

        var active = await store.FindActiveEntitlementAsync(
            subjectId.Trim(), entitlementKey.Trim(), timeProvider.GetUtcNow(), cancellationToken);
        return active is not null;
    }

    /// <inheritdoc />
    public async Task<MonetizationPurchaseDecision> VerifyPurchaseAsync(
        VerifyPurchaseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.SubjectId))
            return MonetizationPurchaseDecision.Blocked("subject_required");

        var settings = await configuration.GetAsync(cancellationToken);
        var blocked = EvaluateSellGuards(settings, request.ProductKey, request.Platform, request.PurchaseToken);
        if (blocked is not null)
            return blocked;

        var product = settings.FindProduct(request.ProductKey)!;
        if (!verifier.IsConfigured)
            return MonetizationPurchaseDecision.Blocked("verifier_not_configured");

        var subjectId = request.SubjectId!.Trim();
        var now = timeProvider.GetUtcNow();
        var tokenHash = HashPurchaseToken(request.PurchaseToken!);
        var playProductId = product.PlayProductId!;

        var existing = string.IsNullOrWhiteSpace(request.OrderId)
            ? null
            : await store.FindPurchaseByOrderIdAsync(product.ProductKey, request.OrderId!.Trim(), cancellationToken);
        existing ??= await store.FindPurchaseByTokenHashAsync(tokenHash, cancellationToken);

        if (existing is not null && !string.IsNullOrWhiteSpace(existing.SubjectId) &&
            !string.Equals(existing.SubjectId, subjectId, StringComparison.Ordinal))
            return MonetizationPurchaseDecision.Blocked("purchase_token_owned_by_other_subject", existing.State, existing.PurchaseId);

        if (existing is not null && IsTerminalWithoutAccess(existing.State))
            return MonetizationPurchaseDecision.Blocked(
                ReversalCode(existing.State), existing.State, existing.PurchaseId, product.EntitlementKey);

        if (existing is not null && IsFullyVerified(existing.State) &&
            await store.FindActiveEntitlementAsync(subjectId, product.EntitlementKey, now, cancellationToken) is not null)
            return new MonetizationPurchaseDecision(true, "access_granted", existing.State, existing.PurchaseId, product.EntitlementKey);

        var verification = await verifier.VerifyAndroidPurchaseAsync(playProductId, request.PurchaseToken!, cancellationToken);
        if (!verification.IsVerified)
        {
            var rejected = await store.RecordPurchaseAsync(
                BuildPurchase(existing, subjectId, product, request.OrderId, tokenHash,
                    MonetizationPurchaseState.Pending, acknowledged: false, verified: false, verification.Code, now),
                cancellationToken);
            return MonetizationPurchaseDecision.Blocked(verification.Code, MonetizationPurchaseState.Pending, rejected.PurchaseId, product.EntitlementKey);
        }

        var state = verification.State;
        var purchaseTime = verification.PurchaseTimeUtc ?? now;

        if (IsTerminalWithoutAccess(state))
        {
            var reversed = await store.RecordPurchaseAsync(
                BuildPurchase(existing, subjectId, product, verification.OrderId ?? request.OrderId, tokenHash,
                    state, acknowledged: false, verified: true, "payment_reversed", now, purchaseTime),
                cancellationToken);
            await store.RevokeEntitlementsForPurchaseAsync(reversed.PurchaseId, now, "payment_reversed", cancellationToken);
            return MonetizationPurchaseDecision.Blocked(ReversalCode(state), state, reversed.PurchaseId, product.EntitlementKey);
        }

        if (state == MonetizationPurchaseState.Pending)
        {
            var pending = await store.RecordPurchaseAsync(
                BuildPurchase(existing, subjectId, product, verification.OrderId ?? request.OrderId, tokenHash,
                    MonetizationPurchaseState.Pending, acknowledged: false, verified: true, "purchase_pending", now, purchaseTime),
                cancellationToken);
            return MonetizationPurchaseDecision.Blocked("purchase_pending", MonetizationPurchaseState.Pending, pending.PurchaseId, product.EntitlementKey);
        }

        if (state == MonetizationPurchaseState.Purchased)
        {
            var acknowledged = await verifier.AcknowledgeAndroidPurchaseAsync(playProductId, request.PurchaseToken!, cancellationToken);
            if (!acknowledged)
            {
                var waiting = await store.RecordPurchaseAsync(
                    BuildPurchase(existing, subjectId, product, verification.OrderId ?? request.OrderId, tokenHash,
                        MonetizationPurchaseState.Purchased, acknowledged: false, verified: true, "acknowledgement_failed", now, purchaseTime),
                    cancellationToken);
                return MonetizationPurchaseDecision.Blocked("awaiting_acknowledgement", MonetizationPurchaseState.Purchased, waiting.PurchaseId, product.EntitlementKey);
            }

            state = MonetizationPurchaseState.Acknowledged;
        }

        var settled = await store.RecordPurchaseAsync(
            BuildPurchase(existing, subjectId, product, verification.OrderId ?? request.OrderId, tokenHash,
                state, acknowledged: true, verified: true, null, now, purchaseTime),
            cancellationToken);
        return await GrantAccessAsync(settled, product, subjectId, "access_granted", now, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MonetizationPurchaseDecision>> RestorePurchasesAsync(
        string subjectId,
        string platform,
        IReadOnlyCollection<string> purchaseTokens,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId) || purchaseTokens is null || purchaseTokens.Count == 0)
            return [];

        var settings = await configuration.GetAsync(cancellationToken);
        if (settings.KillSwitch || !settings.MonetizationEnabled)
            return [MonetizationPurchaseDecision.Blocked("monetization_disabled")];

        var normalizedSubject = subjectId.Trim();
        var now = timeProvider.GetUtcNow();
        var decisions = new List<MonetizationPurchaseDecision>();

        foreach (var token in purchaseTokens.Where(token => !string.IsNullOrWhiteSpace(token)))
        {
            var purchase = await store.FindPurchaseByTokenHashAsync(HashPurchaseToken(token.Trim()), cancellationToken);
            if (purchase is null)
            {
                decisions.Add(MonetizationPurchaseDecision.Blocked("purchase_not_found"));
                continue;
            }

            if (!string.IsNullOrWhiteSpace(purchase.SubjectId) &&
                !string.Equals(purchase.SubjectId, normalizedSubject, StringComparison.Ordinal))
            {
                decisions.Add(MonetizationPurchaseDecision.Blocked("purchase_token_owned_by_other_subject", purchase.State, purchase.PurchaseId));
                continue;
            }

            if (!string.Equals(purchase.Platform, platform, StringComparison.OrdinalIgnoreCase))
            {
                decisions.Add(MonetizationPurchaseDecision.Blocked("platform_not_supported", purchase.State, purchase.PurchaseId));
                continue;
            }

            if (IsTerminalWithoutAccess(purchase.State))
            {
                decisions.Add(MonetizationPurchaseDecision.Blocked(ReversalCode(purchase.State), purchase.State, purchase.PurchaseId));
                continue;
            }

            if (!IsFullyVerified(purchase.State))
            {
                decisions.Add(MonetizationPurchaseDecision.Blocked("purchase_not_restorable", purchase.State, purchase.PurchaseId));
                continue;
            }

            var product = settings.FindProduct(purchase.ProductKey);
            var entitlementKey = product?.EntitlementKey ??
                (await store.ListActiveEntitlementsAsync(normalizedSubject, now, cancellationToken)
                    .ConfigureAwait(false)).FirstOrDefault(existing => existing.PurchaseId == purchase.PurchaseId)?.EntitlementKey;
            if (string.IsNullOrWhiteSpace(entitlementKey))
            {
                decisions.Add(MonetizationPurchaseDecision.Blocked("entitlement_not_granted", purchase.State, purchase.PurchaseId));
                continue;
            }

            var active = await store.FindActiveEntitlementAsync(normalizedSubject, entitlementKey!, now, cancellationToken);
            if (active is not null)
            {
                decisions.Add(new MonetizationPurchaseDecision(true, "access_restored", purchase.State, purchase.PurchaseId, entitlementKey));
                continue;
            }

            if (product is null || !product.IsConfiguredForProduction)
            {
                decisions.Add(MonetizationPurchaseDecision.Blocked("product_not_configured", purchase.State, purchase.PurchaseId));
                continue;
            }

            decisions.Add(await GrantAccessAsync(purchase, product, normalizedSubject, "access_restored", now, cancellationToken));
        }

        return decisions;
    }

    /// <inheritdoc />
    public async Task<MonetizationPurchaseDecision> RevokePurchaseAsync(
        string productKey,
        string orderId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productKey) || string.IsNullOrWhiteSpace(orderId))
            return MonetizationPurchaseDecision.Blocked("purchase_not_found");

        var purchase = await store.FindPurchaseByOrderIdAsync(productKey.Trim(), orderId.Trim(), cancellationToken);
        if (purchase is null)
            return MonetizationPurchaseDecision.Blocked("purchase_not_found");

        var now = timeProvider.GetUtcNow();
        var state = string.Equals(reason, "refund", StringComparison.OrdinalIgnoreCase)
            ? MonetizationPurchaseState.Refunded
            : MonetizationPurchaseState.Revoked;

        await store.UpdatePurchaseStateAsync(
            purchase.PurchaseId, state, isAcknowledged: purchase.IsAcknowledged, isVerified: purchase.IsVerified,
            now, string.IsNullOrWhiteSpace(reason) ? "payment_reversed" : reason, cancellationToken);

        var revokedCount = await store.RevokeEntitlementsForPurchaseAsync(
            purchase.PurchaseId, now, string.IsNullOrWhiteSpace(reason) ? "payment_reversed" : reason, cancellationToken);

        return new MonetizationPurchaseDecision(
            false, state == MonetizationPurchaseState.Refunded ? "purchase_refunded" : "purchase_revoked",
            state, purchase.PurchaseId);
    }

    private static MonetizationPurchaseDecision? EvaluateSellGuards(
        MonetizationSettings settings,
        string? productKey,
        string? platform,
        string? purchaseToken)
    {
        if (settings.KillSwitch)
            return MonetizationPurchaseDecision.Blocked("kill_switch_active");
        if (!settings.MonetizationEnabled)
            return MonetizationPurchaseDecision.Blocked("monetization_disabled");
        if (!settings.IsProductionConfigured)
            return MonetizationPurchaseDecision.Blocked("monetization_not_configured");

        var product = settings.FindProduct(productKey);
        if (product is null)
            return MonetizationPurchaseDecision.Blocked("unknown_product");
        if (!string.Equals(product.Platform, platform, StringComparison.OrdinalIgnoreCase))
            return MonetizationPurchaseDecision.Blocked("platform_not_supported");
        if (product.IsConsumable)
            return MonetizationPurchaseDecision.Blocked("consumable_not_supported");
        if (!product.IsConfiguredForProduction)
            return MonetizationPurchaseDecision.Blocked("product_not_configured");
        if (string.IsNullOrWhiteSpace(purchaseToken))
            return MonetizationPurchaseDecision.Blocked("purchase_token_required");

        return null;
    }

    private async Task<MonetizationPurchaseDecision> GrantAccessAsync(
        MonetizationPurchase purchase,
        MonetizationProduct product,
        string subjectId,
        string code,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        DateTimeOffset? expiresAt = product.DurationDays > 0 ? now.AddDays(product.DurationDays) : null;
        await store.GrantEntitlementAsync(
            new PlayerEntitlement(
                Guid.NewGuid().ToString("N"), subjectId, product.EntitlementKey,
                PlayerEntitlementSource.PlayPurchase, purchase.PurchaseId, now, expiresAt,
                null, null, CreatedBy, BuildAudit(code, purchase.State)),
            cancellationToken);

        var active = await store.FindActiveEntitlementAsync(subjectId, product.EntitlementKey, now, cancellationToken);
        return active is null
            ? MonetizationPurchaseDecision.Blocked("entitlement_not_granted", purchase.State, purchase.PurchaseId, product.EntitlementKey)
            : new MonetizationPurchaseDecision(true, code, purchase.State, purchase.PurchaseId, product.EntitlementKey);
    }

    private MonetizationPurchase BuildPurchase(
        MonetizationPurchase? existing,
        string subjectId,
        MonetizationProduct product,
        string? orderId,
        string tokenHash,
        MonetizationPurchaseState state,
        bool acknowledged,
        bool verified,
        string? failureReason,
        DateTimeOffset now,
        DateTimeOffset? purchaseTimeUtc = null)
    {
        var settledAt = state is MonetizationPurchaseState.Acknowledged or MonetizationPurchaseState.Verified ? now : (DateTimeOffset?)null;
        return new MonetizationPurchase(
            existing?.PurchaseId ?? Guid.NewGuid().ToString("N"),
            subjectId,
            product.ProductKey,
            product.Platform,
            product.PlayProductId ?? string.Empty,
            string.IsNullOrWhiteSpace(orderId) ? existing?.OrderId : orderId.Trim(),
            tokenHash,
            state,
            acknowledged,
            verified,
            purchaseTimeUtc ?? existing?.PurchaseTimeUtc,
            verified ? now : existing?.VerifiedAtUtc,
            acknowledged ? settledAt : existing?.AcknowledgedAtUtc,
            state == MonetizationPurchaseState.Refunded ? now : existing?.RefundedAtUtc,
            state == MonetizationPurchaseState.Revoked ? now : existing?.RevokedAtUtc,
            failureReason,
            BuildAudit(failureReason ?? state.ToString().ToLowerInvariant(), state));
    }

    private static bool IsTerminalWithoutAccess(MonetizationPurchaseState state) =>
        state is MonetizationPurchaseState.Refunded or MonetizationPurchaseState.Revoked;

    private static bool IsFullyVerified(MonetizationPurchaseState state) =>
        state is MonetizationPurchaseState.Acknowledged or MonetizationPurchaseState.Verified;

    private static string ReversalCode(MonetizationPurchaseState state) =>
        state == MonetizationPurchaseState.Refunded ? "purchase_refunded" : "purchase_revoked";

    private static string HashPurchaseToken(string purchaseToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(purchaseToken))).ToLowerInvariant();

    private static string BuildAudit(string code, MonetizationPurchaseState state) =>
        JsonSerializer.Serialize(new { code, state = state.ToString().ToLowerInvariant(), createdBy = CreatedBy });
}
