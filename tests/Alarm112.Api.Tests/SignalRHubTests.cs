using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Mvc.Testing;
using Alarm112.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Alarm112.Api.Tests;

/// <summary>
/// Tests for the SessionHub SignalR endpoint.
/// Verifies connection, JoinSession method, and heartbeat acknowledgement.
/// </summary>
public sealed class SignalRHubTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    [Fact]
    public async Task SessionHub_CanConnect_AndJoinSession()
    {
        // Build an in-process SignalR connection via the TestServer
        var server = factory.Server;
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
            {
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler();
            })
            .Build();

        await connection.StartAsync();
        Assert.Equal(HubConnectionState.Connected, connection.State);

        // JoinSession should succeed without throwing
        await connection.InvokeAsync("JoinSession", "test-session-001");

        await connection.StopAsync();
        Assert.Equal(HubConnectionState.Disconnected, connection.State);
    }

    [Fact]
    public async Task SessionHub_ReceivesHeartbeatAck_AfterRoleClaim()
    {
        var server = factory.Server;
        using var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/sessions/demo", new { });
        created.EnsureSuccessStatusCode();
        var snapshot = await created.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = snapshot.GetProperty("sessionId").GetString()!;
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
            {
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler();
            })
            .Build();

        connection.On<JsonElement>("session.heartbeat.ack", payload => received.TrySetResult(payload));

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", sessionId);
        Assert.True(await connection.InvokeAsync<bool>("ClaimRole", sessionId, "Dispatcher"));
        await connection.InvokeAsync("Heartbeat", sessionId, "Dispatcher");
        var acknowledgement = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await connection.StopAsync();

        Assert.Equal(sessionId, acknowledgement.GetProperty("sessionId").GetString());
        Assert.Equal("Dispatcher", acknowledgement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task SessionHub_HeartbeatReclaimsExpiredLeaseOnlyForPreviouslyClaimedConnection()
    {
        var server = factory.Server;
        using var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/sessions/demo", new { });
        created.EnsureSuccessStatusCode();
        var snapshot = await created.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = snapshot.GetProperty("sessionId").GetString()!;
        var ack = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();
        connection.On<JsonElement>("session.heartbeat.ack", payload => ack.TrySetResult(payload));

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", sessionId);
        Assert.True(await connection.InvokeAsync<bool>("ClaimRole", sessionId, "Dispatcher"));

        var registry = factory.Services.GetRequiredService<IConnectionRegistry>();
        Assert.True(registry.Unregister(connection.ConnectionId!, out var unregisteredSession, out var unregisteredRole));
        Assert.Equal(sessionId, unregisteredSession);
        Assert.Equal("Dispatcher", unregisteredRole);

        await connection.InvokeAsync("Heartbeat", sessionId, "Dispatcher");
        var acknowledgement = await ack.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(sessionId, acknowledgement.GetProperty("sessionId").GetString());
        Assert.True(registry.TryGet(connection.ConnectionId!, out var reclaimedSession, out var reclaimedRole));
        Assert.Equal(sessionId, reclaimedSession);
        Assert.Equal("Dispatcher", reclaimedRole);

        await connection.StopAsync();
    }

    [Fact]
    public async Task SessionHub_MultipleClients_CanJoinSameSession()
    {
        var server = factory.Server;

        var c1 = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();

        var c2 = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();

        await c1.StartAsync();
        await c2.StartAsync();

        // Both should be able to join the same session without errors
        await c1.InvokeAsync("JoinSession", "shared-session-99");
        await c2.InvokeAsync("JoinSession", "shared-session-99");

        Assert.Equal(HubConnectionState.Connected, c1.State);
        Assert.Equal(HubConnectionState.Connected, c2.State);

        await c1.StopAsync();
        await c2.StopAsync();
    }

    [Fact]
    public async Task SessionHub_ConnectionDropped_DoesNotCrashServer()
    {
        var server = factory.Server;

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", "disconnect-test");
        await connection.StopAsync();

        // Server health check should still pass after disconnection
        var client = factory.CreateClient();
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task SessionHub_InvalidSessionId_DoesNotThrowOrCrash()
    {
        var server = factory.Server;

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();

        await connection.StartAsync();

        // Hub should handle invalid session IDs gracefully (no crash, no unhandled exception)
        // Either ignores or returns error message — never crashes server
        var ex = await Record.ExceptionAsync(() =>
            connection.InvokeAsync("JoinSession", ""));

        // ex might be HubException if server rejects empty ID, or null if it's lenient
        // What matters: server does not crash
        var client = factory.CreateClient();
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        await connection.StopAsync();
    }
}
