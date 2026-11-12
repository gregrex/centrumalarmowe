using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Alarm112.AdminWeb.Services;

/// <summary>
/// Stateless signed ticket behind the AdminWeb login form cookie.
/// Format: "&lt;unix expiry seconds&gt;.&lt;base64url hmac-sha256&gt;". Ticket stays
/// valid across restarts and replicas when AdminAuth:SessionSigningKey is shared.
/// Logout additionally revokes the value via AdminSessionRevocationTracker.
/// </summary>
internal static class AdminSessionTicket
{
    public const string CookieName = "alarm112_admin_session";

    public static string DeriveSigningKey(string? configuredKey, string adminUser, string adminPass)
    {
        var trimmed = configuredKey?.Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            if (trimmed.Length < 32)
            {
                throw new InvalidOperationException("AdminAuth:SessionSigningKey must be at least 32 characters when provided.");
            }

            return trimmed;
        }

        var seed = "alarm112-admin-session|" + adminUser + "|" + adminPass;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(seed)));
    }

    public static string Create(string signingKey, DateTimeOffset expiresUtc)
    {
        var payload = expiresUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return payload + "." + Sign(signingKey, payload);
    }

    public static bool IsValid(string signingKey, string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            return false;
        }

        var separator = ticket.IndexOf('.', StringComparison.Ordinal);
        if (separator <= 0 || separator == ticket.Length - 1)
        {
            return false;
        }

        var payload = ticket[..separator];
        var signature = ticket[(separator + 1)..];
        if (!long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expirySeconds))
        {
            return false;
        }

        if (expirySeconds <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(Sign(signingKey, payload));
        var actual = Encoding.UTF8.GetBytes(signature);
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    /// <summary>
    /// Reads the unix expiry carried by a ticket without checking its signature.
    /// Returns false for malformed or already-expired tickets, which is exactly what
    /// a deny list needs: only live tickets are worth remembering.
    /// </summary>
    public static bool TryReadFutureExpiry(string? ticket, out DateTimeOffset expiresUtc)
    {
        expiresUtc = DateTimeOffset.UtcNow;
        if (string.IsNullOrEmpty(ticket))
        {
            return false;
        }

        var separator = ticket.IndexOf('.', StringComparison.Ordinal);
        if (separator <= 0)
        {
            return false;
        }

        if (!long.TryParse(ticket[..separator], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expirySeconds))
        {
            return false;
        }

        expiresUtc = DateTimeOffset.FromUnixTimeSeconds(expirySeconds);
        return expiresUtc > DateTimeOffset.UtcNow;
    }

    private static string Sign(string signingKey, string payload)
    {
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey), Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}