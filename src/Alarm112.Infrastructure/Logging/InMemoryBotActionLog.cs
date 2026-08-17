using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Infrastructure.Logging;

/// <summary>
/// In-memory ring-buffer przechowujący ostatnie 10 akcji bota per sesja.
/// Używany w testach i local dev. Produkcja powinna zastąpić Redis-backed implementacją.
/// </summary>
public sealed class InMemoryBotActionLog : IBotActionLog
{
    private const int Cap = 10;

    private readonly ConcurrentDictionary<string, LinkedList<BotActionLogEntry>> _logs = new();

    public Task AppendAsync(BotActionLogEntry entry, CancellationToken cancellationToken = default)
    {
        var list = _logs.GetOrAdd(entry.SessionId, _ => new LinkedList<BotActionLogEntry>());
        lock (list)
        {
            list.AddLast(entry);
            while (list.Count > Cap)
                list.RemoveFirst();
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BotActionLogEntry>> GetRecentAsync(
        string sessionId, int count = 10, CancellationToken cancellationToken = default)
    {
        if (!_logs.TryGetValue(sessionId, out var list))
            return Task.FromResult<IReadOnlyList<BotActionLogEntry>>(Array.Empty<BotActionLogEntry>());

        lock (list)
        {
            var result = list.TakeLast(Math.Min(count, Cap)).ToList();
            return Task.FromResult<IReadOnlyList<BotActionLogEntry>>(result);
        }
    }
}
