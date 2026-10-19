using Alarm112.Application.Models;

namespace Alarm112.Api.Tests;

public sealed class LegalComplianceSettingsTests
{
    [Fact]
    public void IncompleteProfileIsNotProductionReady()
    {
        var settings = new LegalComplianceSettings(
            "1.0-demo", "GBCOM", "GBCOM", "", "0000238955", "", "", "", "",
            "", "", "", "", "", "", "", "", "",
            false, false, false, false, false, true, false);

        Assert.False(settings.IsProductionReady);
        Assert.Contains(nameof(LegalComplianceSettings.LegalContactEmail), settings.MissingProductionRequirements);
        Assert.Contains(nameof(LegalComplianceSettings.KrsVerified), settings.MissingProductionRequirements);
        Assert.Contains(nameof(LegalComplianceSettings.DocumentsApproved), settings.MissingProductionRequirements);
    }

    [Fact]
    public void CompleteProfileIsProductionReady()
    {
        var settings = new LegalComplianceSettings(
            "1.0", "GBCOM", "GBCOM", "Adres", "0000238955", "NIP", "REGON", "Kapitał", "https://example.test",
            "legal@example.test", "privacy@example.test", "support@example.test", "complaints@example.test",
            "cancel@example.test", "dsa@example.test", "accessibility@example.test", "+48123456789", "Adres",
            true, true, true, true, false, true, false);

        Assert.True(settings.IsProductionReady);
        Assert.Empty(settings.MissingProductionRequirements);
    }
}
