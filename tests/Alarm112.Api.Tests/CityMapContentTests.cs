using System.Net;
using System.Text.Json;
using Alarm112.Application.Services;
using Alarm112.Contracts;

namespace Alarm112.Api.Tests;

// Geometria mapy ma jedno zrodlo: data/content/city-map.v1.json.
// Test pilnuje, ze endpoint oraz fallback w kodzie sa jego lustrem.
public sealed class CityMapContentTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CityMapEndpoint_ServesGeometryFromContentBundle()
    {
        var response = await _client.GetAsync("/api/city-map");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var api = payload.RootElement;
        using var file = JsonDocument.Parse(ContentJson);
        var content = file.RootElement;

        Assert.Equal(content.GetProperty("cityId").GetString(), api.GetProperty("cityId").GetString());
        Assert.Equal(content.GetProperty("presetId").GetString(), api.GetProperty("presetId").GetString());
        Assert.Equal(
            content.GetProperty("nodes").GetArrayLength(),
            api.GetProperty("nodes").GetArrayLength());
        AssertWireNodesMatchFile(api.GetProperty("nodes"), content.GetProperty("nodes"));
        AssertWireConnectionsMatchFile(api.GetProperty("connections"), content.GetProperty("connections"));
    }

    [Fact]
    public async Task CityMapServiceWithoutLoader_MirrorsContentBundle()
    {
        var map = await new CityMapService().GetCityMapAsync(CancellationToken.None);

        using var file = JsonDocument.Parse(ContentJson);
        var content = file.RootElement;
        Assert.Equal(content.GetProperty("cityId").GetString(), map.CityId);
        Assert.Equal(content.GetProperty("presetId").GetString(), map.PresetId);
        Assert.Equal(content.GetProperty("nodes").GetArrayLength(), map.Nodes.Count);
        Assert.Equal(content.GetProperty("connections").GetArrayLength(), map.Connections.Count);
        AssertTypedNodesMatchFile(map.Nodes, content.GetProperty("nodes"));
        AssertTypedConnectionsMatchFile(map.Connections, content.GetProperty("connections"));
    }

    private static void AssertWireNodesMatchFile(JsonElement actual, JsonElement expected)
    {
        var wire = actual.EnumerateArray().ToList();
        foreach (var node in expected.EnumerateArray())
        {
            var nodeId = node.GetProperty("nodeId").GetString();
            var match = wire.Single(entry => entry.GetProperty("nodeId").GetString() == nodeId);
            Assert.Equal(node.GetProperty("typeId").GetString(), match.GetProperty("typeId").GetString());
            Assert.Equal(node.GetProperty("x").GetDouble(), match.GetProperty("x").GetDouble(), 6);
            Assert.Equal(node.GetProperty("y").GetDouble(), match.GetProperty("y").GetDouble(), 6);
        }
    }

    private static void AssertWireConnectionsMatchFile(JsonElement actual, JsonElement expected)
    {
        Assert.Equal(EndpointsOf(expected), EndpointsOf(actual));
    }

    private static void AssertTypedNodesMatchFile(IReadOnlyCollection<CityNodeDto> actual, JsonElement expected)
    {
        foreach (var node in expected.EnumerateArray())
        {
            var nodeId = node.GetProperty("nodeId").GetString();
            var match = actual.Single(entry => entry.NodeId == nodeId);
            Assert.Equal(node.GetProperty("typeId").GetString(), match.TypeId);
            Assert.Equal(node.GetProperty("x").GetDouble(), match.X, 6);
            Assert.Equal(node.GetProperty("y").GetDouble(), match.Y, 6);
        }
    }

    private static void AssertTypedConnectionsMatchFile(
        IReadOnlyCollection<CityConnectionDto> actual,
        JsonElement expected)
    {
        var typed = actual
            .Select(entry => (From: entry.FromNodeId, To: entry.ToNodeId))
            .ToList();
        Assert.Equal(EndpointsOf(expected), typed);
    }

    private static List<(string From, string To)> EndpointsOf(JsonElement connections)
        => connections.EnumerateArray()
            .Select(entry => (
                From: entry.GetProperty("fromNodeId").GetString() ?? string.Empty,
                To: entry.GetProperty("toNodeId").GetString() ?? string.Empty))
            .ToList();

    private static string ContentJson => _contentJson ??= ReadContentJson();

    private static string? _contentJson;

    private static string ReadContentJson()
    {
        var path = Path.Combine(FindSolutionRoot(), "data", "content", "city-map.v1.json");
        return File.ReadAllText(path);
    }

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Alarm112.sln")))
                return dir.FullName;
            dir = dir.Parent!;
        }

        return AppContext.BaseDirectory;
    }
}

