using System.ComponentModel.DataAnnotations;
using Alarm112.Contracts;

namespace Alarm112.Api.Tests;

public sealed class ContractValidationTests
{
    private static IReadOnlyList<ValidationResult> Validate<T>(T model)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(model!);
        Validator.TryValidateObject(model!, context, results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void ShouldRejectSessionAction_WhenPayloadIsMissingForDispatch()
    {
        var results = Validate(new SessionActionDto
        {
            SessionId = "sess-1",
            ActorId = "actor-1",
            Role = "Dispatcher",
            ActionType = "dispatch",
            PayloadJson = null,
            CorrelationId = "corr-1"
        });

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(SessionActionDto.PayloadJson)));
    }

    [Fact]
    public void ShouldAllowSessionAction_WhenPayloadIsPresentForDispatch()
    {
        var results = Validate(new SessionActionDto
        {
            SessionId = "sess-1",
            ActorId = "actor-1",
            Role = "Dispatcher",
            ActionType = "dispatch",
            PayloadJson = "{\"incidentId\":\"INC-001\"}",
            CorrelationId = "corr-1"
        });

        Assert.DoesNotContain(results, r => r.MemberNames.Contains(nameof(SessionActionDto.PayloadJson)));
    }

    [Fact]
    public void ShouldRejectDispatchAction_WhenIncidentIdIsMissingForAssign()
    {
        var results = Validate(new DispatchActionDto
        {
            SessionId = "sess-1",
            ActorId = "actor-1",
            ActorRole = "Dispatcher",
            ActionType = "assign",
            UnitId = "AMB-01",
            IncidentId = null,
            CorrelationId = "corr-1",
            IsBot = false
        });

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(DispatchActionDto.IncidentId)));
    }

    [Fact]
    public void ShouldAllowDispatchAction_WhenIncidentIdIsMissingForHold()
    {
        var results = Validate(new DispatchActionDto
        {
            SessionId = "sess-1",
            ActorId = "actor-1",
            ActorRole = "Dispatcher",
            ActionType = "hold",
            UnitId = "AMB-01",
            IncidentId = null,
            CorrelationId = "corr-1",
            IsBot = false
        });

        Assert.DoesNotContain(results, r => r.MemberNames.Contains(nameof(DispatchActionDto.IncidentId)));
    }
}
