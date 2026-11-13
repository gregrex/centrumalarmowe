using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Trwały store zakupów i uprawnień. Implementacja produkcyjna musi zapewnić
/// idempotentność (orderId + produkt) oraz unikalność aktywnego uprawnienia.
/// </summary>
public interface IEntitlementStore
{
    Task<MonetizationPurchase> RecordPurchaseAsync(MonetizationPurchase purchase, CancellationToken cancellationToken = default);
    Task<MonetizationPurchase?> GetPurchaseByIdAsync(string purchaseId, CancellationToken cancellationToken = default);
    Task<MonetizationPurchase?> FindPurchaseByTokenHashAsync(string purchaseTokenHash, CancellationToken cancellationToken = default);
    Task<MonetizationPurchase?> FindPurchaseByOrderIdAsync(string productKey, string orderId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonetizationPurchase>> ListPurchasesAsync(string subjectId, CancellationToken cancellationToken = default);
    Task<MonetizationPurchase?> UpdatePurchaseStateAsync(
        string purchaseId,
        MonetizationPurchaseState state,
        bool isAcknowledged,
        bool isVerified,
        DateTimeOffset now,
        string? failureReason,
        CancellationToken cancellationToken = default);

    Task<PlayerEntitlement> GrantEntitlementAsync(PlayerEntitlement entitlement, CancellationToken cancellationToken = default);
    Task<PlayerEntitlement?> FindActiveEntitlementAsync(string subjectId, string entitlementKey, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlayerEntitlement>> ListActiveEntitlementsAsync(string subjectId, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<int> RevokeEntitlementsForPurchaseAsync(string purchaseId, DateTimeOffset now, string reason, CancellationToken cancellationToken = default);
}
