using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;

namespace Alarm112.Infrastructure.Cache;

/// <summary>
/// <see cref="ISharedActionStateStore"/> trzymajacy kolejke shared actions w pamieci procesu.
/// Uzywany w dev/test i na single-node, gdy Redis nie jest skonfigurowany.
/// Serializacja mutacji per sesja lezy po stronie koordynatora (lock lokalny / rozproszony).
/// </summary>
public sealed class InMemorySharedActionStateStore : ISharedActionStateStore
{
    private sealed record Snapshot(List<SharedActionEntryState> Entries, DateTimeOffset ExpiresAtUtc);

    private readonly ConcurrentDictionary<string, Snapshot> _store = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<IReadOnlyList<SharedActionEntryState>> LoadSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (_store.TryGetValue(sessionId, out var snapshot))
        {
            if (snapshot.ExpiresAtUtc > DateTimeOffset.UtcNow)
                return Task.FromResult<IReadOnlyList<SharedActionEntryState>>(snapshot.Entries);
            _store.TryRemove(sessionId, out _);
        }

        return Task.FromResult<IReadOnlyList<SharedActionEntryState>>(Array.Empty<SharedActionEntryState>());
    }

    /// <inheritdoc />
    public Task SaveSessionAsync(string sessionId, IReadOnlyList<SharedActionEntryState> entries, TimeSpan ttl, CancellationToken cancellationToken)
    {
        if (entries.Count == 0)
        {
            _store.TryRemove(sessionId, out _);
            return Task.CompletedTask;
        }

        var copy = entries as List<SharedActionEntryState> ?? new List<SharedActionEntryState>(entries);
        _store[sessionId] = new Snapshot(copy, DateTimeOffset.UtcNow.Add(ttl));
        return Task.CompletedTask;
    }
}
