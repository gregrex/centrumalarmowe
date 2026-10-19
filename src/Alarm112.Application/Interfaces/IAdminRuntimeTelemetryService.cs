using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface IAdminRuntimeTelemetryService
{
    Task<AdminRuntimeTelemetryDto> GetAsync(CancellationToken cancellationToken = default);
}
