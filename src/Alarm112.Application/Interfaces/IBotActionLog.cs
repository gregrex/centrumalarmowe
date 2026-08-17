using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Rejestruje i odczytuje akcje botów w ring-buffer (ostatnie 10 wpisów per sesja).
/// Implementacja może korzystać z cache (Redis/InMemory).
/// </summary>
public interface IBotActionLog
{
    /// <summary>Dopisuje wpis do ring-buffera sesji (cap = 10).</summary>
    Task AppendAsync(BotActionLogEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Zwraca ostatnie N wpisów (max 10) dla podanej sesji.</summary>
    Task<IReadOnlyList<BotActionLogEntry>> GetRecentAsync(string sessionId, int count = 10, CancellationToken cancellationToken = default);
}
