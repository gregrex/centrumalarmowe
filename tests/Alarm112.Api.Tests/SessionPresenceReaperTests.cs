using Alarm112.Api.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

public sealed class SessionPresenceReaperTests
{
    [Fact]
    public async Task Sweep_UsesBotTakeoverOnlyForActiveHumanRolesWithoutPresence()
    {
        var store = new InMemorySessionStore();
        store.GetOrAdd("active-session", id => Snapshot(id, "Active",
        [
            new RoleSlotDto("Dispatcher", HasHuman: true, HasBot: false, OccupantId: "dispatcher-1"),
            new RoleSlotDto("CallOperator", HasHuman: true, HasBot: false, OccupantId: "operator-1"),
            new RoleSlotDto("CrisisOfficer", HasHuman: false, HasBot: true, OccupantId: null)
        ]));
        store.GetOrAdd("recovery-session", id => Snapshot(id, "Recovery",
        [new RoleSlotDto("Dispatcher", HasHuman: true, HasBot: false, OccupantId: "dispatcher-2")]));

        var registry = new InMemoryConnectionRegistry();
        registry.Register("operator-connection", "active-session", "CallOperator");
        var takeoverCalls = new List<(string SessionId, string Role)>();
        var reaper = new SessionPresenceReaper(
            store,
            registry,
            (sessionId, role, _) =>
            {
                takeoverCalls.Add((sessionId, role));
                return Task.CompletedTask;
            },
            NullLogger<SessionPresenceReaper>.Instance);

        await reaper.SweepOnceAsync();

        Assert.Equal([("active-session", "Dispatcher")], takeoverCalls);
    }

    private static SessionSnapshotDto Snapshot(string sessionId, string state, IReadOnlyCollection<RoleSlotDto> roles) =>
        new(sessionId, "code", state, roles, [], [], []);
}
