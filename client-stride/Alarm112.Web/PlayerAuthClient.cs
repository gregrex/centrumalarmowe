using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;

namespace Alarm112.Web;

public sealed record PlayerAccountDto(string AccountId, string Username, string DisplayName, string[]? Roles);

public sealed record PlayerSessionDto(string AccessToken, DateTimeOffset ExpiresAtUtc, PlayerAccountDto Account);

/// <summary>
/// Browser client for the player account endpoints. The session is kept in
/// localStorage so a page reload restores the account without a new login, and
/// the token is validated against /api/accounts/me before it is trusted again.
/// </summary>
public sealed class PlayerAuthClient(HttpClient http, IJSRuntime js, PlayerAuthState state)
{
    private const string StorageKey = "alarm112.player.session";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PlayerSessionDto> RegisterAsync(string username, string password, string? displayName = null)
    {
        using var register = await http.PostAsJsonAsync(
            "/api/v1/accounts/register", new { username, password, displayName }, JsonOptions);
        if (!register.IsSuccessStatusCode)
            throw new PlayerAuthException(await ReadErrorAsync(register));

        return await LoginAsync(username, password);
    }

    public async Task<PlayerSessionDto> LoginAsync(string username, string password)
    {
        using var login = await http.PostAsJsonAsync(
            "/api/v1/accounts/login", new { username, password }, JsonOptions);
        if (!login.IsSuccessStatusCode)
            throw new PlayerAuthException(await ReadErrorAsync(login));

        var payload = await login.Content.ReadFromJsonAsync<LoginPayloadDto>(JsonOptions)
            ?? throw new PlayerAuthException("Serwer kont zwrocil pusta odpowiedz logowania.");
        if (string.IsNullOrWhiteSpace(payload.AccessToken) || payload.Account is null)
            throw new PlayerAuthException("Serwer kont nie przydzielil tokenu dostepu.");

        var expiresAtUtc = payload.ExpiresAtUtc ?? DateTimeOffset.UtcNow.AddSeconds(payload.ExpiresIn);
        var session = new PlayerSessionDto(payload.AccessToken!, expiresAtUtc, payload.Account);
        state.SignIn(session);
        await PersistAsync(session);
        return session;
    }

    public async Task<bool> RestoreAsync()
    {
        if (state.IsAuthenticated)
            return true;

        string? stored;
        try
        {
            stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
        }
        catch (JSException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(stored))
            return false;

        StoredSessionDto? restored;
        try
        {
            restored = JsonSerializer.Deserialize<StoredSessionDto>(stored, JsonOptions);
        }
        catch (JsonException)
        {
            await ClearStorageAsync();
            return false;
        }

        if (restored is null || string.IsNullOrWhiteSpace(restored.AccessToken) ||
            restored.ExpiresAtUtc <= DateTimeOffset.UtcNow || restored.Account is null)
        {
            await ClearStorageAsync();
            return false;
        }

        state.SignIn(new PlayerSessionDto(restored.AccessToken!, restored.ExpiresAtUtc, restored.Account));

        try
        {
            using var profile = await http.GetAsync("/api/v1/accounts/me");
            if (!profile.IsSuccessStatusCode)
            {
                state.Clear();
                await ClearStorageAsync();
                return false;
            }

            var account = await profile.Content.ReadFromJsonAsync<PlayerAccountDto>(JsonOptions);
            if (account is not null)
                state.SignIn(new PlayerSessionDto(restored.AccessToken!, restored.ExpiresAtUtc, account));
            return true;
        }
        catch (HttpRequestException)
        {
            // The API is briefly unreachable; the stored token still decides the UI state.
            return state.IsAuthenticated;
        }
    }

    public async Task LogoutAsync()
    {
        state.Clear();
        await ClearStorageAsync();
    }

    private async Task PersistAsync(PlayerSessionDto session)
    {
        var payload = JsonSerializer.Serialize(
            new StoredSessionDto(session.AccessToken, session.ExpiresAtUtc, session.Account), JsonOptions);
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", StorageKey, payload);
        }
        catch (JSException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private async Task ClearStorageAsync()
    {
        try
        {
            await js.InvokeVoidAsync("localStorage.removeItem", StorageKey);
        }
        catch (JSException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error))
                return Translate(error.GetString());

            if (document.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in errors.EnumerateObject())
                {
                    if (field.Value.ValueKind != JsonValueKind.Array)
                        continue;
                    foreach (var problem in field.Value.EnumerateArray())
                    {
                        var message = problem.GetString();
                        if (!string.IsNullOrWhiteSpace(message))
                            return message!;
                    }
                }
            }
        }
        catch (JsonException)
        {
        }

        return response.StatusCode == HttpStatusCode.Unauthorized
            ? "Nazwa usera lub haslo nie zostaly zaakceptowane."
            : "Serwer kont odrzucil zadanje.";
    }

    private static string Translate(string? code) => code switch
    {
        "username_taken" => "Ta nazwa usera jest juz zajeta.",
        "invalid_credentials" => "Nazwa usera lub haslo jest nieprawidlowa.",
        "username_invalid" => "Nazwa usera ma miec 3-32 znaki: male litery, cyfry, kropka, mysnik lub podkreslnik.",
        "password_too_short" => "Haslo musi miec co najmniej 10 znakow.",
        "password_too_long" => "Haslo moze miec co najwyzej 1024 znaki.",
        "display_name_invalid" => "Nazwa display ma miec 1-64 znaki.",
        "credentials" => "Nazwa usera i haslo sa wymagane.",
        _ => "Serwer kont odrzucil zadanie."
    };

    private sealed record LoginPayloadDto(
        string? AccessToken,
        int ExpiresIn,
        DateTimeOffset? ExpiresAtUtc,
        PlayerAccountDto? Account);

    private sealed record StoredSessionDto(string? AccessToken, DateTimeOffset ExpiresAtUtc, PlayerAccountDto? Account);
}

/// <summary>Raised when the account API rejects a register or login attempt.</summary>
public sealed class PlayerAuthException(string message) : Exception(message);
