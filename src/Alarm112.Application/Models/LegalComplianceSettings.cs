namespace Alarm112.Application.Models;

/// <summary>Centralny profil prawny; brak danych blokuje gotowość produkcyjną.</summary>
public sealed record LegalComplianceSettings(
    string Version,
    string LegalEntityName,
    string ShortName,
    string RegisteredAddress,
    string Krs,
    string Nip,
    string Regon,
    string ShareCapital,
    string CompanyWebsite,
    string LegalContactEmail,
    string PrivacyContactEmail,
    string CustomerSupportEmail,
    string ComplaintEmail,
    string SubscriptionCancellationEmail,
    string DsaContactEmail,
    string AccessibilityContactEmail,
    string CustomerSupportPhone,
    string BusinessCorrespondenceAddress,
    bool KrsVerified,
    bool OperatorRoleApproved,
    bool DocumentsApproved,
    bool IsConsumerService,
    bool AllowsMinors,
    bool UsesArtificialIntelligence,
    bool AllowsUserGeneratedContent)
{
    public IReadOnlyCollection<string> MissingProductionRequirements =>
    [
        ..Required(LegalContactEmail, nameof(LegalContactEmail)),
        ..Required(PrivacyContactEmail, nameof(PrivacyContactEmail)),
        ..Required(CustomerSupportEmail, nameof(CustomerSupportEmail)),
        ..Required(ComplaintEmail, nameof(ComplaintEmail)),
        ..Required(AccessibilityContactEmail, nameof(AccessibilityContactEmail)),
        ..Required(BusinessCorrespondenceAddress, nameof(BusinessCorrespondenceAddress)),
        ..Missing(KrsVerified, "KrsVerified"),
        ..Missing(OperatorRoleApproved, "OperatorRoleApproved"),
        ..Missing(DocumentsApproved, "DocumentsApproved")
    ];

    public bool IsProductionReady => MissingProductionRequirements.Count == 0;

    private static IEnumerable<string> Required(string value, string name) =>
        string.IsNullOrWhiteSpace(value) ? [name] : [];

    private static IEnumerable<string> Missing(bool condition, string name) =>
        condition ? Array.Empty<string>() : new[] { name };
}
