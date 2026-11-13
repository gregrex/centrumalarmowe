using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Persistence;
using Xunit;

namespace Alarm112.Api.Tests;

/// <summary>
/// R2.5: the mission runtime and the mission timeline are CMS-managed bundles, so a publish
/// hot-swaps the live mission state without restarting the session host. The checked-in files
/// stay the fallback until a version is Released, and both bundles must describe the same mission.
/// </summary>
public sealed class MissionRuntimeHotReloadTests
{
    private const string FileRuntimePayload = """
        {"missionId":"mission.01.04","titleKey":"mission.01.04.title","difficulty":"medium_high","runtimeState":"runtime.active","cityStability":68,"pressureState":"medium","activeIncidents":[{"id":"inc.med.001","type":"medical","priority":"critical","node":"west_bridge","assignedUnitId":"ems.alpha"},{"id":"inc.fire.002","type":"fire","priority":"high","node":"mall_block"},{"id":"inc.pol.003","type":"police","priority":"medium","node":"stadium_perimeter"}],"availableUnits":[{"id":"ems.alpha","type":"ambulance","status":"en_route","etaSeconds":55,"cooldownSeconds":0},{"id":"fire.bravo","type":"fire_engine","status":"busy","etaSeconds":90,"cooldownSeconds":35},{"id":"police.delta","type":"patrol","status":"available","etaSeconds":40,"cooldownSeconds":0}]}
        """;

    private const string ReleasedRuntimePayload = """
        {"missionId":"mission.01.07","titleKey":"mission.01.07.title","difficulty":"high","runtimeState":"runtime.active","cityStability":41,"pressureState":"high","activeIncidents":[{"id":"inc.med.010","type":"medical","priority":"critical","node":"west_bridge"},{"id":"inc.pol.011","type":"police","priority":"high","node":"mall_block","assignedUnitId":"police.delta"}],"availableUnits":[{"id":"police.delta","type":"patrol","status":"available","etaSeconds":30,"cooldownSeconds":0}]}
        """;

    private const string RepublishedRuntimePayload = """
        {"missionId":"mission.01.09","titleKey":"mission.01.09.title","difficulty":"low","runtimeState":"runtime.paused","cityStability":77,"pressureState":"low","activeIncidents":[{"id":"inc.med.020","type":"medical","priority":"low","node":"west_bridge"}],"availableUnits":[{"id":"ems.beta","type":"ambulance","status":"available","etaSeconds":20,"cooldownSeconds":0},{"id":"fire.gamma","type":"fire_engine","status":"available","etaSeconds":25,"cooldownSeconds":10}]}
        """;

    private const string FileScriptPayload = """
        {"missionId":"mission.01.04","timeline":[{"atSeconds":0,"event":"briefing_confirmed"},{"atSeconds":35,"event":"incident.medical.spawn"},{"atSeconds":120,"event":"mission.complete.gate"}]}
        """;

    private const string ReleasedScriptPayload = """
        {"missionId":"mission.01.07","timeline":[{"atSeconds":0,"event":"briefing_confirmed"},{"atSeconds":20,"event":"runtime_open"},{"atSeconds":60,"event":"incident.medical.spawn"},{"atSeconds":140,"event":"incident.police.spawn"},{"atSeconds":200,"event":"mission.complete.gate"}]}
        """;

    private const string RepublishedScriptPayload = """
        {"missionId":"mission.01.09","timeline":[{"atSeconds":10,"event":"runtime_open"},{"atSeconds":90,"event":"mission.abort.gate"}]}
        """;

    [Fact]
    public async Task ReleasedMissionRuntime_WinsOverTheCheckedInFile()
    {
        var (loader, store) = CreateStack();
        var runtime = new MissionRuntimeService(loader);

        var fromFile = await runtime.GetMissionRuntimeAsync(null, CancellationToken.None);
        Assert.Equal("mission.01.04", fromFile.MissionId);
        Assert.Equal(68, fromFile.CityStability);
        Assert.Equal(3, fromFile.ActiveIncidents.Count);

        var id = await store.CreateDraftAsync(ContentBundleSchemaRules.MissionRuntimeBundle, "r25-1", ReleasedRuntimePayload, null, "tester");
        Assert.True(await store.TransitionAsync(id, "Approved", "tester", null));
        Assert.True(await store.PublishAsync(id, "tester", null));

        var fromRelease = await runtime.GetMissionRuntimeAsync(null, CancellationToken.None);
        Assert.Equal("mission.01.07", fromRelease.MissionId);
        Assert.Equal(41, fromRelease.CityStability);
        Assert.Equal(2, fromRelease.ActiveIncidents.Count);
        Assert.Single(fromRelease.AvailableUnits);
    }

    [Fact]
    public async Task RepublishedMissionRuntime_HotReloadsWithoutARestart()
    {
        var (loader, store) = CreateStack();
        var runtime = new MissionRuntimeService(loader);

        var first = await store.CreateDraftAsync(ContentBundleSchemaRules.MissionRuntimeBundle, "r25-1", ReleasedRuntimePayload, null, "tester");
        await store.TransitionAsync(first, "Approved", "tester", null);
        Assert.True(await store.PublishAsync(first, "tester", null));
        Assert.Equal(41, (await runtime.GetMissionRuntimeAsync(null, CancellationToken.None)).CityStability);

        var second = await store.CreateDraftAsync(ContentBundleSchemaRules.MissionRuntimeBundle, "r25-2", RepublishedRuntimePayload, null, "tester");
        await store.TransitionAsync(second, "Approved", "tester", null);
        Assert.True(await store.PublishAsync(second, "tester", null));

        var reloaded = await runtime.GetMissionRuntimeAsync(null, CancellationToken.None);
        Assert.Equal("mission.01.09", reloaded.MissionId);
        Assert.Equal(77, reloaded.CityStability);
        Assert.Equal(2, reloaded.AvailableUnits.Count);
    }

    [Fact]
    public async Task MissionRuntimeDraft_ThatIsNotReleased_KeepsTheCheckedInFile()
    {
        var (loader, store) = CreateStack();
        var runtime = new MissionRuntimeService(loader);

        var id = await store.CreateDraftAsync(ContentBundleSchemaRules.MissionRuntimeBundle, "r25-draft", ReleasedRuntimePayload, null, "tester");
        await store.TransitionAsync(id, "Approved", "tester", null);

        Assert.Equal(68, (await runtime.GetMissionRuntimeAsync(null, CancellationToken.None)).CityStability);
    }

    [Fact]
    public async Task MissionScript_HotReloadsOnEveryPublish()
    {
        var (loader, store) = CreateStack();
        var runtime = new MissionRuntimeService(loader);

        Assert.Equal(3, (await runtime.GetMissionScriptAsync(null, CancellationToken.None)).Timeline.Count);

        var first = await store.CreateDraftAsync(ContentBundleSchemaRules.MissionScriptBundle, "r25-s1", ReleasedScriptPayload, null, "tester");
        await store.TransitionAsync(first, "Approved", "tester", null);
        Assert.True(await store.PublishAsync(first, "tester", null));

        var released = await runtime.GetMissionScriptAsync(null, CancellationToken.None);
        Assert.Equal("mission.01.07", released.MissionId);
        Assert.Equal(5, released.Timeline.Count);
        Assert.Equal(200, released.Timeline[^1].AtSeconds);

        var second = await store.CreateDraftAsync(ContentBundleSchemaRules.MissionScriptBundle, "r25-s2", RepublishedScriptPayload, null, "tester");
        await store.TransitionAsync(second, "Approved", "tester", null);
        Assert.True(await store.PublishAsync(second, "tester", null));

        var reloaded = await runtime.GetMissionScriptAsync(null, CancellationToken.None);
        Assert.Equal(2, reloaded.Timeline.Count);
        Assert.Equal("mission.abort.gate", reloaded.Timeline[^1].Event);
    }

    [Fact]
    public async Task CheckedInMissionBundles_BaselineIntoTheCmsWithoutErrors()
    {
        var workflow = CreateWorkflow();

        foreach (var entity in new[] { "mission-runtime", "mission-script" })
        {
            var state = await workflow.GetBundleWorkflowAsync(entity);
            Assert.Equal("Released", state.ActiveVersion?.LifecycleState);
            Assert.DoesNotContain(state.Issues, issue => issue.Severity == "Error");
        }

        var runtime = await workflow.GetBundleWorkflowAsync("mission-runtime");
        var script = await workflow.GetBundleWorkflowAsync("mission-script");
        Assert.Contains("mission.01.04", runtime.ActiveVersion!.PayloadJson);
        Assert.Contains("mission.01.04", script.ActiveVersion!.PayloadJson);
    }

    [Fact]
    public async Task MissionRuntimeWorkflow_RejectsBrokenRuntimePayload()
    {
        var workflow = CreateWorkflow();

        const string BrokenRuntimePayload = """
            {"titleKey":"","difficulty":"high","runtimeState":"runtime.active","pressureState":"whatever","cityStability":130,"activeIncidents":[{"id":"inc.a","type":"fire","priority":"critical","node":"west_bridge"},{"id":"inc.a","type":"police","priority":"impossible","node":"mall_block"}],"availableUnits":[{"id":"fire.one","type":"fire_engine","status":"available","etaSeconds":-5,"cooldownSeconds":0}]}
            """;

        var draft = await workflow.CreateBundleDraftAsync("mission-runtime", new AdminContentDraftRequestDto(BrokenRuntimePayload, null, "tester"));
        Assert.NotNull(draft.VersionId);
        Assert.False(draft.Validation.IsValid);
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("missionId", StringComparison.Ordinal));
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("cityStability", StringComparison.Ordinal));
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("Duplicate incident id", StringComparison.Ordinal));
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("Unknown incident priority", StringComparison.Ordinal));
        Assert.Contains(draft.Validation.Issues, issue => issue.Message.Contains("etaSeconds", StringComparison.Ordinal));

        Assert.False(await workflow.TransitionBundleAsync("mission-runtime", draft.VersionId!.Value, "Validation", new(null, "tester")));
        Assert.False(await workflow.PublishBundleAsync("mission-runtime", draft.VersionId.Value, new(null, "tester")));
    }

    [Fact]
    public async Task MissionScriptWorkflow_RejectsUnsortedTimelineAndEmptyTimeline()
    {
        var workflow = CreateWorkflow();

        var unsorted = await workflow.CreateBundleDraftAsync("mission-script", new AdminContentDraftRequestDto(
            """
            {"missionId":"mission.01.04","timeline":[{"atSeconds":60,"event":"a"},{"atSeconds":10,"event":"b"}]}
            """, null, "tester"));
        Assert.NotNull(unsorted.VersionId);
        Assert.False(unsorted.Validation.IsValid);
        Assert.Contains(unsorted.Validation.Issues, issue => issue.Message.Contains("ascending", StringComparison.Ordinal));

        var empty = await workflow.CreateBundleDraftAsync("mission-script", new AdminContentDraftRequestDto(
            """
            {"missionId":"mission.01.04","timeline":[]}
            """, null, "tester"));
        Assert.NotNull(empty.VersionId);
        Assert.False(empty.Validation.IsValid);
        Assert.Contains(empty.Validation.Issues, issue => issue.Message.Contains("At least one timeline entry", StringComparison.Ordinal));
    }

    private static (JsonContentBundleLoader Loader, InMemoryAdminContentWorkflowStore Store) CreateStack()
    {
        var store = new InMemoryAdminContentWorkflowStore();
        var root = Path.Combine(Path.GetTempPath(), "alarm112-missionruntime-" + Guid.NewGuid().ToString("N"));
        var content = Path.Combine(root, "content");
        Directory.CreateDirectory(content);
        File.WriteAllText(Path.Combine(content, "full-mission-runtime.v1.json"), FileRuntimePayload);
        File.WriteAllText(Path.Combine(content, "mission-script.01.full.json"), FileScriptPayload);
        return (new JsonContentBundleLoader(root, store), store);
    }

    private static AdminContentWorkflowService CreateWorkflow()
    {
        var root = FindSolutionRoot() ?? throw new InvalidOperationException("Solution root was not found.");
        var loader = new JsonContentBundleLoader(Path.Combine(root, "data"));
        var store = new InMemoryAdminContentWorkflowStore();
        return new AdminContentWorkflowService(loader, store, new AdminScenarioCatalogService(loader, store));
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
