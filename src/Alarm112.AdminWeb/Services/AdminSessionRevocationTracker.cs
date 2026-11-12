using System.Collections.Concurrent;
using System.Globalization;

namespace Alarm112.AdminWeb.Services;

/// <summary>
/// In-memory deny list for signed session tickets that were signed out. A ticket
/// stays cryptographically valid until its expiry, so logout has to remember the
/// value for the remaining lifetime. The list is bounded and pruned on use;
/// multi-replica deployments should share a store or rely on short lifetimes.
/// </summary>
internal sealed class AdminSessionRevocationTracker : IAdminSessionRevocationStore
{
    private const int MaxTrackedTickets = 4096;

    private readonly ConcurrentDictionary<string, DateTimeOffset> _revoked = new(StringComparer.Ordinal);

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

        TrimExpired();

        if (_revoked.Count >= MaxTrackedTickets)
        {
            var overflow = _revoked.Count - MaxTrackedTickets + 1;
            foreach (var oldest in _revoked.OrderBy(entry => entry.Value).Take(overflow))
            {
                _revoked.TryRemove(oldest.Key, out _);
            }
        }

        _revoked[ticket] = expiresUtc;
    }

    public bool IsRevoked(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            return false;
        }

        if (!_revoked.TryGetValue(ticket, out var expiresUtc))
        {
            return false;
        }

        if (expiresUtc <= DateTimeOffset.UtcNow)
        {
            _revoked.TryRemove(ticket, out _);
            return false;
        }

        return true;
    }

    public int TrackedCount
    {
        get
        {
            TrimExpired();
            return _revoked.Count;
        }
    }



    private void TrimExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in _revoked)
        {
            if (entry.Value <= now)
            {
                _revoked.TryRemove(entry.Key, out _);
            }
        }
    }
}