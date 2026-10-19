using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

public interface ILegalComplianceService
{
    Task<LegalComplianceSettings> GetAsync(CancellationToken cancellationToken = default);
}
