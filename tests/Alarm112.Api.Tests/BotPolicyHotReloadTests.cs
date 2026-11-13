using Alarm112.Application.Services;
using Alarm112.Infrastructure.Persistence;
using Xunit;

namespace Alarm112.Api.Tests;

/// <summary>
/// R2.4: the runtime reads bot policy from the CMS Released payload when one exists, so an
/// admin publish hot-reloads the bot risk/cooldown config without a restart. The checked-in
/// file stays the fallback, and the hard-coded role bundle is intentionally never hot-loaded.
/// </summary>
public sealed class BotPolicyHotReloadTests
{
    private const string FileProfilesPayload = """
        {"profiles":[{"id":"bot-conservative","style":"conservative","cooldownMs":2500,"riskTolerance":0.25},{"id":"bot-balanced","style":"balanced","cooldownMs":1800,"riskTolerance":0.5},{"id":"bot-aggressive","style":"aggressive","cooldownMs":1100,"riskTolerance":0.8}]}
        """;

    private const string ReleasedProfilesPayload = """
        {"profiles":[{"id":"bot-conservative","style":"conservative","cooldownMs":4000,"riskTolerance":0.1},{"id":"bot-balanced","style":"balanced","cooldownMs":3000,"riskTolerance":0.2}]}
        """;

    private const string RepublishedProfilesPayload = """
        {"profiles":[{"id":"bot-conservative","style":"conservative","cooldownMs":5000,"riskTolerance":0.05},{"id":"bot-balanced","style":"balanced","cooldownMs":4500,"riskTolerance":0.15},{"id":"bot-aggressive","style":"aggressive","cooldownMs":2000,"riskTolerance":0.3}]}
        """;

    private const string FileRolesPayload = """
        {"roles":[{"id":"operator"},{"id":"dispatcher"},{"id":"medyk"}]}
        """;

    private const string ReleasedRolesPayload = """
        {"roles":[{"id":"operator"},{"id":"dispatcher"},{"id":"medyk"},{"id":"gas"}]}
        """;

    [Fact]
    public async Task ReleasedBotPolicy_WinsOverCheckedInFile()
    {
        var (loader, store) = CreateStack(FileProfilesPayload);

        var fromFile = await loader.LoadConfigAsync<ProfilesFile>("bot_profiles.json");
        Assert.Equal(3, fromFile.Profiles.Length);
        Assert.Equal(0.8, fromFile.Profiles.Single(profile => profile.Id == "bot-aggressive").RiskTolerance);

        var id = await store.CreateDraftAsync(ContentBundleSchemaRules.BotProfileBundle, "r24-1", ReleasedProfilesPayload, null, "tester");
        Assert.True(await store.TransitionAsync(id, "Approved", "tester", null));
        Assert.True(await store.PublishAsync(id, "tester", null));

        var fromRelease = await loader.LoadConfigAsync<ProfilesFile>("bot_profiles.json");
        Assert.Equal(2, fromRelease.Profiles.Length);
        Assert.Equal(0.1, fromRelease.Profiles.Single(profile => profile.Id == "bot-conservative").RiskTolerance);
    }

    [Fact]
    public async Task Republish_HotReloadsToTheNewReleasedVersion()
    {
        var (loader, store) = CreateStack(FileProfilesPayload);

        var first = await store.CreateDraftAsync(ContentBundleSchemaRules.BotProfileBundle, "r24-1", ReleasedProfilesPayload, null, "tester");
        Assert.True(await store.TransitionAsync(first, "Approved", "tester", null));
        Assert.True(await store.PublishAsync(first, "tester", null));
        Assert.Equal(2, (await loader.LoadConfigAsync<ProfilesFile>("bot_profiles.json")).Profiles.Length);

        var second = await store.CreateDraftAsync(ContentBundleSchemaRules.BotProfileBundle, "r24-2", RepublishedProfilesPayload, null, "tester");
        Assert.True(await store.TransitionAsync(second, "Approved", "tester", null));
        Assert.True(await store.PublishAsync(second, "tester", null));

        var reloaded = await loader.LoadConfigAsync<ProfilesFile>("bot_profiles.json");
        Assert.Equal(3, reloaded.Profiles.Length);
        Assert.Equal(0.05, reloaded.Profiles.Single(profile => profile.Id == "bot-conservative").RiskTolerance);
    }

    [Fact]
    public async Task NoReleasedVersion_UsesTheCheckedInFile()
    {
        var (loader, store) = CreateStack(FileProfilesPayload);

        var id = await store.CreateDraftAsync(ContentBundleSchemaRules.BotProfileBundle, "r24-draft", ReleasedProfilesPayload, null, "tester");
        await store.TransitionAsync(id, "Approved", "tester", null);

        var fromFile = await loader.LoadConfigAsync<ProfilesFile>("bot_profiles.json");
        Assert.Equal(3, fromFile.Profiles.Length);
        Assert.Equal(0.5, fromFile.Profiles.Single(profile => profile.Id == "bot-balanced").RiskTolerance);
    }

    [Fact]
    public async Task RoleBundle_IsNeverHotReloadedFromTheCms()
    {
        var root = NewTempRoot(out var store);
        Directory.CreateDirectory(Path.Combine(root, "config"));
        File.WriteAllText(Path.Combine(root, "config", "roles.json"), FileRolesPayload);
        var loader = new JsonContentBundleLoader(root, store);

        var id = await store.CreateDraftAsync(ContentBundleSchemaRules.RoleBundle, "r24-role", ReleasedRolesPayload, null, "tester");
        Assert.True(await store.TransitionAsync(id, "Approved", "tester", null));
        Assert.True(await store.PublishAsync(id, "tester", null));

        var roles = await loader.LoadConfigAsync<RolesFile>("roles.json");
        Assert.Equal(3, roles.Roles.Length);
    }

    private static (JsonContentBundleLoader Loader, InMemoryAdminContentWorkflowStore Store) CreateStack(string fileProfilesPayload)
    {
        var root = NewTempRoot(out var store);
        Directory.CreateDirectory(Path.Combine(root, "config"));
        File.WriteAllText(Path.Combine(root, "config", "bot_profiles.json"), fileProfilesPayload);
        return (new JsonContentBundleLoader(root, store), store);
    }

    private static string NewTempRoot(out InMemoryAdminContentWorkflowStore store)
    {
        store = new InMemoryAdminContentWorkflowStore();
        var root = Path.Combine(Path.GetTempPath(), "alarm112-botpolicy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private sealed record ProfilesRow(string Id, string Style, int CooldownMs, double RiskTolerance);

    private sealed record ProfilesFile(ProfilesRow[] Profiles);

    private sealed record RoleRow(string Id);

    private sealed record RolesFile(RoleRow[] Roles);
}