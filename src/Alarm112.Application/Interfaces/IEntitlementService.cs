using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Jedno miejsce decyzyjne monetyzacji: katalog, weryfikacja zakupu, restore i decyzja
/// o dostępie. Wszystkie ścieżki są fail-closed, gdy płatność nie jest zweryfikowana.
/// </summary>
public interface IEntitlementService
{
    /// <summary>Zwraca produkty możliwe do sprzedaży w tym środowisku.</summary>
    Task<IReadOnlyList<MonetizationProduct>> GetCatalogAsync(CancellationToken cancellationToken = default);

    /// <summary>Aktywne uprawnienia podmiotu wraz z przyczyną blokady, gdy monetyzacja jest wyłączona.</summary>
    Task<IReadOnlyList<PlayerEntitlement>> GetEntitlementsAsync(string subjectId, CancellationToken cancellationToken = default);

    /// <summary>Sprawdza pojedyncze uprawnienie z uwzględnieniem wygaśnięcia.</summary>
    Task<bool> HasEntitlementAsync(string subjectId, string entitlementKey, CancellationToken cancellationToken = default);

    /// <summary>Weryfikuje zakup u wydawcy, zapisuje stan i przyznaje albo cofa uprawnienie.</summary>
    Task<MonetizationPurchaseDecision> VerifyPurchaseAsync(VerifyPurchaseRequest request, CancellationToken cancellationToken = default);

    /// <summary>Odtwarza zakupy po tokenach; nie tworzy duplikatów uprawnień.</summary>
    Task<IReadOnlyList<MonetizationPurchaseDecision>> RestorePurchasesAsync(
        string subjectId,
        string platform,
        IReadOnlyCollection<string> purchaseTokens,
        CancellationToken cancellationToken = default);

    /// <summary>Cofa zakup i uprawnienia na podstawie zdarzenia wydawcy (refund/revoked).</summary>
    Task<MonetizationPurchaseDecision> RevokePurchaseAsync(
        string productKey,
        string orderId,
        string reason,
        CancellationToken cancellationToken = default);
}
