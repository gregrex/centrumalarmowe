using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Domain;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

public class SessionServiceTests
{
    private static SessionService CreateService(out InMemorySessionStore store)
    {
        store = new InMemorySessionStore();
        return new SessionService(
            store,
            new InMemoryDistributedCacheService(NullLogger<InMemoryDistributedCacheService>.Instance),
            new InMemoryDistributedLockService(),
            NullLogger<SessionService>.Instance);
    }

    private static SessionService CreateServiceWithCategories(out InMemorySessionStore store)
    {
        store = new InMemorySessionStore();
        return new SessionService(
            store,
            new InMemoryDistributedCacheService(NullLogger<InMemoryDistributedCacheService>.Instance),
            new InMemoryDistributedLockService(),
            NullLogger<SessionService>.Instance,
            new IncidentCategoryCatalog());
    }


    private static SessionActionDto MakeAction(string sessionId, string actionType, string? payload = null) =>
        new SessionActionDto
        {
            SessionId = sessionId,
            ActorId = "player-1",
            Role = "CallOperator",
            ActionType = actionType,
            PayloadJson = payload,
            CorrelationId = Guid.NewGuid().ToString("N")[..16]
        };

    [Fact]
    public async Task CreateDemoSession_CreatesUniqueSessionIds()
    {
        var service = CreateService(out _);
        var s1 = await service.CreateDemoSessionAsync(default);
        var s2 = await service.CreateDemoSessionAsync(default);

        Assert.NotEqual(s1.SessionId, s2.SessionId);
        Assert.NotEmpty(s1.SessionId);
    }

    [Fact]
    public async Task CreateDemoSession_SnapshotHasActiveState()
    {
        var service = CreateService(out _);
        var snapshot = await service.CreateDemoSessionAsync(default);
        Assert.Equal("Active", snapshot.State);
    }

    [Fact]
    public async Task CreateDemoSession_UsesCanonicalRolesAndStatuses()
    {
        var service = CreateService(out _);
        var snapshot = await service.CreateDemoSessionAsync(default);

        Assert.Contains(snapshot.Roles, role => role.Role == "CallOperator");
        Assert.Contains(snapshot.Roles, role => role.Role == "OperationsCoordinator");
        Assert.Contains(snapshot.Incidents, incident => incident.Status == "pending");
        Assert.Contains(snapshot.Units, unit => unit.Status == "available");
    }

    [Fact]
    public async Task GetSnapshot_ReturnsStoredSession()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var fetched = await service.GetSnapshotAsync(created.SessionId, default);

        Assert.NotNull(fetched);
        Assert.Equal(created.SessionId, fetched.SessionId);
    }

    [Fact]
    public async Task GetSnapshot_UnknownId_ReturnsNull()
    {
        var service = CreateService(out _);
        var snapshot = await service.GetSnapshotAsync("brand-new-id", default);
        Assert.Null(snapshot);
    }

    [Fact]
    public async Task ApplyAction_Dispatch_ReturnsSuccess()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();

        var result = await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "dispatch", $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}"),
            default);

        Assert.True(result.Success);
        Assert.Equal("dispatch", result.ActionType);
        Assert.False(result.Duplicate);
    }

    [Fact]
    public async Task ApplyAction_Dispatch_AcceptsEscalatedIncident()
    {
        var service = CreateService(out var store);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();
        store.Save(created with
        {
            Incidents = created.Incidents.Select(item => item.IncidentId == incident.IncidentId
                ? item with { Status = "escalated" }
                : item).ToList()
        });

        var result = await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "dispatch", $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}"),
            default);

        Assert.True(result.Success, result.Message);
        var after = store.TryGet(created.SessionId);
        Assert.NotNull(after);
        Assert.Equal("dispatched", after!.Incidents.First().Status);
        Assert.Equal("dispatched", after.Units.First().Status);
    }

    [Fact]
    public async Task ApplyBotAction_RejectsIfRoleReturnedToHumanBeforeActionLock()
    {
        var service = CreateService(out var store);
        var created = await service.CreateDemoSessionAsync(default);
        var returnedToHuman = created with
        {
            Roles = created.Roles.Select(role => role.Role == "Dispatcher"
                ? role with { HasHuman = true, HasBot = false, OccupantId = "dispatcher-player" }
                : role).ToList()
        };
        store.Save(returnedToHuman);
        var incident = created.Incidents.First();
        var unit = created.Units.First();
        var action = MakeAction(created.SessionId, "dispatch", $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}");
        action.ActorId = "bot:Dispatcher";
        action.Role = "Dispatcher";

        var result = await service.ApplyBotActionAsync(created.SessionId, action, default);

        Assert.False(result.Success);
        Assert.Contains("no longer controls role", result.Message, StringComparison.Ordinal);
        var after = store.TryGet(created.SessionId);
        Assert.NotNull(after);
        Assert.Equal("pending", after!.Incidents.First().Status);
        Assert.Contains(after.Roles, role => role.Role == "Dispatcher" && role.HasHuman && !role.HasBot);
    }

    [Fact]
    public async Task ApplyAction_Escalate_ChangesIncidentToEscalated()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();

        var action = MakeAction(created.SessionId, "escalate", $"{{\"incidentId\":\"{incident.IncidentId}\"}}");
        action.Role = "OperationsCoordinator";

        await service.ApplyActionAsync(created.SessionId, action, default);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        var updatedIncident = updated.Incidents.First(i => i.IncidentId == incident.IncidentId);
        Assert.Equal("escalated", updatedIncident.Status);
    }

    [Fact]
    public async Task ApplyAction_Escalate_KnownCategoryTagsIncident()
    {
        var service = CreateServiceWithCategories(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();

        var action = MakeAction(created.SessionId, "escalate",
            $"{{\"incidentId\":\"{incident.IncidentId}\",\"category\":\"water-rescue\"}}");
        action.Role = "OperationsCoordinator";

        var result = await service.ApplyActionAsync(created.SessionId, action, default);
        Assert.True(result.Success);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        var updatedIncident = updated.Incidents.First(i => i.IncidentId == incident.IncidentId);
        Assert.Equal("escalated", updatedIncident.Status);
        Assert.Equal("WaterRescue", updatedIncident.Category);
    }

    [Fact]
    public async Task ApplyAction_Escalate_UnknownCategoryFallsBackToOther()
    {
        var service = CreateServiceWithCategories(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();

        var action = MakeAction(created.SessionId, "escalate",
            $"{{\"incidentId\":\"{incident.IncidentId}\",\"category\":\"ufo\"}}");
        action.Role = "OperationsCoordinator";

        var result = await service.ApplyActionAsync(created.SessionId, action, default);
        Assert.True(result.Success);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        var updatedIncident = updated.Incidents.First(i => i.IncidentId == incident.IncidentId);
        Assert.Equal(IncidentCategoryRules.FallbackKey, updatedIncident.Category);
    }

    [Fact]
    public async Task ApplyAction_Escalate_MissingCategoryKeepsIncidentCategory()
    {
        var service = CreateServiceWithCategories(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();

        var action = MakeAction(created.SessionId, "escalate",
            $"{{\"incidentId\":\"{incident.IncidentId}\"}}");
        action.Role = "OperationsCoordinator";

        var result = await service.ApplyActionAsync(created.SessionId, action, default);
        Assert.True(result.Success);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        var updatedIncident = updated.Incidents.First(i => i.IncidentId == incident.IncidentId);
        Assert.Equal("escalated", updatedIncident.Status);
        Assert.Equal(incident.Category, updatedIncident.Category);
    }


    [Fact]
    public async Task ApplyAction_Resolve_ReturnsSuccess()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();

        await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "dispatch", $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}"),
            default);

        var result = await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "resolve", $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}"),
            default);

        Assert.True(result.Success);
    }

    [Fact]
    public async Task ApplyAction_Dispatch_WithoutPayload_ReturnsFailure()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var action = new SessionActionDto
        {
            SessionId = created.SessionId,
            ActorId = "player-1",
            Role = "CallOperator",
            ActionType = "dispatch",  // valid for DataAnnotations, but payload is empty
            PayloadJson = null,
            CorrelationId = "abc"
        };

        var result = await service.ApplyActionAsync(created.SessionId, action, default);
        Assert.False(result.Success);
        Assert.Contains("requires payloadJson", result.Message);
    }

    [Fact]
    public async Task ApplyAction_PersistsChangesToStore()
    {
        var service = CreateService(out var store);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();

        await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "escalate", $"{{\"incidentId\":\"{incident.IncidentId}\"}}"),
            default);

        var stored = store.GetOrAdd(created.SessionId, _ => throw new Exception("should not recreate"));
        var storedIncident = stored.Incidents.First(i => i.IncidentId == incident.IncidentId);
        Assert.Equal("escalated", storedIncident.Status);
    }

    [Fact]
    public async Task ApplyAction_Dispatch_InvalidJson_LeavesSnapshotUnchanged()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "dispatch", "{\"incidentId\":\"broken\""),
            default);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        Assert.Equivalent(created, updated);
    }

    [Fact]
    public async Task ApplyAction_Escalate_MissingIncidentId_LeavesSnapshotUnchanged()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "escalate", "{\"wrongField\":\"inc-1\"}"),
            default);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        Assert.Equivalent(created, updated);
    }

    [Fact]
    public async Task ApplyAction_Dispatch_XssLikePayload_DoesNotMatchOrMutateEntities()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(
                created.SessionId,
                "dispatch",
                "{\"incidentId\":\"<script>alert(1)</script>\",\"unitId\":\"<img src=x onerror=alert(1)>\"}"),
            default);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        Assert.Equivalent(created, updated);
    }

    [Fact]
    public async Task ApplyAction_Dispatch_UnknownIdentifiers_LeavesSnapshotUnchanged()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "dispatch", "{\"incidentId\":\"missing-incident\",\"unitId\":\"missing-unit\"}"),
            default);

        var updated = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(updated);
        Assert.Equivalent(created, updated);
    }

    [Fact]
    public async Task ApplyAction_Dispatch_RepeatedPayload_IsEffectivelyIdempotent()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();
        var action = MakeAction(
            created.SessionId,
            "dispatch",
            $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}");

        await service.ApplyActionAsync(created.SessionId, action, default);
        var afterFirst = await service.GetSnapshotAsync(created.SessionId, default);

        await service.ApplyActionAsync(created.SessionId, action, default);
        var afterSecond = await service.GetSnapshotAsync(created.SessionId, default);

        Assert.NotNull(afterFirst);
        Assert.NotNull(afterSecond);
        Assert.Equivalent(afterFirst, afterSecond);
    }

    [Fact]
    public async Task ApplyAction_SameCorrelationId_ReturnsDuplicateReplay()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();
        var action = MakeAction(
            created.SessionId,
            "dispatch",
            $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}");

        var first = await service.ApplyActionAsync(created.SessionId, action, default);
        var second = await service.ApplyActionAsync(created.SessionId, action, default);

        Assert.True(first.Success);
        Assert.True(second.Success);
        Assert.True(second.Duplicate);
    }

    [Fact]
    public async Task ApplyAction_BodySessionIdMismatch_ReturnsFailure()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();
        var action = MakeAction(
            "other-session",
            "dispatch",
            $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}");

        var result = await service.ApplyActionAsync(created.SessionId, action, default);

        Assert.False(result.Success);
        Assert.Contains("must match", result.Message);
    }

    [Fact]
    public void SessionStateMachine_RejectsTerminalAndSkippedTransitions()
    {
        Assert.True(SessionStateMachine.CanTransition(SessionState.Draft, SessionState.Lobby));
        Assert.True(SessionStateMachine.CanTransition(SessionState.Active, SessionState.Recovery));
        Assert.True(SessionStateMachine.CanTransition(SessionState.Summary, SessionState.Archived));
        Assert.False(SessionStateMachine.CanTransition(SessionState.Draft, SessionState.Active));
        Assert.False(SessionStateMachine.CanTransition(SessionState.Archived, SessionState.Draft));
    }

    [Fact]
    public async Task TransitionState_PersistsAllowedTransitionAndRejectsInvalidOne()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        var recovery = await service.TransitionStateAsync(
            created.SessionId, "Recovery", "manual recovery test", default);
        Assert.True(recovery.Success);
        Assert.Equal("Active", recovery.FromState);
        Assert.Equal("Recovery", recovery.ToState);

        var invalid = await service.TransitionStateAsync(
            created.SessionId, "Lobby", "must be rejected", default);
        Assert.False(invalid.Success);
        Assert.Contains("not allowed", invalid.Message);

        var snapshot = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(snapshot);
        Assert.Equal("Recovery", snapshot.State);
    }

    [Fact]
    public async Task DisconnectAndReconnect_MoveActiveSessionThroughRecovery()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        Assert.True(await service.HandlePlayerReconnectAsync(created.SessionId, "CallOperator", "operator-1", default));
        await service.HandlePlayerDisconnectAsync(created.SessionId, "CallOperator", default);
        var duringRecovery = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(duringRecovery);
        Assert.Equal("Recovery", duringRecovery.State);
        Assert.Contains(duringRecovery.Roles, role =>
            role.Role == "CallOperator" && !role.HasHuman && role.HasBot);

        Assert.True(await service.HandlePlayerReconnectAsync(created.SessionId, "CallOperator", "operator-reconnected", default));
        var afterReconnect = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(afterReconnect);
        Assert.Equal("Active", afterReconnect.State);
        Assert.Contains(afterReconnect.Roles, role =>
            role.Role == "CallOperator" && role.HasHuman && !role.HasBot && role.OccupantId == "operator-reconnected");
    }

    [Fact]
    public async Task Reconnect_RejectsDifferentOccupantForHumanRole()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        Assert.True(await service.HandlePlayerReconnectAsync(created.SessionId, "Dispatcher", "player-one", default));
        Assert.False(await service.HandlePlayerReconnectAsync(created.SessionId, "Dispatcher", "player-two", default));

        var snapshot = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(snapshot);
        Assert.Contains(snapshot.Roles, role =>
            role.Role == "Dispatcher" && role.HasHuman && !role.HasBot && role.OccupantId == "player-one");
    }

    [Fact]
    public async Task ConcurrentReconnectClaims_OnlyOneOccupantWinsRole()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        var claims = await Task.WhenAll(
            service.HandlePlayerReconnectAsync(created.SessionId, "Dispatcher", "player-one", default),
            service.HandlePlayerReconnectAsync(created.SessionId, "Dispatcher", "player-two", default));

        Assert.Single(claims, accepted => accepted);
        var snapshot = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(snapshot);
        var dispatcher = Assert.Single(snapshot.Roles, role => role.Role == "Dispatcher");
        Assert.True(dispatcher.HasHuman);
        Assert.False(dispatcher.HasBot);
        Assert.Contains(dispatcher.OccupantId, new[] { "player-one", "player-two" });
    }

    [Fact]
    public async Task Reconnect_DoesNotLetOneOccupantHoldMultipleRoles()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);

        Assert.True(await service.HandlePlayerReconnectAsync(created.SessionId, "Dispatcher", "player-one", default));
        Assert.False(await service.HandlePlayerReconnectAsync(created.SessionId, "CrisisOfficer", "player-one", default));

        var snapshot = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(snapshot);
        Assert.Single(snapshot.Roles, role => role.HasHuman && role.OccupantId == "player-one");
    }

    [Fact]
    public async Task ApplyAction_DoesNotMutateSummaryOrArchivedSession()
    {
        var service = CreateService(out _);
        var created = await service.CreateDemoSessionAsync(default);
        var incident = created.Incidents.First();
        var unit = created.Units.First();

        Assert.True((await service.TransitionStateAsync(created.SessionId, "Summary", null, default)).Success);
        var summaryResult = await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "dispatch", $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}"),
            default);
        Assert.False(summaryResult.Success);

        Assert.True((await service.TransitionStateAsync(created.SessionId, "Archived", null, default)).Success);
        var archivedResult = await service.ApplyActionAsync(
            created.SessionId,
            MakeAction(created.SessionId, "resolve", $"{{\"incidentId\":\"{incident.IncidentId}\",\"unitId\":\"{unit.UnitId}\"}}"),
            default);
        Assert.False(archivedResult.Success);

        var snapshot = await service.GetSnapshotAsync(created.SessionId, default);
        Assert.NotNull(snapshot);
        Assert.Equal("Archived", snapshot.State);
        Assert.Equal("pending", snapshot.Incidents.First(i => i.IncidentId == incident.IncidentId).Status);
    }
}
