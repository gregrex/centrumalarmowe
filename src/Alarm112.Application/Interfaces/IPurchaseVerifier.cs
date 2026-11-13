using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Weryfikacja zakupu u wydawcy płatności. Implementacja produkcyjna odpytuje
/// Google Play Developer API po stronie serwera; klient nigdy nie jest źródłem prawdy.
/// </summary>
public interface IPurchaseVerifier
{
    /// <summary>False oznacza, że weryfikacja jest niedostępna i sprzedaż musi zostać zablokowana.</summary>
    bool IsConfigured { get; }

    /// <summary>Weryfikuje token zakupu i zwraca autorytatywny stan płatności.</summary>
    Task<PurchaseVerificationResult> VerifyAndroidPurchaseAsync(
        string playProductId,
        string purchaseToken,
        CancellationToken cancellationToken = default);

    /// <summary>Potwierdza zakup u wydawcy; brak acka musi unieważnić zakup po oknie Play.</summary>
    Task<bool> AcknowledgeAndroidPurchaseAsync(
        string playProductId,
        string purchaseToken,
        CancellationToken cancellationToken = default);
}
