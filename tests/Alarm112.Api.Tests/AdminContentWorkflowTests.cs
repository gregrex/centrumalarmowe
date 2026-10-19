using System.Text.Json;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

public sealed class AdminContentWorkflowTests
{
    [Fact]
    public async Task ScenarioWorkflow_RequiresGatesBeforeReleaseAndFeedsActiveCatalog()
    {
        var root = FindSolutionRoot() ?? throw new InvalidOperationException("Solution root was not found.");
        var loader = new JsonContentBundleLoader(Path.Combine(root, "data"));
        var store = new InMemoryAdminContentWorkflowStore();
        var catalog = new AdminScenarioCatalogService(loader, store);
        var workflow = new AdminContentWorkflowService(loader, store, catalog);
        var payload = """
            {"chapters":[{"id":"cms-test","title":"CMS test","theme":"Test","difficulty":"normal","missions":[{"id":"cms-mission","title":"CMS mission","durationMinutes":10,"severity":"Low","recommendedRoles":["Dispatcher"],"weather":"clear","timeOfDay":"day"}]}]}
            """;

        var baseline = await workflow.GetScenarioWorkflowAsync();
        Assert.Equal("Released", baseline.ActiveVersion?.LifecycleState);

        var draft = await workflow.CreateScenarioDraftAsync(new AdminScenarioDraftRequestDto(payload, "test draft", "tester"));
        Assert.NotNull(draft.VersionId);
        Assert.True(draft.Validation.IsValid);

        Assert.True(await workflow.TransitionScenarioAsync(draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.True(await workflow.TransitionScenarioAsync(draft.VersionId.Value, "Playtest", new(null, "tester")));
        Assert.True(await workflow.TransitionScenarioAsync(draft.VersionId.Value, "Approved", new(null, "tester")));
        Assert.True(await workflow.PublishScenarioAsync(draft.VersionId.Value, new("release test", "tester")));

        var active = await catalog.GetAsync(default);
        Assert.True(active.IsValid);
        Assert.Single(active.Chapters);
        Assert.Equal("cms-test", active.Chapters.Single().Id);
        var state = await workflow.GetScenarioWorkflowAsync();
        Assert.Equal(draft.VersionId, state.ActiveVersion?.Id);
        Assert.Contains(state.History, version => version.LifecycleState == "Archived");
    }

    [Fact]
    public async Task ScenarioWorkflow_RejectsInvalidDraftAtValidationGate()
    {
        var root = FindSolutionRoot() ?? throw new InvalidOperationException("Solution root was not found.");
        var loader = new JsonContentBundleLoader(Path.Combine(root, "data"));
        var store = new InMemoryAdminContentWorkflowStore();
        var catalog = new AdminScenarioCatalogService(loader, store);
        var workflow = new AdminContentWorkflowService(loader, store, catalog);

        var draft = await workflow.CreateScenarioDraftAsync(new AdminScenarioDraftRequestDto("{}", null, "tester"));

        Assert.NotNull(draft.VersionId);
        Assert.False(draft.Validation.IsValid);
        Assert.False(await workflow.TransitionScenarioAsync(draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.False(await workflow.PublishScenarioAsync(draft.VersionId.Value, new(null, "tester")));
    }

    private static string? FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Alarm112.sln"))) return directory.FullName;
            directory = directory.Parent;
        }
        return null;
    }
}
