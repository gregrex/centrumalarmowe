using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

public sealed class AdminContentBundleWorkflowTests
{
    private const string OneEventPayload = """
        {"incidents":[{"id":"cms-event","category":"medyczny","severity":"High","defaultStatus":"dispatched","zone":"centrum"}]}
        """;

    private const string BrokenBotPayload = """
        {"profiles":[{"id":"broken-bot","style":"reckless","cooldownMs":50,"riskTolerance":2.5}]}
        """;

    private const string OneMissionPayload = """
        {"missionId":"cms-mission","name":"Cms Mission","description":"desc","difficulty":"Hard","recommendedRoles":["Operator"],"timeline":[{"atSeconds":0,"event":"start","label":"Start"},{"atSeconds":60,"event":"incident.medical.fainting","label":"X"}]}
        """;

    private const string BrokenMissionPayload = """
        {"missionId":"cms-mission","name":"Cms Mission","description":"d","recommendedRoles":[],"timeline":[{"atSeconds":50,"event":"a","label":"A"},{"atSeconds":10,"event":"b","label":"B"}]}
        """;
    [Fact]
    public async Task EventCatalogWorkflow_PublishesValidatedDraftAndKeepsAuditHistory()
    {
        var (loader, store, workflow) = CreateStack();

        var baseline = await workflow.GetBundleWorkflowAsync("events");
        Assert.Equal("Released", baseline.ActiveVersion?.LifecycleState);

        var draft = await workflow.CreateBundleDraftAsync("events", new AdminContentDraftRequestDto(OneEventPayload, "cms event", "tester"));
        Assert.NotNull(draft.VersionId);
        Assert.True(draft.Validation.IsValid);

        Assert.True(await workflow.TransitionBundleAsync("events", draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.True(await workflow.TransitionBundleAsync("events", draft.VersionId.Value, "Playtest", new(null, "tester")));
        Assert.True(await workflow.TransitionBundleAsync("events", draft.VersionId.Value, "Approved", new(null, "tester")));
        Assert.True(await workflow.PublishBundleAsync("events", draft.VersionId.Value, new("release events", "tester")));

        var state = await workflow.GetBundleWorkflowAsync("events");
        Assert.Equal(ContentBundleSchemaRules.IncidentTypeBundle, state.Bundle);
        Assert.Equal(draft.VersionId, state.ActiveVersion?.Id);
        Assert.Equal("Released", state.ActiveVersion?.LifecycleState);
        Assert.Contains("cms-event", state.ActiveVersion!.PayloadJson!);
        Assert.Contains(state.History, version => version.LifecycleState == "Archived");
    }

    [Fact]
    public async Task BotPolicyWorkflow_RejectsUnknownStyleAndInvalidCooldown()
    {
        var (loader, store, workflow) = CreateStack();

        var draft = await workflow.CreateBundleDraftAsync("bots", new AdminContentDraftRequestDto(BrokenBotPayload, null, "tester"));
        Assert.NotNull(draft.VersionId);
        Assert.False(draft.Validation.IsValid);
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("Unknown bot style", StringComparison.Ordinal));
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("cooldownMs", StringComparison.Ordinal));

        Assert.False(await workflow.TransitionBundleAsync("bots", draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.False(await workflow.PublishBundleAsync("bots", draft.VersionId.Value, new(null, "tester")));
    }

    [Fact]
    public async Task BundleWorkflow_CreatesReleasedBaselineForSchemaBundles()
    {
        var (loader, store, workflow) = CreateStack();

        foreach (var entity in new[] { "events", "actions", "bots", "missions", "mission-runtime", "mission-script" })
        {
            var state = await workflow.GetBundleWorkflowAsync(entity);
            Assert.Equal("Released", state.ActiveVersion?.LifecycleState);
            Assert.DoesNotContain(state.Issues, issue => issue.Severity == "Error");
        }
    }

    [Fact]
    public async Task BundleWorkflow_RejectsUnknownEntity()
    {
        var (loader, store, workflow) = CreateStack();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => workflow.GetBundleWorkflowAsync("roles"));
        Assert.True(AdminContentWorkflowService.IsKnownEntity("Scenarios"));
        Assert.False(AdminContentWorkflowService.IsKnownEntity("roles"));
    }

    [Fact]
    public async Task OperationsCatalog_PrefersReleasedCmsPayloadOverCheckedInFile()
    {
        var (loader, store, workflow) = CreateStack();

        var draft = await workflow.CreateBundleDraftAsync("events", new AdminContentDraftRequestDto(OneEventPayload, null, "tester"));
        Assert.NotNull(draft.VersionId);
        Assert.True(await workflow.TransitionBundleAsync("events", draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.True(await workflow.TransitionBundleAsync("events", draft.VersionId.Value, "Playtest", new(null, "tester")));
        Assert.True(await workflow.TransitionBundleAsync("events", draft.VersionId.Value, "Approved", new(null, "tester")));
        Assert.True(await workflow.PublishBundleAsync("events", draft.VersionId.Value, new(null, "tester")));

        var operations = await new AdminOperationsCatalogService(loader, store).GetAsync();

        Assert.True(operations.IsValid);
        Assert.Single(operations.IncidentTypes);
        Assert.Equal("cms-event", operations.IncidentTypes.Single().Id);
    }

    [Fact]
    public async Task MissionWorkflow_PublishesValidatedDraftAndKeepsAuditHistory()
    {
        var (loader, store, workflow) = CreateStack();

        var baseline = await workflow.GetBundleWorkflowAsync("missions");
        Assert.Equal("Released", baseline.ActiveVersion?.LifecycleState);

        var draft = await workflow.CreateBundleDraftAsync("missions", new AdminContentDraftRequestDto(OneMissionPayload, "cms mission", "tester"));
        Assert.NotNull(draft.VersionId);
        Assert.True(draft.Validation.IsValid);

        Assert.True(await workflow.TransitionBundleAsync("missions", draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.True(await workflow.TransitionBundleAsync("missions", draft.VersionId.Value, "Playtest", new(null, "tester")));
        Assert.True(await workflow.TransitionBundleAsync("missions", draft.VersionId.Value, "Approved", new(null, "tester")));
        Assert.True(await workflow.PublishBundleAsync("missions", draft.VersionId.Value, new("release mission", "tester")));

        var state = await workflow.GetBundleWorkflowAsync("missions");
        Assert.Equal(ContentBundleSchemaRules.MissionBundle, state.Bundle);
        Assert.Equal(draft.VersionId, state.ActiveVersion?.Id);
        Assert.Contains("cms-mission", state.ActiveVersion!.PayloadJson!);
        Assert.Contains(state.History, version => version.LifecycleState == "Archived");
    }

    [Fact]
    public async Task MissionWorkflow_RejectsMissingDifficultyEmptyRolesAndUnsortedTimeline()
    {
        var (loader, store, workflow) = CreateStack();

        var draft = await workflow.CreateBundleDraftAsync("missions", new AdminContentDraftRequestDto(BrokenMissionPayload, null, "tester"));
        Assert.NotNull(draft.VersionId);
        Assert.False(draft.Validation.IsValid);
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("difficulty", StringComparison.Ordinal));
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("recommended role", StringComparison.Ordinal));
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("ascending", StringComparison.Ordinal));

        Assert.False(await workflow.TransitionBundleAsync("missions", draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.False(await workflow.PublishBundleAsync("missions", draft.VersionId.Value, new(null, "tester")));
    }
    private static (JsonContentBundleLoader Loader, InMemoryAdminContentWorkflowStore Store, AdminContentWorkflowService Workflow) CreateStack()
    {
        var root = FindSolutionRoot() ?? throw new InvalidOperationException("Solution root was not found.");
        var loader = new JsonContentBundleLoader(Path.Combine(root, "data"));
        var store = new InMemoryAdminContentWorkflowStore();
        var catalog = new AdminScenarioCatalogService(loader, store);
        return (loader, store, new AdminContentWorkflowService(loader, store, catalog));
    }

    private static string? FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Alarm112.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }
        return null;
    }
}