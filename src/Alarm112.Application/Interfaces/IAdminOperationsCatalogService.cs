using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface IAdminOperationsCatalogService
{
    Task<AdminOperationsCatalogDto> GetAsync(CancellationToken cancellationToken = default);
}
