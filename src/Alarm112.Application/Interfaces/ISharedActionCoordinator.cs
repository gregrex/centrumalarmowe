using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Kolejka potwierdzan shared actions (docs/network/08_SHARED_ACTION_LOCKS_AND_ACKS.md).
/// Pierwszy request dla sharedActionId zaklada lock, quorum = wszystkie RequiredRoles,
/// retry jest idempotentne, sprzeczne akcje na tym samym incydencie nie sa laczone.
/// Koordynator jest bezstanowy - caly stan kolejki zycia w <see cref="ISharedActionStateStore"/>,
/// a mutacje per sesja sa serializowane (lock lokalny + opcjonalny <see cref="IDistributedLockService"/>),
/// dzieki czemu wiele wezlow API widzi spojna kolejke (multi-node).
/// </summary>
public interface ISharedActionCoordinator
{
    /// <summary>Rejestruje ACK roli dla sharedActionId i zwraca biezacy stan kolejki jako ACK.</summary>
    Task<SharedActionAckDto> SubmitAsync(string sessionId, SharedActionDto action, CancellationToken cancellationToken);

    /// <summary>Zwraca pelna kolejke shared actions sesji (pending/resolved/conflict/expired) wraz z timeline.</summary>
    Task<SharedActionQueueDto> GetQueueAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>Liczba akcji oczekujacych na quorum (do telemetrii round state).</summary>
    Task<int> CountAwaitingAckAsync(string sessionId, CancellationToken cancellationToken);
}
