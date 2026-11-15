using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Logika kont graczy: walidacja, hashowanie pbkdf2 i profil. Autoryzacja HTTP nie
/// zna formatu hashowania, dlatego ciezka czesc zostaje w warstwie zastosowan.
/// </summary>
public interface IPlayerAccountService
{
    Task<PlayerAccountAuthResult> RegisterAsync(RegisterPlayerAccountRequest request, CancellationToken cancellationToken = default);

    Task<PlayerAccountAuthResult> AuthenticateAsync(LoginPlayerAccountRequest request, CancellationToken cancellationToken = default);

    Task<PlayerAccountProfile?> GetProfileAsync(string accountId, CancellationToken cancellationToken = default);
}
