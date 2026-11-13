using System.Text.Json.Serialization;

namespace Alarm112.Application.Models;

/// <summary>
/// Stan zakupu po stronie serwera. Odzwierciedla mowę Play Billing; żadna decyzja
/// nie może opierać się na statusie zgłoszonym wyłącznie przez aplikację kliencką.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MonetizationPurchaseState
{
    Pending,
    Purchased,
    Acknowledged,
    Verified,
    Refunded,
    Revoked
}

/// <summary>Źródło uprawnienia. Tylko play_purchase jest pokryte zweryfikowaną płatnością.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlayerEntitlementSource
{
    PlayPurchase,
    Promotion,
    Administrator
}

/// <summary>Stałe klucze uprawnień konsumowane przez warstwę reklam i treści.</summary>
public static class EntitlementKeys
{
    public const string AdsFree = "ads_free";
    public const string ContentPremium = "content_premium";
}

/// <summary>
/// Produkt cyfrowy zdefiniowany po stronie serwera. playProductId musi pokrywać się
/// z produktem w konsoli Play; puste wartości oznaczają, że sprzedaż nie jest skonfigurowana.
/// </summary>
public sealed record MonetizationProduct(
    string ProductKey,
    string? PlayProductId,
    string Platform,
    string EntitlementKey,
    int DurationDays,
    bool IsConsumable,
    string? PriceLabelPln)
{
    /// <summary>Sprawdza, czy produkt ma wymagany identyfikator Play i jest niekonsumowalny.</summary>
    public bool IsConfiguredForProduction =>
        !string.IsNullOrWhiteSpace(PlayProductId) &&
        !string.IsNullOrWhiteSpace(EntitlementKey) &&
        !IsConsumable &&
        DurationDays >= 0;
}

/// <summary>
/// Konfiguracja monetyzacji. Domyślnie wyłączona i z aktywnym kill switchem, żeby
/// żadna sprzedaż nie ruszyła bez decyzji operatora i poprawnych danych konsoli Play.
/// </summary>
public sealed record MonetizationSettings(
    string Version,
    bool MonetizationEnabled,
    bool KillSwitch,
    string? PlayPackageName,
    bool PlayBillingConfiguredForProduction,
    bool PlayServiceAccountConfigured,
    bool RealTimeDeveloperNotificationConfigured,
    IReadOnlyCollection<MonetizationProduct> Products)
{
    /// <summary>Warunki techniczne sprzedaży są spełnione; ocena kill switcha pozostaje osobna.</summary>
    public bool IsProductionConfigured =>
        !string.IsNullOrWhiteSpace(PlayPackageName) &&
        PlayBillingConfiguredForProduction &&
        PlayServiceAccountConfigured &&
        RealTimeDeveloperNotificationConfigured;

    /// <summary>Centralna brama: sprzedaż możliwa tylko przy włączonej monetyzacji i bez kill switcha.</summary>
    public bool IsSellingAllowed => MonetizationEnabled && !KillSwitch && IsProductionConfigured;

    /// <summary>Przyczyny blokady sprzedaży, raportowane w gotowości administratora.</summary>
    public IReadOnlyList<string> MissingProductionRequirements
    {
        get
        {
            var missing = new List<string>();
            if (KillSwitch)
                missing.Add(nameof(KillSwitch));
            if (!MonetizationEnabled)
                missing.Add(nameof(MonetizationEnabled));
            if (string.IsNullOrWhiteSpace(PlayPackageName))
                missing.Add(nameof(PlayPackageName));
            if (!PlayBillingConfiguredForProduction)
                missing.Add(nameof(PlayBillingConfiguredForProduction));
            if (!PlayServiceAccountConfigured)
                missing.Add(nameof(PlayServiceAccountConfigured));
            if (!RealTimeDeveloperNotificationConfigured)
                missing.Add(nameof(RealTimeDeveloperNotificationConfigured));
            if (!Products.Any(product => product.IsConfiguredForProduction))
                missing.Add(nameof(Products));
            return missing;
        }
    }

    /// <summary>Szuka produktu po kluczu, ignorując wielkość liter.</summary>
    public MonetizationProduct? FindProduct(string? productKey) =>
        string.IsNullOrWhiteSpace(productKey)
            ? null
            : Products.FirstOrDefault(product =>
                string.Equals(product.ProductKey, productKey, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Rekord zakupu trzymany po stronie serwera; purchase_token_hash to skrót SHA-256.</summary>
public sealed record MonetizationPurchase(
    string PurchaseId,
    string? SubjectId,
    string ProductKey,
    string Platform,
    string PlayProductId,
    string? OrderId,
    string PurchaseTokenHash,
    MonetizationPurchaseState State,
    bool IsAcknowledged,
    bool IsVerified,
    DateTimeOffset? PurchaseTimeUtc,
    DateTimeOffset? VerifiedAtUtc,
    DateTimeOffset? AcknowledgedAtUtc,
    DateTimeOffset? RefundedAtUtc,
    DateTimeOffset? RevokedAtUtc,
    string? FailureReason,
    string AuditData);

/// <summary>Trwałe uprawnienie gracza; wygasa po expires_at_utc albo gdy ustawiono revoked_at_utc.</summary>
public sealed record PlayerEntitlement(
    string EntitlementId,
    string SubjectId,
    string EntitlementKey,
    PlayerEntitlementSource Source,
    string? PurchaseId,
    DateTimeOffset GrantedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    DateTimeOffset? RevokedAtUtc,
    string? RevocationReason,
    string CreatedBy,
    string AuditData);

/// <summary>Żądanie weryfikacji zakupu z klienta. Zawsze traktowane jako niezaufane.</summary>
public sealed record VerifyPurchaseRequest(
    string? SubjectId,
    string ProductKey,
    string Platform,
    string? PurchaseToken,
    string? OrderId);

/// <summary>
/// Rezultat weryfikacji po stronie wydawcy. IsVerified oznacza autorytatywną odpowiedź
/// Google; State mówi, co ta odpowiedź oznacza dla dostępu.
/// </summary>
public sealed record PurchaseVerificationResult(
    bool IsVerified,
    MonetizationPurchaseState State,
    string Code,
    string? OrderId = null,
    DateTimeOffset? PurchaseTimeUtc = null)
{
    public static PurchaseVerificationResult Failure(string code) =>
        new(false, MonetizationPurchaseState.Pending, code);
}

/// <summary>Decyzja monetyzacyjna zwracana klientowi; nie zawiera tokenów ani sekretów.</summary>
public sealed record MonetizationPurchaseDecision(
    bool HasAccess,
    string Code,
    MonetizationPurchaseState State,
    string? PurchaseId = null,
    string? EntitlementKey = null)
{
    public static MonetizationPurchaseDecision Blocked(
        string code,
        MonetizationPurchaseState state = MonetizationPurchaseState.Pending,
        string? purchaseId = null,
        string? entitlementKey = null) => new(false, code, state, purchaseId, entitlementKey);
}
