using Alarm112.Application.Services;

namespace Alarm112.Api.Tests;

public sealed class AdminOperationsCatalogTests
{
    [Fact]
    public async Task OperationsCatalog_ReadsAndValidatesCheckedInBundles()
    {
        var root = FindSolutionRoot() ?? throw new InvalidOperationException("Solution root was not found.");
        var service = new AdminOperationsCatalogService(
            new JsonContentBundleLoader(Path.Combine(root, "data")));

        var result = await service.GetAsync();

        Assert.True(result.IsValid);
        Assert.Equal("released", result.LifecycleState);
        Assert.Equal(3, result.IncidentTypes.Count);
        Assert.Equal(5, result.Actions.Count);
        Assert.Equal(4, result.Roles.Count);
        Assert.Equal(3, result.BotProfiles.Count);
        Assert.Equal(12, result.Revision.Length);
        Assert.DoesNotContain(result.Issues, issue => issue.Severity == "Error");
    }

    [Fact]
    public async Task OperationsCatalog_ReportsMissingBundleWithoutThrowing()
    {
        var dataRoot = Path.Combine(Path.GetTempPath(), "alarm112-missing-operations-catalog", Guid.NewGuid().ToString("N"));
        var service = new AdminOperationsCatalogService(new JsonContentBundleLoader(dataRoot));

        var result = await service.GetAsync();

        Assert.False(result.IsValid);
        Assert.Equal("invalid", result.LifecycleState);
        Assert.Contains(result.Issues, issue => issue.Source.EndsWith("incident-type-catalog.v2.json", StringComparison.Ordinal));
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
