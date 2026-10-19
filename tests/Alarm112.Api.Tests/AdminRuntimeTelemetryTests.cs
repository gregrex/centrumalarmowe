using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

public sealed class AdminRuntimeTelemetryTests
{
    [Fact]
    public async Task RuntimeTelemetry_AggregatesAuthoritativeSnapshot()
    {
        var store = new InMemorySessionStore();
        store.Save(new SessionSnapshotDto(
            "telemetry-session",
            "TLM-001",
            "Active",
            [
                new RoleSlotDto("Dispatcher", true, false, "player-1"),
                new RoleSlotDto("CrisisOfficer", false, true, "bot-1")
            ],
            [
                new IncidentDto("INC-1", "Pożar", "Fire", "Critical", "Downtown", "Queued"),
                new IncidentDto("INC-2", "Kontrola", "Police", "Low", "North", "Resolved")
            ],
            [
                new DispatchUnitDto("U-1", "ambulance", "Available", "Downtown"),
                new DispatchUnitDto("U-2", "police", "Busy", "North")
            ],
            []));

        var result = await new AdminRuntimeTelemetryService(store).GetAsync();

        Assert.Equal(1, result.ActiveSessions);
        Assert.Equal(1, result.SessionsSampled);
        Assert.False(result.IsSampled);
        Assert.Equal(1, result.HumanRoles);
        Assert.Equal(1, result.BotRoles);
        Assert.Equal(2, result.TotalIncidents);
        Assert.Equal(1, result.OpenIncidents);
        Assert.Equal(1, result.CriticalIncidents);
        Assert.Equal(2, result.TotalUnits);
        Assert.Equal(1, result.AvailableUnits);
        Assert.Equal(1, result.StateCounts["Active"]);
    }
}
