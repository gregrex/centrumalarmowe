using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace Alarm112.AdminWeb.Services;

/// <summary>
/// Deny list for signed AdminWeb session tickets. A ticket stays cryptographically
/// valid until its expiry, so logout has to remember the value for the remaining
/// lifetime. Implementations decide how that deny list is shared between replicas.
/// </summary>
internal interface IAdminSessionRevocationStore
{
    void Revoke(string? ticket);

    bool IsRevoked(string? ticket);
}

/// <summary>
/// Composition root for the deny list: local cache first, shared store second.
/// Built from configuration so a single-node deployment keeps the in-memory list.
/// </summary>
internal static class AdminSessionRevocationStores
{
    public static IAdminSessionRevocationStore Create(IConfiguration configuration, ILogger logger)
    {
        IAdminSessionRevocationStore local = new AdminSessionRevocationTracker();

        var redisUrl = configuration["Redis:Url"] ?? configuration["REDIS_URL"];
        if (string.IsNullOrWhiteSpace(redisUrl))
        {
            return local;
        }

        try
        {
            var options = ConfigurationOptions.Parse(redisUrl);
            options.AbortOnConnectFail = false;
            options.ConnectTimeout = 3000;
            options.SyncTimeout = 3000;
            var multiplexer = ConnectionMultiplexer.Connect(options);
            logger.LogInformation("AdminWeb: ticket revocations shared through Redis for multi-replica logout");
            return new CompositeAdminSessionRevocationStore(local, new RedisAdminSessionRevocationStore(multiplexer), logger);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "AdminWeb: Redis unavailable for ticket revocation; keeping the local deny list only");
            return local;
        }
    }
}

/// <summary>
/// Local deny list plus a shared deny list. Revoking always writes both sides;
/// checking reads locally first and only then asks the shared store, so a replica
/// that logged the user out still rejects the ticket even if Redis goes away.
/// </summary>
internal sealed class CompositeAdminSessionRevocationStore(
    IAdminSessionRevocationStore local,
    IAdminSessionRevocationStore shared,
    ILogger logger) : IAdminSessionRevocationStore
{
    public void Revoke(string? ticket)
    {
        local.Revoke(ticket);
        if (string.IsNullOrEmpty(ticket))
        {
            return;
        }

        try
        {
            shared.Revoke(ticket);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "AdminWeb: shared revocation store rejected the ticket; the local deny list still applies");
        }
    }

    public bool IsRevoked(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            return false;
        }

        if (local.IsRevoked(ticket))
        {
            return true;
        }

        try
        {
            return shared.IsRevoked(ticket);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "AdminWeb: shared revocation store unavailable; falling back to the local deny list");
            return false;
        }
    }
}

/// <summary>
/// Shared deny list in Redis. Each revoked ticket becomes one key that expires on
/// its own, so no pruning job is needed and every AdminWeb replica sees the logout.
/// </summary>
internal sealed class RedisAdminSessionRevocationStore : IAdminSessionRevocationStore
{
    private const string KeyPrefix = "adminweb:revoked:";

    private readonly IDatabase _database;

    public RedisAdminSessionRevocationStore(IConnectionMultiplexer multiplexer)
    {
        _database = multiplexer.GetDatabase();
    }

    public void Revoke(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            return;
        }

        if (!AdminSessionTicket.TryReadFutureExpiry(ticket, out var expiresUtc))
        {
            return;
        }

        var lifetime = expiresUtc - DateTimeOffset.UtcNow;
        if (lifetime <= TimeSpan.Zero)
        {
            return;
        }

        _database.StringSet(
            CacheKey(ticket),
            expiresUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            lifetime);
    }

    public bool IsRevoked(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            return false;
        }

        var key = CacheKey(ticket);
        var stored = _database.StringGet(key);
        if (stored.IsNullOrEmpty)
        {
            return false;
        }

        if (long.TryParse(stored.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expirySeconds) &&
            DateTimeOffset.FromUnixTimeSeconds(expirySeconds) <= DateTimeOffset.UtcNow)
        {
            _database.KeyDelete(key);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Tickets are secrets, so only a digest is used as the Redis key.
    /// </summary>
    private static string CacheKey(string ticket)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(ticket));
        return KeyPrefix + Convert.ToHexString(digest).ToLowerInvariant();
    }
}
