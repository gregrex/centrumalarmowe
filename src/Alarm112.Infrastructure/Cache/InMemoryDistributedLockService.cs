using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;

namespace Alarm112.Infrastructure.Cache;

/// <summary>
/// In-process distributed lock — używa <see cref="SemaphoreSlim"/> per klucz.
/// Przeznaczony wyłącznie dla dev i testów. Nie działa w środowisku multi-node.
/// </summary>
public sealed class InMemoryDistributedLockService : IDistributedLockService
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var sem = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        if (!await sem.WaitAsync(0, cancellationToken))
            return null;
        return new SemaphoreReleaser(sem);
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable> AcquireAsync(string key, TimeSpan ttl, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var sem = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        if (!await sem.WaitAsync(timeout, cancellationToken))
            throw new TimeoutException($"Could not acquire lock for key '{key}' within {timeout.TotalSeconds:F1}s.");
        return new SemaphoreReleaser(sem);
    }

    private sealed class SemaphoreReleaser(SemaphoreSlim semaphore) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            semaphore.Release();
            return ValueTask.CompletedTask;
        }
    }
}
