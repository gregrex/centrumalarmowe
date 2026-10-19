using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface ITelemetryService
{
    Task<TelemetryEventAcceptedDto> IngestAsync(
        TelemetryEventRequestDto request,
        CancellationToken cancellationToken = default);

    Task<AdminTelemetryDashboardDto> GetDashboardAsync(
        DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null,
        int limit = 500,
        CancellationToken cancellationToken = default);
}
