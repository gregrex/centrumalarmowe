using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

public sealed class LegalComplianceService(IContentBundleLoader loader) : ILegalComplianceService
{
    public Task<LegalComplianceSettings> GetAsync(CancellationToken cancellationToken = default) =>
        loader.LoadConfigAsync<LegalComplianceSettings>("legal.settings.json", cancellationToken);
}
