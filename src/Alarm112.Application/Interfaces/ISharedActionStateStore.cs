namespace Alarm112.Application.Interfaces;

/// <summary>
/// Trwaly/wspoldzielony magazyn kolejki shared actions per sesja (docs/network/08).
/// Implementacje: <c>InMemorySharedActionStateStore</c> (dev/test/single-node) oraz
/// <c>RedisSharedActionStateStore</c> (multi-node). Koordynator jest bezstanowy - caly stan
/// kolejki zycia jest tutaj, a mutacje sa serializowane przez <see cref="IDistributedLockService"/>.
/// </summary>
public interface ISharedActionStateStore
{
    /// <summary>Wczytuje wszystkie wpadki kolejki dla sesji (pusta lista gdy brak).</summary>
    Task<IReadOnlyList<SharedActionEntryState>> LoadSessionAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>
    /// Zastepuje cala kolejke sesji podanymi wpadkami. <paramref name="ttl"/> to maksymalny czas
    /// przeycia klucza w magazynie (retencja); wyznacza go najdalszy termin w kolekcji.
    /// </summary>
    Task SaveSessionAsync(string sessionId, IReadOnlyList<SharedActionEntryState> entries, TimeSpan ttl, CancellationToken cancellationToken);
}
