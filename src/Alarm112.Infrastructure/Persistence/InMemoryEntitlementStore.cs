using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>
/// Przechowuje zakupy i uprawnienia w pamieci (dev/test). Semantyka jest identyczna jak
/// w implementacji postgresowej: idempotentnosc po orderId, jeden aktywny.entitlement
/// na subject oraz laczenie zakupow po skrocie tokenu.
/// </summary>
public sealed class InMemoryEntitlementStore : IEntitlementStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, MonetizationPurchase> _purchases = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PlayerEntitlement> _entitlements = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<MonetizationPurchase> RecordPurchaseAsync(
        MonetizationPurchase purchase,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(purchase);

        lock (_gate)
        {
            var clash = _purchases.Values.FirstOrDefault(existing =>
                existing.PurchaseId != purchase.PurchaseId &&
                string.Equals(existing.PurchaseTokenHash, purchase.PurchaseTokenHash, StringComparison.OrdinalIgnoreCase));
            if (clash is not null)
                return Task.FromResult(clash);

            _purchases[purchase.PurchaseId] = purchase;
        }

        return Task.FromResult(purchase);
    }

    /// <inheritdoc />
    public Task<MonetizationPurchase?> GetPurchaseByIdAsync(string purchaseId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_purchases.TryGetValue(purchaseId ?? string.Empty, out var purchase) ? purchase : null);
    }

    /// <inheritdoc />
    public Task<MonetizationPurchase?> FindPurchaseByTokenHashAsync(string purchaseTokenHash, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(purchaseTokenHash))
            return Task.FromResult<MonetizationPurchase?>(null);

        lock (_gate)
            return Task.FromResult(_purchases.Values.FirstOrDefault(purchase =>
                string.Equals(purchase.PurchaseTokenHash, purchaseTokenHash, StringComparison.OrdinalIgnoreCase)));
    }

    /// <inheritdoc />
    public Task<MonetizationPurchase?> FindPurchaseByOrderIdAsync(
        string productKey,
        string orderId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productKey) || string.IsNullOrWhiteSpace(orderId))
            return Task.FromResult<MonetizationPurchase?>(null);

        lock (_gate)
            return Task.FromResult(_purchases.Values.FirstOrDefault(purchase =>
                purchase.State != MonetizationPurchaseState.Revoked &&
                string.Equals(purchase.ProductKey, productKey, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(purchase.OrderId, orderId, StringComparison.OrdinalIgnoreCase)));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<MonetizationPurchase>> ListPurchasesAsync(string subjectId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId))
            return Task.FromResult<IReadOnlyList<MonetizationPurchase>>([]);

        lock (_gate)
            return Task.FromResult<IReadOnlyList<MonetizationPurchase>>(_purchases.Values
                .Where(purchase => string.Equals(purchase.SubjectId, subjectId, StringComparison.Ordinal))
                .OrderByDescending(purchase => purchase.PurchaseTimeUtc ?? DateTimeOffset.MinValue)
                .ToArray());
    }

    /// <inheritdoc />
    public Task<MonetizationPurchase?> UpdatePurchaseStateAsync(
        string purchaseId,
        MonetizationPurchaseState state,
        bool isAcknowledged,
        bool isVerified,
        DateTimeOffset now,
        string? failureReason,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_purchases.TryGetValue(purchaseId ?? string.Empty, out var current))
                return Task.FromResult<MonetizationPurchase?>(null);

            var updated = current with
            {
                State = state,
                IsAcknowledged = isAcknowledged,
                IsVerified = isVerified,
                VerifiedAtUtc = isVerified ? current.VerifiedAtUtc ?? now : current.VerifiedAtUtc,
                AcknowledgedAtUtc = isAcknowledged ? current.AcknowledgedAtUtc ?? now : current.AcknowledgedAtUtc,
                RefundedAtUtc = state == MonetizationPurchaseState.Refunded ? current.RefundedAtUtc ?? now : current.RefundedAtUtc,
                RevokedAtUtc = state == MonetizationPurchaseState.Revoked ? current.RevokedAtUtc ?? now : current.RevokedAtUtc,
                FailureReason = failureReason
            };
            _purchases[purchaseId!] = updated;
            return Task.FromResult<MonetizationPurchase?>(updated);
        }
    }

    /// <inheritdoc />
    public Task<PlayerEntitlement> GrantEntitlementAsync(
        PlayerEntitlement entitlement,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entitlement);

        lock (_gate)
        {
            var active = FindActiveLocked(entitlement.SubjectId, entitlement.EntitlementKey, entitlement.GrantedAtUtc);
            if (active is not null)
                return Task.FromResult(active);

            _entitlements[entitlement.EntitlementId] = entitlement;
        }

        return Task.FromResult(entitlement);
    }

    /// <inheritdoc />
    public Task<PlayerEntitlement?> FindActiveEntitlementAsync(
        string subjectId,
        string entitlementKey,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(FindActiveLocked(subjectId, entitlementKey, now));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PlayerEntitlement>> ListActiveEntitlementsAsync(
        string subjectId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId))
            return Task.FromResult<IReadOnlyList<PlayerEntitlement>>([]);

        lock (_gate)
            return Task.FromResult<IReadOnlyList<PlayerEntitlement>>(_entitlements.Values
                .Where(entitlement => IsEntitlementActive(entitlement, subjectId, now))
                .OrderByDescending(entitlement => entitlement.GrantedAtUtc)
                .ToArray());
    }

    /// <inheritdoc />
    public Task<int> RevokeEntitlementsForPurchaseAsync(
        string purchaseId,
        DateTimeOffset now,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(purchaseId))
            return Task.FromResult(0);

        lock (_gate)
        {
            var targets = _entitlements.Values
                .Where(entitlement => string.Equals(entitlement.PurchaseId, purchaseId, StringComparison.Ordinal) &&
                                      entitlement.RevokedAtUtc is null)
                .ToArray();

            foreach (var entitlement in targets)
                _entitlements[entitlement.EntitlementId] = entitlement with
                {
                    RevokedAtUtc = now,
                    RevocationReason = string.IsNullOrWhiteSpace(reason) ? "payment_reversed" : reason
                };

            return Task.FromResult(targets.Length);
        }
    }

    private PlayerEntitlement? FindActiveLocked(string? subjectId, string? entitlementKey, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(subjectId) || string.IsNullOrWhiteSpace(entitlementKey))
            return null;

        return _entitlements.Values.FirstOrDefault(entitlement => IsEntitlementActive(entitlement, subjectId, now) &&
            string.Equals(entitlement.EntitlementKey, entitlementKey, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsEntitlementActive(PlayerEntitlement entitlement, string subjectId, DateTimeOffset now) =>
        entitlement.RevokedAtUtc is null &&
        string.Equals(entitlement.SubjectId, subjectId, StringComparison.Ordinal) &&
        (entitlement.ExpiresAtUtc is null || entitlement.ExpiresAtUtc > now);
}
