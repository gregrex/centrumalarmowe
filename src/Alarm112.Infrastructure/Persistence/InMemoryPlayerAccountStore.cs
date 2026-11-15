using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>
/// Konta graczy w pamieci procesu. Nazwa usera jest indeksem unikalnym, a wyScig
/// dwoch rejestracji tej samej nazwy konczy sie wyjatkiem InvalidOperationException.
/// </summary>
public sealed class InMemoryPlayerAccountStore : IPlayerAccountStore
{
    private readonly ConcurrentDictionary<string, PlayerAccount> _accounts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _usernames = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<PlayerAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        var normalized = (username ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized.Length == 0 || !_usernames.TryGetValue(normalized, out var accountId))
            return Task.FromResult<PlayerAccount?>(null);

        return Task.FromResult(_accounts.TryGetValue(accountId, out var account) ? account : null);
    }

    /// <inheritdoc />
    public Task<PlayerAccount?> FindByAccountIdAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var key = (accountId ?? string.Empty).Trim();
        return Task.FromResult(key.Length > 0 && _accounts.TryGetValue(key, out var account) ? account : null);
    }

    /// <inheritdoc />
    public Task<PlayerAccount> CreateAsync(PlayerAccount account, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (!_usernames.TryAdd(account.Username, account.AccountId) ||
            !_accounts.TryAdd(account.AccountId, account))
            throw new InvalidOperationException("Player account already exists.");

        return Task.FromResult(account);
    }

    /// <inheritdoc />
    public Task MarkLoginAsync(string accountId, DateTimeOffset whenUtc, CancellationToken cancellationToken = default)
    {
        var key = (accountId ?? string.Empty).Trim();
        _accounts.AddOrUpdate(
            key,
            static _ => throw new InvalidOperationException("Player account not found."),
            (_, current) => current with { LastLoginAtUtc = whenUtc });
        return Task.CompletedTask;
    }
}
