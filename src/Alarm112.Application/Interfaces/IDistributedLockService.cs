namespace Alarm112.Application.Interfaces;

/// <summary>
/// Distributed mutual exclusion lock.
/// Implementacje: <c>RedisDistributedLockService</c> (produkcja), <c>InMemoryDistributedLockService</c> (dev/test).
/// </summary>
public interface IDistributedLockService
{
    /// <summary>
    /// Próbuje nabyć wyłączny lock dla klucza <paramref name="key"/>.
    /// </summary>
    /// <param name="key">Unikalny klucz zasobu (np. <c>"session:{id}"</c>).</param>
    /// <param name="ttl">Maksymalny czas trzymania locka — zapobiega zakleszczeniu przy awarii węzła.</param>
    /// <param name="cancellationToken">Token anulowania.</param>
    /// <returns>
    /// <see cref="IAsyncDisposable"/> zwalniający lock po <c>await using</c>,
    /// lub <c>null</c> gdy lock jest zajęty przez inny węzeł.
    /// </returns>
    Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken);

    /// <summary>
    /// Pobiera lock blokująco — czeka maksymalnie <paramref name="timeout"/> na zwolnienie.
    /// Rzuca <see cref="TimeoutException"/> po przekroczeniu czasu oczekiwania.
    /// </summary>
    Task<IAsyncDisposable> AcquireAsync(string key, TimeSpan ttl, TimeSpan timeout, CancellationToken cancellationToken);
}
