namespace Alarm112.Application.Interfaces;

/// <summary>
/// Abstrakacja nad rozproszonym cache (Redis w produkcji, InMemory w testach).
/// Używana przez SessionService i DispatchActionService do idempotency cache i cooldownów jednostek.
/// </summary>
public interface IDistributedCacheService
{
    /// <summary>Pobiera wartość z cache. Zwraca <c>null</c> jeśli klucz nie istnieje lub wygasł.</summary>
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class;

    /// <summary>Zapisuje wartość w cache z podanym TTL.</summary>
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// Usuwa klucz z cache.
    /// </summary>
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomicznie inkrementuje licznik dla klucza i ustawia TTL przy pierwszym wywołaniu.
    /// Używane do rate limiting per IP/węzeł.
    /// </summary>
    /// <returns>Nowa wartość licznika, lub <c>null</c> gdy implementacja nie wspiera INCR (InMemory fallback).</returns>
    Task<long?> IncrementAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomic get-or-set: pobiera wartość lub tworzy ją za pomocą <paramref name="factory"/>, zapisuje z TTL.
    /// Gwarantuje że factory jest wywoływana maksymalnie raz per klucz.
    /// </summary>
    Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class;
}
