using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Obsługuje akcje dyspozytora: assign / reroute / reinforce / hold.
/// Idempotentne (deduplication przez CorrelationId).
/// </summary>
public interface IDispatchActionService
{
    Task<DispatchActionResultDto> ExecuteAsync(
        string sessionId,
        DispatchActionDto action,
        CancellationToken cancellationToken);
}
