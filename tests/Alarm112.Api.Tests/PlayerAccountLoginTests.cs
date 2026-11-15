using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Alarm112.Api.Tests;

/// <summary>
/// Testy kont graczy: rejestracja, logowanie, profil, materialy haslowe, sesja demo
/// z rola w ciele albo z claimu tokenu oraz token deweloperski. Pilnuja, by haslo i
/// token nie wyciekaly w odpowiedzi rejestracji, a trasy sesji przyjmowaly podmiot konta.
/// </summary>
public sealed class PlayerAccountLoginTests(Alarm112ApiFactoryWithAuth factory)
    : IClassFixture<Alarm112ApiFactoryWithAuth>
{
    private const string Password = "TestHaslo_123456";

    private readonly HttpClient _client = factory.CreateClient();

    private static string NewUsername() => "player." + Guid.NewGuid().ToString("N")[..12];

    private static List<string> RolesOf(JwtSecurityToken jwt) =>
        jwt.Claims
            .Where(claim => claim.Type == "role" ||
                            claim.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role")
            .Select(claim => claim.Value)
            .ToList();

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("error").GetString();
    }

    private async Task<(string AccessToken, string AccountId, string Username)> RegisterAndLoginAsync()
    {
        var username = NewUsername();
        var register = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username, password = Password });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var login = await _client.PostAsJsonAsync("/api/accounts/login",
            new { username, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var document = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var root = document.RootElement;
        return (root.GetProperty("accessToken").GetString()!,
                root.GetProperty("account").GetProperty("accountId").GetString()!,
                username);
    }

    private async Task<string> DevTokenAsync(string subject, string role)
    {
        var response = await _client.PostAsJsonAsync("/auth/dev-token", new { subject, role });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task<string> CreateDemoSessionAsync(object body)
    {
        var create = await _client.PostAsJsonAsync("/api/sessions/demo", body);
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var document = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("sessionId").GetString()!;
    }

    private async Task<List<JsonElement>> MembersAsync(string sessionId)
    {
        var members = await _client.GetAsync("/api/sessions/" + sessionId + "/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        using var document = JsonDocument.Parse(await members.Content.ReadAsStringAsync());
        return document.RootElement.EnumerateArray().Select(element => element.Clone()).ToList();
    }

    [Fact]
    public async Task Register_NewAccount_Returns201WithProfileWithoutToken()
    {
        var username = NewUsername();
        var response = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username, password = Password, displayName = "Operator Test" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/accounts/me", response.Headers.Location?.ToString());

        var body = await response.Content.ReadAsStringAsync();
        var lowered = body.ToLowerInvariant();
        Assert.DoesNotContain("accesstoken", lowered);
        Assert.DoesNotContain("token", lowered);
        Assert.DoesNotContain("password", lowered);
        Assert.DoesNotContain("pbkdf2", lowered);
        Assert.DoesNotContain(Password.ToLowerInvariant(), lowered);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal(username, root.GetProperty("username").GetString());
        Assert.StartsWith("acct-", root.GetProperty("accountId").GetString()!);
        Assert.Equal("Operator Test", root.GetProperty("displayName").GetString());
        Assert.Equal(4, root.GetProperty("roles").GetArrayLength());
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsBearerTokenForAccountSubject()
    {
        var (accessToken, accountId, _) = await RegisterAndLoginAsync();

        Assert.False(string.IsNullOrWhiteSpace(accessToken));
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        Assert.Equal(accountId, jwt.Subject);
        Assert.Equal("Alarm112.Api", jwt.Issuer);
        Assert.Contains("Alarm112.Client", jwt.Audiences);
        Assert.Equal(4, RolesOf(jwt).Distinct().Count());
        Assert.Contains("CrisisOfficer", RolesOf(jwt));
    }

    [Fact]
    public async Task Login_TwelveHourTokenHasNoEarlyNotBeforeClaim()
    {
        var (accessToken, _, _) = await RegisterAndLoginAsync();
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);

        Assert.InRange(jwt.ValidTo - DateTime.UtcNow, TimeSpan.FromMinutes(690), TimeSpan.FromMinutes(750));
        Assert.False(jwt.Payload.ContainsKey("nbf"));
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401InvalidCredentials()
    {
        var username = NewUsername();
        var register = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username, password = Password });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var response = await _client.PostAsJsonAsync("/api/accounts/login",
            new { username, password = "ZleHaslo_987654" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_credentials", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Login_UnknownAccount_ReturnsSameCodeAsWrongPassword()
    {
        var unknown = await _client.PostAsJsonAsync("/api/accounts/login",
            new { username = NewUsername(), password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);

        var username = NewUsername();
        await _client.PostAsJsonAsync("/api/accounts/register", new { username, password = Password });
        var wrongPassword = await _client.PostAsJsonAsync("/api/accounts/login",
            new { username, password = "ZleHaslo_987654" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(await ReadErrorAsync(unknown), await ReadErrorAsync(wrongPassword));
    }

    [Fact]
    public async Task Register_DuplicateUsername_Returns409UsernameTaken()
    {
        var username = NewUsername();
        var first = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username, password = Password });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username, password = "InneHaslo_123456" });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("username_taken", await ReadErrorAsync(second));
    }

    [Fact]
    public async Task Register_PasswordShorterThanTenChars_Returns400OnPasswordField()
    {
        var response = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username = NewUsername(), password = "Krotkie1" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Register_MalformedUsername_Returns400OnUsernameField()
    {
        var response = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username = "Bad Name!", password = Password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("username", out _));
    }

    [Fact]
    public async Task Me_WithPlayerToken_ReturnsProfileOfTokenSubject()
    {
        var (accessToken, accountId, username) = await RegisterAndLoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _client.GetAsync("/api/accounts/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal(accountId, root.GetProperty("accountId").GetString());
        Assert.Equal(username, root.GetProperty("username").GetString());
        Assert.Equal(4, root.GetProperty("roles").GetArrayLength());
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/accounts/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StoredPassword_IsPbkdf2HashAndNeverPlaintext()
    {
        var username = NewUsername();
        var register = await _client.PostAsJsonAsync("/api/accounts/register",
            new { username, password = Password });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var store = factory.Services.GetRequiredService<IPlayerAccountStore>();
        var stored = await store.FindByUsernameAsync(username);
        Assert.NotNull(stored);
        Assert.StartsWith("pbkdf2$200000$", stored!.PasswordHash);
        Assert.DoesNotContain(Password, stored.PasswordHash);
        Assert.DoesNotContain(username.ToLowerInvariant(), stored.PasswordHash.ToLowerInvariant());
    }

    [Fact]
    public async Task DemoSession_WithRoleInBody_RegistersAccountAsOwnerOfThatRole()
    {
        var (accessToken, accountId, _) = await RegisterAndLoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var sessionId = await CreateDemoSessionAsync(new { role = "CrisisOfficer" });
        var members = await MembersAsync(sessionId);
        Assert.Single(members);
        Assert.Equal(accountId, members[0].GetProperty("subjectId").GetString());
        Assert.Equal("CrisisOfficer", members[0].GetProperty("role").GetString());
        Assert.True(members[0].GetProperty("isOwner").GetBoolean());
    }

    [Fact]
    public async Task DemoSession_WithoutRoleInBody_UsesTokenRoleClaim()
    {
        var subject = "dev-" + Guid.NewGuid().ToString("N")[..10];
        var token = await DevTokenAsync(subject, "OperationsCoordinator");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var sessionId = await CreateDemoSessionAsync(new { });
        var members = await MembersAsync(sessionId);
        Assert.Single(members);
        Assert.Equal(subject, members[0].GetProperty("subjectId").GetString());
        Assert.Equal("OperationsCoordinator", members[0].GetProperty("role").GetString());
    }

    [Fact]
    public async Task DemoSession_WithUnknownRole_Returns400OnRoleField()
    {
        var (accessToken, _, _) = await RegisterAndLoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _client.PostAsJsonAsync("/api/sessions/demo", new { role = "GhostRole" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("role", out _));
    }

    [Fact]
    public async Task DevToken_IssuesOneHourTokenWithRequestedRole()
    {
        var subject = "dev-" + Guid.NewGuid().ToString("N")[..10];
        var response = await _client.PostAsJsonAsync("/auth/dev-token",
            new { subject, role = "OperationsCoordinator" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal(3600, root.GetProperty("expiresIn").GetInt32());
        Assert.Equal("Bearer", root.GetProperty("tokenType").GetString());
        Assert.Equal("OperationsCoordinator", root.GetProperty("role").GetString());

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(root.GetProperty("accessToken").GetString()!);
        Assert.Equal(subject, jwt.Subject);
        Assert.Single(RolesOf(jwt));
        Assert.Equal("OperationsCoordinator", RolesOf(jwt)[0]);
        Assert.InRange(jwt.ValidTo - DateTime.UtcNow, TimeSpan.FromMinutes(55), TimeSpan.FromMinutes(65));
    }

    [Fact]
    public async Task DevToken_WithUnknownRole_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/auth/dev-token",
            new { subject = "dev-user", role = "GhostRole" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
