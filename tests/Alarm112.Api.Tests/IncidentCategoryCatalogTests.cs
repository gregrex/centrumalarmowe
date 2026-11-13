using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;

namespace Alarm112.Api.Tests;

/// <summary>
/// Katalog slownika kategorii (R2.15): plik data/config/incident_categories.json zasilaja HUD operatora,
/// ale brak, blad odczytu albo uszkodzony plik nie moze zepsuc panelu (AGENTS.md punkt 5).
/// Zrodlo: docs/implementation/67_OPERATOR_INTAKE_CATEGORY_FILTERS.md, wzor fail-safe dla progow SLA.
/// </summary>
public sealed class IncidentCategoryCatalogTests
{
    [Fact]
    public async Task GetRulesAsync_WithoutALoaderUsesTheMvpDictionary()
    {
        var rules = await new IncidentCategoryCatalog(null).GetRulesAsync(default);
        var defaults = IncidentCategoryPolicy.Default();

        Assert.Equal(defaults.Entries.Select(entry => entry.Key), rules.Entries.Select(entry => entry.Key));
        Assert.Single(rules.Entries, entry => entry.IsDefault);
    }

    [Fact]
    public async Task GetRulesAsync_NullTableFromTheLoaderUsesTheMvpDictionary()
    {
        var rules = await new IncidentCategoryCatalog(new StubContentBundleLoader()).GetRulesAsync(default);
        var defaults = IncidentCategoryPolicy.Default();

        Assert.Equal(defaults.Entries.Select(entry => entry.Label), rules.Entries.Select(entry => entry.Label));
    }

    [Fact]
    public async Task GetRulesAsync_ReadsTheCheckedInConfigFile()
    {
        var rules = await new IncidentCategoryCatalog(RealLoader()).GetRulesAsync(default);
        var defaults = IncidentCategoryPolicy.Default();

        Assert.Equal(IncidentCategoryRules.MaxEntries, rules.Entries.Count);
        Assert.Equal(defaults.Entries.Select(entry => entry.Key), rules.Entries.Select(entry => entry.Key));
        Assert.Equal(defaults.Entries.Select(entry => entry.Label), rules.Entries.Select(entry => entry.Label));
        Assert.Equal("Other", rules.Entries.First(entry => entry.IsDefault).Key);
    }

    [Fact]
    public async Task GetRulesAsync_MissingConfigFileFallsBackToTheMvpDictionary()
    {
        var directory = CreateTempConfigDirectory("{}");
        try
        {
            var loader = new JsonContentBundleLoader(directory);
            var rules = await new IncidentCategoryCatalog(loader).GetRulesAsync(default);

            Assert.Equal(IncidentCategoryPolicy.Default().Entries.Select(entry => entry.Key), rules.Entries.Select(entry => entry.Key));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetRulesAsync_MalformedConfigFileFallsBackToTheMvpDictionary()
    {
        var directory = CreateTempConfigDirectory(@"{ ""categories"": [ ");
        try
        {
            var rules = await new IncidentCategoryCatalog(new JsonContentBundleLoader(directory)).GetRulesAsync(default);
            var defaults = IncidentCategoryPolicy.Default();

            Assert.Equal(defaults.Entries.Select(entry => entry.Key), rules.Entries.Select(entry => entry.Key));
            Assert.Equal(IncidentCategoryRules.FallbackLabel, rules.Entries[defaults.Entries.Count - 1].Label);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetRulesAsync_NormalisesADuplicatedAndOverlongLiveopsTable()
    {
        const string Table = @"{  ""categories"": [    { ""id"": ""category.fire"", ""key"": ""Fire"", ""label"": ""POZAR"", ""orderIndex"": 20, ""isDefault"": false },    { ""id"": ""category.fire-alias"", ""key"": ""fire"", ""label"": ""OGIEN"", ""orderIndex"": 30, ""isDefault"": false },    { ""id"": ""category.blank"", ""key"": ""   "", ""label"": ""BRAK KLUCZA"", ""orderIndex"": 40, ""isDefault"": false },    { ""id"": ""category.crisis"", ""key"": ""Crisis"", ""label"": ""zdarzenie masowe w miescie"", ""orderIndex"": 10, ""isDefault"": false }  ]}";
        var directory = CreateTempConfigDirectory(Table);
        try
        {
            var rules = await new IncidentCategoryCatalog(new JsonContentBundleLoader(directory)).GetRulesAsync(default);

            Assert.Equal(new[] { "Crisis", "Fire" }, rules.Entries.Select(entry => entry.Key));
            Assert.Equal(new[] { "ZDARZENIE MASO", "POZAR" }, rules.Entries.Select(entry => entry.Label));
            Assert.Equal("Fire", rules.Entries.First(entry => entry.IsDefault).Key);
            Assert.Equal("Fire", rules.Resolve("nieznana kategoria").Key);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetRulesAsync_CachesTheDictionaryForTheWholeProcessLifetime()
    {
        var loader = new CountingConfigLoader();
        var catalog = new IncidentCategoryCatalog(loader);

        var first = await catalog.GetRulesAsync(default);
        var second = await catalog.GetRulesAsync(default);
        var third = await catalog.GetRulesAsync(default);

        Assert.Equal(1, loader.ConfigCalls);
        Assert.Equal(first.Entries.Select(entry => entry.Key), second.Entries.Select(entry => entry.Key));
        Assert.Same(first, third);
    }

    [Fact]
    public async Task GetRulesAsync_AbsorbsEveryLoaderFailureShape()
    {
        foreach (var failure in new Exception[]
        {
            new System.Text.Json.JsonException("broken json"),
            new IOException("disk unreadable"),
            new InvalidOperationException("released bundle is invalid"),
        })
        {
            var rules = await new IncidentCategoryCatalog(new ThrowingConfigLoader(failure)).GetRulesAsync(default);

            Assert.Equal(IncidentCategoryPolicy.Default().Entries.Select(entry => entry.Key), rules.Entries.Select(entry => entry.Key));
        }
    }

    private static JsonContentBundleLoader RealLoader()
    {
        var root = FindSolutionRoot();
        Assert.NotNull(root);
        return new JsonContentBundleLoader(Path.Combine(root!, "data"));
    }

    private static string CreateTempConfigDirectory(string json)
    {
        var root = Path.Combine(Path.GetTempPath(), "alarm112-categories-" + Guid.NewGuid().ToString("N"));
        var config = Path.Combine(root, "config");
        Directory.CreateDirectory(config);
        File.WriteAllText(Path.Combine(config, "incident_categories.json"), json);
        return root;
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

    private sealed class CountingConfigLoader : IContentBundleLoader
    {
        public int ConfigCalls { get; private set; }

        public string DataRoot => AppContext.BaseDirectory;

        public Task<T> LoadContentAsync<T>(string fileName, CancellationToken cancellationToken = default)
            => Task.FromResult(default(T)!);

        public Task<T> LoadConfigAsync<T>(string fileName, CancellationToken cancellationToken = default)
        {
            ConfigCalls++;
            return Task.FromResult(default(T)!);
        }

        public Task<T> LoadReferenceAsync<T>(string fileName, CancellationToken cancellationToken = default)
            => Task.FromResult(default(T)!);
    }

    private sealed class ThrowingConfigLoader(Exception failure) : IContentBundleLoader
    {
        public string DataRoot => AppContext.BaseDirectory;

        public Task<T> LoadContentAsync<T>(string fileName, CancellationToken cancellationToken = default)
            => Task.FromResult(default(T)!);

        public Task<T> LoadConfigAsync<T>(string fileName, CancellationToken cancellationToken = default)
            => throw failure;

        public Task<T> LoadReferenceAsync<T>(string fileName, CancellationToken cancellationToken = default)
            => Task.FromResult(default(T)!);
    }
}
