using System.Security.Cryptography;
using System.Text;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Application.Services;

/// <summary>
/// Weryfikuje podpis AdMob SSV na niezmodyfikowanym query stringu. Nie ufa User-Agentowi,
/// adresowi IP ani samemu istnieniu parametrów callbacku.
/// </summary>
public sealed class AdMobSsvVerifier(
    IAdMobPublicKeyProvider publicKeyProvider) : IAdMobSsvVerifier
{
    public async Task<SsvVerificationResult> VerifyAsync(
        AdMobSsvCallback callback,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);

        if (string.IsNullOrWhiteSpace(callback.RawQueryString) ||
            string.IsNullOrWhiteSpace(callback.KeyId) ||
            string.IsNullOrWhiteSpace(callback.Signature))
            return SsvVerificationResult.Invalid("missing_signature_data", callback.KeyId);

        if (callback.KeyId.Length > 128 || callback.KeyId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            return SsvVerificationResult.Invalid("invalid_key_id", callback.KeyId);

        var pem = await publicKeyProvider.GetPublicKeyPemAsync(callback.KeyId, cancellationToken);
        if (string.IsNullOrWhiteSpace(pem))
            return SsvVerificationResult.Invalid("unknown_key_id", callback.KeyId);

        byte[] signature;
        try
        {
            signature = DecodeBase64Url(callback.Signature);
        }
        catch (FormatException)
        {
            return SsvVerificationResult.Invalid("invalid_signature_encoding", callback.KeyId);
        }

        var signedQuery = RemoveSignatureFields(callback.RawQueryString);
        if (string.IsNullOrEmpty(signedQuery))
            return SsvVerificationResult.Invalid("empty_signed_payload", callback.KeyId);

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(pem);
            var signedBytes = Encoding.UTF8.GetBytes(signedQuery);
            var valid = ecdsa.VerifyData(
                signedBytes,
                signature,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            // Google SDK versions have emitted both commonly used encodings over time;
            // the payload itself is never re-encoded or reordered.
            if (!valid)
            {
                valid = ecdsa.VerifyData(
                    signedBytes,
                    signature,
                    HashAlgorithmName.SHA256,
                    DSASignatureFormat.Rfc3279DerSequence);
            }
            return valid
                ? SsvVerificationResult.Valid(callback.KeyId)
                : SsvVerificationResult.Invalid("invalid_signature", callback.KeyId);
        }
        catch (CryptographicException)
        {
            return SsvVerificationResult.Invalid("invalid_public_key", callback.KeyId);
        }
        catch (ArgumentException)
        {
            return SsvVerificationResult.Invalid("invalid_public_key", callback.KeyId);
        }
    }

    internal static string RemoveSignatureFields(string rawQueryString)
    {
        var query = rawQueryString.TrimStart('?');
        var segments = query.Split('&', StringSplitOptions.None);
        return string.Join('&', segments.Where(segment =>
        {
            var separator = segment.IndexOf('=');
            var encodedName = separator < 0 ? segment : segment[..separator];
            var name = Uri.UnescapeDataString(encodedName.Replace('+', ' '));
            return !name.Equals("signature", StringComparison.OrdinalIgnoreCase) &&
                   !name.Equals("key_id", StringComparison.OrdinalIgnoreCase);
        }));
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var normalized = Uri.UnescapeDataString(value)
            .Replace('-', '+')
            .Replace('_', '/');
        normalized = normalized.PadRight(normalized.Length + ((4 - normalized.Length % 4) % 4), '=');
        return Convert.FromBase64String(normalized);
    }
}
