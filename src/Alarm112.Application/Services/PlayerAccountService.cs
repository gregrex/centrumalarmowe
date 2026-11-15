using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Rejestracja, logowanie i profil konta gracza. Hasla sa hashowane PBKDF2-SHA256
/// z losowym soltem, a weryfikacja przebiega w stalym czasie, dzieki czemu logowanie
/// nieznego usera nie jest szybsze i nie ujawnia istnienia konta.
/// </summary>
public sealed class PlayerAccountService(
    IPlayerAccountStore store,
    TimeProvider time,
    ILogger<PlayerAccountService> logger) : IPlayerAccountService
{
    private const string HashPrefix = "pbkdf2";
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;
    private const int Iterations = 200_000;
    private const int MinimumPasswordLength = 10;
    private const int MaximumPasswordLength = 1024;
    private const int MinimumUsernameLength = 3;
    private const int MaximumUsernameLength = 32;

    private static readonly Regex UsernamePattern =
        new("^[a-z0-9._-]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Statyczny hash odniesienia. Logowanie nieznego usera jest weryfikowane
    /// przeciwko niemu, wiec czas odpowiedzi nie rozni sie od czasu dla konta.
    /// </summary>
    private static readonly string DummyPasswordHash =
        HashPassword("alarm112-timing-equalizer-value-not-a-password");

    /// <inheritdoc />
    public async Task<PlayerAccountAuthResult> RegisterAsync(
        RegisterPlayerAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var username = NormalizeUsername(request.Username);
        var password = request.Password;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return Failure(PlayerAccountErrorCodes.UsernameAndPasswordRequired);

        if (!IsUsernameShape(username))
            return Failure(PlayerAccountErrorCodes.UsernameInvalid);

        var passwordError = ValidatePassword(password);
        if (passwordError is not null)
            return Failure(passwordError);

        var displayName = (request.DisplayName ?? string.Empty).Trim();
        if (displayName.Length == 0)
            displayName = username;
        if (displayName.Length > 64)
            return Failure(PlayerAccountErrorCodes.DisplayNameInvalid);

        if (await store.FindByUsernameAsync(username, cancellationToken) is not null)
            return Failure(PlayerAccountErrorCodes.UsernameTaken);

        var nowUtc = time.GetUtcNow();
        var account = new PlayerAccount(
            "acct-" + Guid.NewGuid().ToString("N"),
            username,
            displayName,
            HashPassword(password),
            nowUtc,
            null);

        try
        {
            await store.CreateAsync(account, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            // Unikalnosc nazwy usera zamyka wyScig dwoch rejestracji naraz.
            return Failure(PlayerAccountErrorCodes.UsernameTaken);
        }

        logger.LogInformation("Utworzono konto gracza {AccountId} dla nazwy usera {Username}.", account.AccountId, username);
        return new PlayerAccountAuthResult(true, null, ToProfile(account));
    }

    /// <inheritdoc />
    public async Task<PlayerAccountAuthResult> AuthenticateAsync(
        LoginPlayerAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var username = NormalizeUsername(request.Username);
        var password = request.Password;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            VerifyPassword(password ?? string.Empty, DummyPasswordHash);
            return Failure(PlayerAccountErrorCodes.InvalidCredentials);
        }

        var account = await store.FindByUsernameAsync(username, cancellationToken);
        if (account is null)
        {
            VerifyPassword(password, DummyPasswordHash);
            return Failure(PlayerAccountErrorCodes.InvalidCredentials);
        }

        if (!VerifyPassword(password, account.PasswordHash))
        {
            logger.LogWarning("Logowanie odrzucone dla nazwy usera {Username}.", username);
            return Failure(PlayerAccountErrorCodes.InvalidCredentials);
        }

        await store.MarkLoginAsync(account.AccountId, time.GetUtcNow(), cancellationToken);
        logger.LogInformation("Zalogowano konto gracza {AccountId}.", account.AccountId);
        return new PlayerAccountAuthResult(true, null, ToProfile(account));
    }

    /// <inheritdoc />
    public Task<PlayerAccountProfile?> GetProfileAsync(string accountId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return Task.FromResult<PlayerAccountProfile?>(null);

        return StoreFindProfileAsync(accountId, cancellationToken);
    }

    private async Task<PlayerAccountProfile?> StoreFindProfileAsync(string accountId, CancellationToken cancellationToken)
    {
        var account = await store.FindByAccountIdAsync(accountId.Trim(), cancellationToken);
        return account is null ? null : ToProfile(account);
    }

    private static PlayerAccountProfile ToProfile(PlayerAccount account) =>
        new(account.AccountId, account.Username, account.DisplayName, PlayerAccountRoles.All);

    private static string NormalizeUsername(string? username) =>
        (username ?? string.Empty).Trim().ToLowerInvariant();

    private static bool IsUsernameShape(string username) =>
        username.Length >= MinimumUsernameLength &&
        username.Length <= MaximumUsernameLength &&
        UsernamePattern.IsMatch(username);

    private static string? ValidatePassword(string password)
    {
        if (password.Length < MinimumPasswordLength)
            return PlayerAccountErrorCodes.PasswordTooShort;
        if (password.Length > MaximumPasswordLength)
            return PlayerAccountErrorCodes.PasswordTooLong;
        return null;
    }

    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSizeBytes);
        return HashPrefix + "$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        var parts = (storedHash ?? string.Empty).Split('$');
        if (parts.Length != 4 || parts[0] != HashPrefix)
            return false;
        if (!int.TryParse(parts[1], out var iterations) || iterations < 1_000)
            return false;

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length == 0 || expected.Length == 0)
            return false;

        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static PlayerAccountAuthResult Failure(string errorCode) => new(false, errorCode, null);
}
