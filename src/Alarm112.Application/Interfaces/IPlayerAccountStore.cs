using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Przechowywanie kont graczy. Implementacje pamieciowa i PostgreSQL daja te same
/// zachowanie: unikalnosc nazwy usera oraz brak materialow haslowych poza kolumna hash.
/// Wyjatek InvalidOperationException oznacza, ze nazwa usera zostala zajeta w wyScigu.
/// </summary>
public interface IPlayerAccountStore
{
    Task<PlayerAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default);

    Task<PlayerAccount?> FindByAccountIdAsync(string accountId, CancellationToken cancellationToken = default);

    Task<PlayerAccount> CreateAsync(PlayerAccount account, CancellationToken cancellationToken = default);

    Task MarkLoginAsync(string accountId, DateTimeOffset whenUtc, CancellationToken cancellationToken = default);
}
