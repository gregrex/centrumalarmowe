using System.Net;
using System.Net.Http.Json;
using Alarm112.Application.Services;
using Alarm112.Contracts;

namespace Alarm112.Api.Tests;

public sealed class SharedActionEndpointTests : IClassFixture<Alarm112ApiFactory>
{
    private readonly Alarm112ApiFactory _factory;

    public SharedActionEndpointTests(Alarm112ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task SharedActionQueue_PendsUntilSecondRoleConfirms_ThenResolves()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/sessions/demo", new { });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var snapshot = await create.Content.ReadFromJsonAsync<SessionSnapshotDto>();
        Assert.NotNull(snapshot);
        var url = $"/api/sessions/{snapshot.SessionId}/shared-actions";

        var body = new
        {
            sharedActionId = "sa-e2e-quorum",
            incidentId = "inc.endpoint.quorum",
            actionType = "shared.escalate.major-incident",
            requestedByRole = "CallOperator",
            requiredRoles = new[] { "CallOperator", "Dispatcher" },
            timeoutSeconds = 20,
            allowBotAssist = false
        };

        var first = await client.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstAck = await first.Content.ReadFromJsonAsync<SharedActionAckDto>();
        Assert.NotNull(firstAck);
        Assert.Equal(SharedActionCoordinator.CodePending, firstAck!.ResultCode);

        var second = await client.PostAsJsonAsync(url, new
        {
            sharedActionId = "sa-e2e-quorum",
            incidentId = "inc.endpoint.quorum",
            actionType = "shared.escalate.major-incident",
            requestedByRole = "Dispatcher",
            requiredRoles = new[] { "CallOperator", "Dispatcher" },
            timeoutSeconds = 20,
            allowBotAssist = false
        });
        var secondAck = await second.Content.ReadFromJsonAsync<SharedActionAckDto>();
        Assert.NotNull(secondAck);
        Assert.Equal(SharedActionCoordinator.CodeResolved, secondAck!.ResultCode);
        Assert.True(secondAck.Accepted);

        var queue = await client.GetFromJsonAsync<SharedActionQueueDto>(url);
        Assert.NotNull(queue);
        Assert.Equal(1, queue!.Resolved);
        Assert.Contains("sa-e2e-quorum", queue.Items.Select(item => item.SharedActionId));
    }

    [Fact]
    public async Task SharedActionQueue_RejectsConflictingActionOnSameIncident()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/sessions/demo", new { });
        var snapshot = await create.Content.ReadFromJsonAsync<SessionSnapshotDto>();
        Assert.NotNull(snapshot);
        var url = $"/api/sessions/{snapshot.SessionId}/shared-actions";

        await client.PostAsJsonAsync(url, new
        {
            sharedActionId = "sa-e2e-first",
            incidentId = "inc.endpoint.conflict",
            actionType = "shared.escalate.major-incident",
            requestedByRole = "CallOperator",
            requiredRoles = new[] { "CallOperator", "Dispatcher" },
            timeoutSeconds = 20,
            allowBotAssist = false
        });

        var conflict = await client.PostAsJsonAsync(url, new
        {
            sharedActionId = "sa-e2e-second",
            incidentId = "inc.endpoint.conflict",
            actionType = "shared.lock.high-priority-lane",
            requestedByRole = "OperationsCoordinator",
            requiredRoles = new[] { "OperationsCoordinator" },
            timeoutSeconds = 20,
            allowBotAssist = false
        });
        var ack = await conflict.Content.ReadFromJsonAsync<SharedActionAckDto>();
        Assert.NotNull(ack);
        Assert.Equal(SharedActionCoordinator.CodeConflict, ack!.ResultCode);

        var queue = await client.GetFromJsonAsync<SharedActionQueueDto>(url);
        Assert.Equal(1, queue!.Conflict);
    }
}