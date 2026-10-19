using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface IAdminScenarioCatalogService
{
    Task<AdminScenarioCatalogDto> GetAsync(CancellationToken cancellationToken);

    Task<AdminScenarioCatalogDto> ValidateAsync(string json, CancellationToken cancellationToken = default);
}
