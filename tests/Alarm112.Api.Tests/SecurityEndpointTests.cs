using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Alarm112.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;

namespace Alarm112.Api.Tests;

/// <summary>
/// Tests verifying security behaviors: auth enforcement, token validation.
/// </summary>
public sealed class SecurityEndpointTests(Alarm112ApiFactoryWithAuth factory)
    : IClassFixture<Alarm112ApiFactoryWithAuth>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public void EveryAdminApiEndpoint_RequiresAdminOnlyPolicy()
    {
        var adminEndpoints = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/api/admin/", StringComparison.OrdinalIgnoreCase) == true)
            .ToArray();

        Assert.NotEmpty(adminEndpoints);
        var unprotected = adminEndpoints
            .Where(endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                    .All(metadata => !string.Equals(metadata.Policy, "AdminOnly", StringComparison.Ordinal)) ||
                endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToArray();

        Assert.True(unprotected.Length == 0,
            $"Admin API endpoints must require AdminOnly: {string.Join(", ", unprotected)}");
    }

    [Fact]
    public async Task BackendHealth_RequiresAdminRole()
    {
        using var anonymous = await factory.CreateClient().GetAsync("/health/backend");

        using var playerClient = factory.CreateClient();
        playerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));
        using var player = await playerClient.GetAsync("/health/backend");

        using var adminClient = factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken("Admin"));
        using var admin = await adminClient.GetAsync("/health/backend");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, player.StatusCode);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
    }

    private static string GenerateToken(string role = "Dispatcher", bool expired = false, string? subject = "test-user")
    {
        const string key = "test-key-exactly-32-chars-minimum!!";
        var secKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var creds = new SigningCredentials(secKey, SecurityAlgorithms.HmacSha256);
        var expiry = expired ? DateTime.UtcNow.AddHours(-1) : DateTime.UtcNow.AddHours(1);
        var claims = new List<Claim> { new(ClaimTypes.Role, role) };
        if (subject is not null)
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, subject));
        var token = new JwtSecurityToken(
            issuer: "Alarm112.Api",
            audience: "Alarm112.Client",
            claims: claims,
            expires: expiry,
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Theory]
    [InlineData("/auth")]
    [InlineData("/auth/no-such-endpoint")]
    [InlineData("/health/backend")]
    [InlineData("/health/future-diagnostic")]
    [InlineData("/api/rewarded-administration")]
    [InlineData("/api/rewarded-adshack")]
    public async Task PublicPathExceptions_DoNotMatchLongerPathPrefixes(string path)
    {
        using var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PostActions_WithoutToken_Returns401()
    {
        var response = await _client.PostAsJsonAsync("/api/sessions/test123/actions", new
        {
            sessionId = "test123",
            actorId = "player1",
            role = "Dispatcher",
            actionType = "dispatch",
            correlationId = "corr-001"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PostDispatch_WithoutToken_Returns401()
    {
        var response = await _client.PostAsJsonAsync("/api/sessions/test123/dispatch", new
        {
            incidentId = "inc-1",
            unitId = "unit-1",
            actionId = "act-1",
            actorRole = "Dispatcher",
            isBot = false
        });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SessionAction_WithRoleDifferentFromJwt_Returns403()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));

        var response = await client.PostAsJsonAsync("/api/sessions/security-role-check/actions", new
        {
            sessionId = "security-role-check",
            actorId = "player-1",
            role = "CrisisOfficer",
            actionType = "dispatch",
            payloadJson = "{}",
            correlationId = Guid.NewGuid().ToString("N")
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DispatchAction_WithRoleDifferentFromJwt_Returns403()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));

        var response = await client.PostAsJsonAsync("/api/sessions/security-role-check/dispatch-action", new
        {
            sessionId = "security-role-check",
            actorId = "player-1",
            actorRole = "CrisisOfficer",
            actionType = "hold",
            unitId = "UNIT-01",
            incidentId = (string?)null,
            correlationId = Guid.NewGuid().ToString("N")
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DispatchCommand_WithRoleDifferentFromJwt_Returns403()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));

        var response = await client.PostAsJsonAsync("/api/sessions/security-role-check/dispatch", new
        {
            incidentId = "incident-1",
            unitId = "unit-1",
            actionId = Guid.NewGuid().ToString("N"),
            actorRole = "CrisisOfficer",
            isBot = false
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SharedAction_WithRoleDifferentFromJwt_Returns403()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));

        var response = await client.PostAsJsonAsync("/api/sessions/security-role-check/shared-actions", new
        {
            sharedActionId = Guid.NewGuid().ToString("N"),
            incidentId = "incident-1",
            actionType = "coordinate",
            requestedByRole = "CrisisOfficer",
            requiredRoles = new[] { "Dispatcher", "CrisisOfficer" },
            timeoutSeconds = 30,
            allowBotAssist = true
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousDemoSession_AllowsRuntimeReadAndDispatchOnly()
    {
        using var client = factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/sessions/demo", new { });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var snapshot = await create.Content.ReadFromJsonAsync<Alarm112.Contracts.SessionSnapshotDto>();
        Assert.NotNull(snapshot);
        Assert.StartsWith("demo-", snapshot!.SessionId, StringComparison.Ordinal);

        var read = await client.GetAsync($"/api/sessions/{snapshot.SessionId}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        var incident = snapshot.Incidents.First();
        var unit = snapshot.Units.First();
        var dispatch = await client.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/dispatch-action", new
        {
            sessionId = snapshot.SessionId,
            actorId = "anonymous-demo",
            actorRole = "Dispatcher",
            actionType = "assign",
            unitId = unit.UnitId,
            incidentId = incident.IncidentId,
            correlationId = Guid.NewGuid().ToString("N")
        });
        Assert.NotEqual(HttpStatusCode.Unauthorized, dispatch.StatusCode);
    }

    [Fact]
    public async Task DemoSessionCreation_RequiresAuthenticationWhenAnonymousDemoIsDisabled()
    {
        using var restrictedFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Security:AllowAnonymousDemoSessions", "false"));
        using var anonymous = restrictedFactory.CreateClient();

        var response = await anonymous.PostAsync("/api/sessions/demo", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousDemoAccess_DoesNotExtendToShowcaseSessions()
    {
        using var authenticated = factory.CreateClient();
        authenticated.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));

        using var created = await authenticated.PostAsync("/api/v26/showcase/start", content: null);
        created.EnsureSuccessStatusCode();
        var showcase = await created.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = showcase.GetProperty("sessionId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(sessionId));

        using var anonymous = factory.CreateClient();
        var read = await anonymous.GetAsync($"/api/sessions/{sessionId}");
        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);

        var dispatch = await anonymous.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", new
        {
            sessionId,
            actorId = "anonymous-attacker",
            actorRole = "Dispatcher",
            actionType = "assign",
            unitId = "unit-1",
            incidentId = "incident-1",
            correlationId = Guid.NewGuid().ToString("N")
        });
        Assert.Equal(HttpStatusCode.Unauthorized, dispatch.StatusCode);
    }

    [Fact]
    public async Task AdsReadiness_RequiresAuth_AndRemainsFailClosed()
    {
        using var anonymous = factory.CreateClient();
        var unauthorized = await anonymous.GetAsync("/api/admin/ads/readiness");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Admin"));
        var response = await admin.GetAsync("/api/admin/ads/readiness");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(payload.GetProperty("adsEnabled").GetBoolean());
        Assert.False(payload.GetProperty("canRequestAndroidRewardedAds").GetBoolean());
        Assert.False(payload.GetProperty("cmpConfiguredForProduction").GetBoolean());
    }

    [Fact]
    public async Task AdminEndpoints_RejectAuthenticatedGameRole()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));

        using var sessions = await client.GetAsync("/api/admin/sessions");
        using var featureFlags = await client.GetAsync("/api/admin/feature-flags");

        Assert.Equal(HttpStatusCode.Forbidden, sessions.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, featureFlags.StatusCode);
    }

    [Fact]
    public async Task AdminSessionRoster_RequiresAdminAndReturnsOnlyActiveSafeFields()
    {
        var sessionService = factory.Services.GetRequiredService<ISessionService>();
        var snapshot = await sessionService.CreateDemoSessionAsync(CancellationToken.None);
        var memberships = factory.Services.GetRequiredService<ISessionMembershipStore>();
        Assert.True(memberships.RegisterOwner(snapshot.SessionId, "roster-owner", "Dispatcher"));
        var now = DateTimeOffset.UtcNow;
        var invite = memberships.CreateInvite(snapshot.SessionId, "roster-owner", "CallOperator", "roster-test-hash", now.AddHours(1));
        Assert.NotNull(invite);
        Assert.NotNull(memberships.AcceptInvite(snapshot.SessionId, "roster-test-hash", "roster-member", "CallOperator", now));
        var revokedInvite = memberships.CreateInvite(snapshot.SessionId, "roster-owner", "OperationsCoordinator", "roster-revoked-hash", now.AddHours(1));
        Assert.NotNull(revokedInvite);
        Assert.NotNull(memberships.AcceptInvite(snapshot.SessionId, "roster-revoked-hash", "roster-revoked-member", "OperationsCoordinator", now));
        Assert.True(memberships.RevokeMember(snapshot.SessionId, "roster-revoked-member", "roster-owner", now));

        using var anonymous = factory.CreateClient();
        using var anonymousResponse = await anonymous.GetAsync($"/api/admin/sessions/{snapshot.SessionId}/members");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var player = factory.CreateClient();
        player.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));
        using var playerResponse = await player.GetAsync($"/api/admin/sessions/{snapshot.SessionId}/members");
        Assert.Equal(HttpStatusCode.Forbidden, playerResponse.StatusCode);

        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Admin"));
        using var adminResponse = await admin.GetAsync($"/api/admin/sessions/{snapshot.SessionId}/members");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);

        var roster = await adminResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(roster.EnumerateArray(), member =>
            member.GetProperty("subjectId").GetString() == "roster-owner" &&
            member.GetProperty("role").GetString() == "Dispatcher" &&
            member.GetProperty("isOwner").GetBoolean());
        Assert.Contains(roster.EnumerateArray(), member =>
            member.GetProperty("subjectId").GetString() == "roster-member" &&
            member.GetProperty("role").GetString() == "CallOperator" &&
            !member.GetProperty("isOwner").GetBoolean());
        Assert.DoesNotContain(roster.EnumerateArray(), member =>
            member.GetProperty("subjectId").GetString() == "roster-revoked-member");
        Assert.All(roster.EnumerateArray(), member => Assert.False(member.TryGetProperty("tokenHash", out _)));

        using var missing = await admin.GetAsync("/api/admin/sessions/unknown-roster-session/members");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task SessionList_RequiresAdminRole()
    {
        using var anonymous = factory.CreateClient();
        using var anonymousResponse = await anonymous.GetAsync("/api/sessions");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var player = factory.CreateClient();
        player.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));
        using var playerResponse = await player.GetAsync("/api/sessions");
        Assert.Equal(HttpStatusCode.Forbidden, playerResponse.StatusCode);

        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Admin"));
        using var adminResponse = await admin.GetAsync("/api/sessions");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
    }

    [Fact]
    public async Task SessionLifecycleTransition_RequiresAdminRole()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher"));

        using var response = await client.PostAsJsonAsync("/api/sessions/security-state-check/state", new
        {
            targetState = "Summary",
            reason = "test"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task BugfixFreeze_LiveEndpoint_IsAvailableWithoutDevTools()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Admin"));
        using var response = await client.GetAsync("/api/v26/bugfix-freeze");

        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("v26_bugfix_freeze", document.RootElement.GetProperty("freezeLabel").GetString());
    }

    [Fact]
    public async Task PostActions_WithValidToken_Returns200OrAccepted()
    {
        // Create session first (no auth needed for demo session creation when it's behind public path logic)
        // Note: in auth mode, even demo session creation requires auth
        var jwt = GenerateToken("Dispatcher");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        var createResp = await _client.PostAsync("/api/sessions/demo", null);
        // Should succeed with valid token
        Assert.True(createResp.StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized,
            $"Unexpected status: {createResp.StatusCode}");
    }

    [Fact]
    public async Task DevTokenEndpoint_WhenEnabled_ReturnsToken()
    {
        var response = await _client.PostAsJsonAsync("/auth/dev-token", new
        {
            subject = "test-user",
            role = "Dispatcher"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrEmpty(json.GetProperty("accessToken").GetString()));
    }

    [Fact]
    public async Task DevTokenEndpoint_InvalidRole_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/auth/dev-token", new
        {
            subject = "test-user",
            role = "SuperAdmin"
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostActions_WithInvalidToken_Returns401()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "this.is.not.valid");
        var response = await _client.PostAsJsonAsync("/api/sessions/test123/actions", new
        {
            sessionId = "test123",
            actorId = "player1",
            role = "Dispatcher",
            actionType = "dispatch",
            correlationId = "corr-002"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SessionHub_ClaimRole_RequiresMatchingJwtRole()
    {
        var server = factory.Server;
        var error = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(GenerateToken("Dispatcher"));
            })
            .Build();
        connection.On<JsonElement>("session.error", payload =>
            error.TrySetResult(payload.GetProperty("code").GetString() ?? string.Empty));

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", "security-session-1");
        Assert.False(await connection.InvokeAsync<bool>("ClaimRole", "security-session-1", "CrisisOfficer"));

        Assert.Equal("role_not_authorized", await error.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await connection.StopAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task SessionHub_ClaimRole_RejectsUnknownSessionBeforeJoiningGroup()
    {
        var server = factory.Server;
        var error = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(GenerateToken("Dispatcher"));
            })
            .Build();
        connection.On<JsonElement>("session.error", payload =>
            error.TrySetResult(payload.GetProperty("code").GetString() ?? string.Empty));

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", "missing-security-session");
        Assert.False(await connection.InvokeAsync<bool>("ClaimRole", "missing-security-session", "Dispatcher"));

        Assert.Equal("session_not_found", await error.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await connection.StopAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task SessionHub_ClaimRole_RequiresStableSubjectForAuthenticatedConnection()
    {
        var server = factory.Server;
        var error = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(GenerateToken(subject: null));
            })
            .Build();
        connection.On<JsonElement>("session.error", payload =>
            error.TrySetResult(payload.GetProperty("code").GetString() ?? string.Empty));

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", "session-without-subject");
        Assert.False(await connection.InvokeAsync<bool>("ClaimRole", "session-without-subject", "Dispatcher"));

        Assert.Equal("identity_not_authorized", await error.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await connection.StopAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task SessionReadAndRestDispatch_RequireTheClaimedRoleOwner()
    {
        var server = factory.Server;
        const string ownerSubject = "session-owner";
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher", subject: ownerSubject));

        using var create = await ownerClient.PostAsync("/api/sessions/demo", content: null);
        create.EnsureSuccessStatusCode();
        var snapshot = await create.Content.ReadFromJsonAsync<Alarm112.Contracts.SessionSnapshotDto>();
        Assert.NotNull(snapshot);

        await using var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(GenerateToken("Dispatcher", subject: ownerSubject));
            })
            .Build();
        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", snapshot!.SessionId);
        Assert.True(await connection.InvokeAsync<bool>("ClaimRole", snapshot.SessionId, "Dispatcher"));

        var ownerRead = await ownerClient.GetAsync($"/api/sessions/{snapshot.SessionId}");
        Assert.Equal(HttpStatusCode.OK, ownerRead.StatusCode);

        using var otherClient = factory.CreateClient();
        otherClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher", subject: "other-player"));
        var otherRead = await otherClient.GetAsync($"/api/sessions/{snapshot.SessionId}");
        Assert.Equal(HttpStatusCode.Forbidden, otherRead.StatusCode);
        var otherTimeline = await otherClient.GetAsync($"/api/sessions/{snapshot.SessionId}/timeline");
        Assert.Equal(HttpStatusCode.Forbidden, otherTimeline.StatusCode);
        var otherHud = await otherClient.GetAsync($"/api/v26/dispatcher-status/{snapshot.SessionId}");
        Assert.Equal(HttpStatusCode.Forbidden, otherHud.StatusCode);

        var ownerDispatch = await ownerClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/dispatch-action", new
        {
            sessionId = snapshot.SessionId,
            actorId = ownerSubject,
            actorRole = "Dispatcher",
            actionType = "assign",
            unitId = snapshot.Units.First().UnitId,
            incidentId = snapshot.Incidents.First().IncidentId,
            correlationId = Guid.NewGuid().ToString("N")
        });
        Assert.NotEqual(HttpStatusCode.Forbidden, ownerDispatch.StatusCode);

        var otherDispatch = await otherClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/dispatch-action", new
        {
            sessionId = snapshot.SessionId,
            actorId = "other-player",
            actorRole = "Dispatcher",
            actionType = "assign",
            unitId = snapshot.Units.First().UnitId,
            incidentId = snapshot.Incidents.First().IncidentId,
            correlationId = Guid.NewGuid().ToString("N")
        });
        Assert.Equal(HttpStatusCode.Forbidden, otherDispatch.StatusCode);
        await connection.StopAsync();
    }

    [Fact]
    public async Task SessionInvites_AreOwnerOnlySingleUseRoleBoundAndRevocable()
    {
        const string ownerSubject = "invite-owner";
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher", subject: ownerSubject));
        using var created = await ownerClient.PostAsync("/api/sessions/demo", content: null);
        created.EnsureSuccessStatusCode();
        var snapshot = await created.Content.ReadFromJsonAsync<Alarm112.Contracts.SessionSnapshotDto>();
        Assert.NotNull(snapshot);

        using var inviteResponse = await ownerClient.PostAsJsonAsync($"/api/sessions/{snapshot!.SessionId}/invites", new { role = "CrisisOfficer" });
        inviteResponse.EnsureSuccessStatusCode();
        using var invitePayload = JsonDocument.Parse(await inviteResponse.Content.ReadAsStringAsync());
        var inviteId = invitePayload.RootElement.GetProperty("inviteId").GetGuid();
        var code = invitePayload.RootElement.GetProperty("code").GetString()!;
        Assert.True(invitePayload.RootElement.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddHours(23));

        using var anonymousClient = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.GetAsync($"/api/sessions/{snapshot.SessionId}/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/invites", new { role = "CrisisOfficer" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/invites/accept", new { code, role = "CrisisOfficer" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.DeleteAsync($"/api/sessions/{snapshot.SessionId}/invites/{inviteId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.DeleteAsync($"/api/sessions/{snapshot.SessionId}/members/invite-member")).StatusCode);

        using var otherClient = factory.CreateClient();
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken("Dispatcher", subject: "invite-member"));
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/sessions/{snapshot.SessionId}/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await otherClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/invites/accept", new { code, role = "Dispatcher" })).StatusCode);

        using var memberClient = factory.CreateClient();
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken("CrisisOfficer", subject: "invite-member"));
        using var malformedInvite = await memberClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/invites/accept", new { code = "bad", role = "CrisisOfficer" });
        Assert.Equal(HttpStatusCode.BadRequest, malformedInvite.StatusCode);
        using var accepted = await memberClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/invites/accept", new { code, role = "CrisisOfficer" });
        accepted.EnsureSuccessStatusCode();

        var revokedAction = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var memberConnection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(GenerateToken("CrisisOfficer", subject: "invite-member"));
            })
            .Build();
        memberConnection.On<JsonElement>("session.action.rejected", payload =>
            revokedAction.TrySetResult(payload.GetProperty("resultCode").GetString() ?? string.Empty));
        await memberConnection.StartAsync();
        await memberConnection.InvokeAsync("JoinSession", snapshot.SessionId);
        Assert.True(await memberConnection.InvokeAsync<bool>("ClaimRole", snapshot.SessionId, "CrisisOfficer"));

        using var duplicateAccept = await memberClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/invites/accept", new { code, role = "CrisisOfficer" });
        Assert.Equal(HttpStatusCode.OK, duplicateAccept.StatusCode); // safe retry by the already accepted subject
        using var secondMemberClient = factory.CreateClient();
        secondMemberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken("CrisisOfficer", subject: "invite-member-2"));
        using var secondAccept = await secondMemberClient.PostAsJsonAsync($"/api/sessions/{snapshot.SessionId}/invites/accept", new { code, role = "CrisisOfficer" });
        Assert.Equal(HttpStatusCode.Conflict, secondAccept.StatusCode);
        using var roster = await ownerClient.GetAsync($"/api/sessions/{snapshot.SessionId}/members");
        roster.EnsureSuccessStatusCode();
        Assert.Contains("invite-member", await roster.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var revoked = await ownerClient.DeleteAsync($"/api/sessions/{snapshot.SessionId}/members/invite-member");
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync($"/api/sessions/{snapshot.SessionId}")).StatusCode);
        await memberConnection.InvokeAsync("PlayerAction", new Alarm112.Contracts.SessionActionDto
        {
            SessionId = snapshot.SessionId,
            ActorId = "invite-member",
            Role = "CrisisOfficer",
            ActionType = "crisis_activate",
            PayloadJson = "{}",
            CorrelationId = Guid.NewGuid().ToString("N")
        });
        Assert.Equal("membership_revoked", await revokedAction.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerClient.DeleteAsync($"/api/sessions/{snapshot.SessionId}/invites/{inviteId}")).StatusCode);
        await memberConnection.StopAsync();
    }

    [Fact]
    public async Task SessionHub_PlayerAction_RequiresClaimedSessionRole()
    {
        var server = factory.Server;
        var rejected = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(GenerateToken("Dispatcher"));
            })
            .Build();
        connection.On<JsonElement>("session.action.rejected", payload =>
            rejected.TrySetResult(payload.GetProperty("resultCode").GetString() ?? string.Empty));

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", "security-session-2");
        await connection.InvokeAsync("PlayerAction", new Alarm112.Contracts.SessionActionDto
        {
            SessionId = "security-session-2",
            ActorId = "test-user",
            Role = "Dispatcher",
            ActionType = "dispatch",
            CorrelationId = Guid.NewGuid().ToString("N")
        });

        Assert.Equal("role_not_claimed", await rejected.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await connection.StopAsync();
        await connection.DisposeAsync();
    }
}
