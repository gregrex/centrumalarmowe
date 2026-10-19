using Alarm112.Application.Interfaces;
using Microsoft.Extensions.Hosting;

namespace Alarm112.Api.Services;

/// <summary>
/// Converts expired/missing presence leases into the normal bot-takeover flow.
/// Shared Redis presence makes this safe to run on every API node: the session
/// service's distributed session lock serializes competing sweepers.
/// </summary>
public sealed class SessionPresenceReaper(
    ISessionStore store,
    IConnectionRegistry registry,
    Func<string, string, CancellationToken, Task> handleDisconnect,
    ILogger<SessionPresenceReaper> logger) : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval);
        do
        {
            try
            {
                await SweepOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Session presence sweep failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task SweepOnceAsync(CancellationToken cancellationToken = default)
    {
        foreach (var sessionId in store.GetActiveSessionIds())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var snapshot = store.TryGet(sessionId);
            if (snapshot is null || !string.Equals(snapshot.State, "Active", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var roleSlot in snapshot.Roles.Where(role => role.HasHuman))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (registry.GetConnectionsForRole(sessionId, roleSlot.Role).Count != 0)
                    continue;

                logger.LogWarning(
                    "No active connection lease for human role {Role} in session {SessionId}; starting bot takeover.",
                    roleSlot.Role, sessionId);
                await handleDisconnect(sessionId, roleSlot.Role, cancellationToken);
            }
        }
    }
}
