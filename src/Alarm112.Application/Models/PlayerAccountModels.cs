namespace Alarm112.Application.Models;

/// <summary>
/// Trwaly zapis konta gracza. Haslo nigdy nie jest przechowywane w prostym tekscie:
/// kolumna password_hash nosi format pbkdf2$iteracje$salt$hash w base64.
/// </summary>
public sealed record PlayerAccount(
    string AccountId,
    string Username,
    string DisplayName,
    string PasswordHash,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastLoginAtUtc);

/// <summary>
/// Zgloszenie rejestracji konta. DisplayName jest opcjonalne i zostaje nazwa usera.
/// </summary>
public sealed record RegisterPlayerAccountRequest(string? Username, string? Password, string? DisplayName);

/// <summary>
/// Zgloszenie logowania. Nazwa usera jest normalizowana do malych liter.
/// </summary>
public sealed record LoginPlayerAccountRequest(string? Username, string? Password);

/// <summary>
/// Profil konta zwracany klientowi. Nie zawiera zadnych materialow haslowych.
/// </summary>
public sealed record PlayerAccountProfile(
    string AccountId,
    string Username,
    string DisplayName,
    IReadOnlyList<string> Roles);

/// <summary>
/// Rezultat rejestracji albo logowania wraz z kodem bledu do mapowania na status HTTP.
/// </summary>
public sealed record PlayerAccountAuthResult(
    bool Succeeded,
    string? ErrorCode,
    PlayerAccountProfile? Account);

/// <summary>
/// Slownik rol czlonkostwa sesji oraz kodow bledow autoryzacji kont graczy.
/// </summary>
public static class PlayerAccountRoles
{
    public static IReadOnlyList<string> All { get; } =
        ["CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer"];

    public static bool IsValid(string? role) =>
        All.Any(candidate => string.Equals(candidate, role, StringComparison.OrdinalIgnoreCase));

    public static string? Normalize(string? role) =>
        All.FirstOrDefault(candidate => string.Equals(candidate, role, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Stabilne kody bledow autoryzacji kont. Klient po nich mapuje komunikaty.
/// </summary>
public static class PlayerAccountErrorCodes
{
    public const string UsernameAndPasswordRequired = "username_and_password_required";
    public const string UsernameInvalid = "username_invalid";
    public const string PasswordTooShort = "password_too_short";
    public const string PasswordTooLong = "password_too_long";
    public const string DisplayNameInvalid = "display_name_invalid";
    public const string UsernameTaken = "username_taken";
    public const string InvalidCredentials = "invalid_credentials";
}
