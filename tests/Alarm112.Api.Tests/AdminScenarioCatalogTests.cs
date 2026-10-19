using Alarm112.Application.Services;

namespace Alarm112.Api.Tests;

public sealed class AdminScenarioCatalogTests
{
    [Fact]
    public async Task ScenarioCatalog_ReadsAndValidatesCheckedInBundle()
    {
        var dataRoot = FindSolutionRoot() is { } root
            ? Path.Combine(root, "data")
            : throw new InvalidOperationException("Solution root was not found.");
        var service = new AdminScenarioCatalogService(new JsonContentBundleLoader(dataRoot));

        var result = await service.GetAsync(default);

        Assert.True(result.IsValid);
        Assert.Equal("released", result.LifecycleState);
        Assert.Equal(5, result.Chapters.Count);
        Assert.Equal(10, result.Chapters.Sum(chapter => chapter.Missions.Count));
        Assert.Equal(12, result.Revision.Length);
        Assert.DoesNotContain(result.Issues, issue => issue.Severity == "Error");
    }

    [Fact]
    public async Task ScenarioCatalog_ReportsMissingBundleWithoutThrowing()
    {
        var dataRoot = Path.Combine(Path.GetTempPath(), "alarm112-missing-scenario-catalog", Guid.NewGuid().ToString("N"));
        var service = new AdminScenarioCatalogService(new JsonContentBundleLoader(dataRoot));

        var result = await service.GetAsync(default);

        Assert.False(result.IsValid);
        Assert.Equal("invalid", result.LifecycleState);
        Assert.Contains(result.Issues, issue => issue.Source.EndsWith("scenarios.catalog.json", StringComparison.Ordinal));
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
