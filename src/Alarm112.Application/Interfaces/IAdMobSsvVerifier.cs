using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

public interface IAdMobPublicKeyProvider
{
    Task<string?> GetPublicKeyPemAsync(string keyId, CancellationToken cancellationToken = default);
}

public interface IAdMobSsvVerifier
{
    Task<SsvVerificationResult> VerifyAsync(AdMobSsvCallback callback, CancellationToken cancellationToken = default);
}
