using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Advertising;

/// <summary>
/// Fail-closed placeholder weryfikacji Play Billing. Zwraca IsConfigured=false, wiec
/// endpoint weryfikacji odpowiada 503 i zadna platnosc nie moze odblokowac tresci.
/// </summary>
/// <remarks>
/// PUNKT INTEGRACJI: zastapic realnym klientem Google Play Developer API
/// (purchases.products.get oraz purchases.products.acknowledge) z service accountem
/// VPS-a i wylaczona zgoda klientowska. Wymaga tez subskrypcji powiadomien RTDN
/// (Real-Time Developer Notifications), zeby refund byl widoczny bez reverify.
/// </remarks>
public sealed class UnavailablePurchaseVerifier : IPurchaseVerifier
{
    /// <inheritdoc />
    public bool IsConfigured => false;

    /// <inheritdoc />
    public Task<PurchaseVerificationResult> VerifyAndroidPurchaseAsync(
        string playProductId,
        string purchaseToken,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(PurchaseVerificationResult.Failure("verifier_not_configured"));

    /// <inheritdoc />
    public Task<bool> AcknowledgeAndroidPurchaseAsync(
        string playProductId,
        string purchaseToken,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(false);
}
