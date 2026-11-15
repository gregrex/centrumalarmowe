namespace Alarm112.Web;

/// <summary>
/// Signed-in player context for the browser client. The access token, the account
/// identity and the session roles live here so the HTTP handler, the SignalR hub
/// and the UI all read the same state. The state is scoped to the Blazor circuit.
/// </summary>
public sealed class PlayerAuthState
{
    public string? AccessToken { get; private set; }
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public string? AccountId { get; private set; }
    public string? Username { get; private set; }
    public string? DisplayName { get; private set; }
    public IReadOnlyList<string> Roles { get; private set; } = Array.Empty<string>();

    public bool IsAuthenticated =>
        !string.IsNullOrWhiteSpace(AccessToken) &&
        ExpiresAtUtc is not null &&
        ExpiresAtUtc.Value > DateTimeOffset.UtcNow;

    public string AccountLabel =>
        !string.IsNullOrWhiteSpace(DisplayName) ? DisplayName!
        : !string.IsNullOrWhiteSpace(Username) ? Username!
        : "gracz";

    /// <summary>Raised after sign-in or sign-out so components can re-render.</summary>
    public event Action? Changed;

    public void SignIn(PlayerSessionDto session)
    {
        AccessToken = session.AccessToken;
        ExpiresAtUtc = session.ExpiresAtUtc;
        AccountId = session.Account.AccountId;
        Username = session.Account.Username;
        DisplayName = session.Account.DisplayName;
        Roles = session.Account.Roles ?? Array.Empty<string>();
        Changed?.Invoke();
    }

    public void Clear()
    {
        AccessToken = null;
        ExpiresAtUtc = null;
        AccountId = null;
        Username = null;
        DisplayName = null;
        Roles = Array.Empty<string>();
        Changed?.Invoke();
    }
}
