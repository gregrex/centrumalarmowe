using System.Net;
using System.Text.Json;
using Alarm112.Application.Services;

namespace Alarm112.Api.Tests;

// Runtime map nie ma wlasnej geometrii: kazdy wezel encji musi istniec w /api/city-map,
// ktorego zrodlem jest data/content/city-map.v1.json (v66). Test pilnuje tej spojnoci.
public sealed class PlayableRuntimeMapCoherenceTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task RuntimeMapDemo_AnchorsEveryEntityToCityMapGeometry()
    {
        var mapIds = await CityMapNodeIdsAsync();
        Assert.NotEmpty(mapIds);

        using var runtime = JsonDocument.Parse(await _client.GetStringAsync("/api/playable-runtime-map/demo"));
        var payload = runtime.RootElement;

        AssertContains(payload.GetProperty("currentZoneId"), mapIds);
        foreach (var incident in payload.GetProperty("incidents").EnumerateArray())
        {
            AssertContains(incident.GetProperty("nodeId"), mapIds);
        }

        foreach (var unit in payload.GetProperty("units").EnumerateArray())
        {
            AssertContains(unit.GetProperty("currentNodeId"), mapIds);
        }

        foreach (var route in payload.GetProperty("routes").EnumerateArray())
        {
            AssertContains(route.GetProperty("fromNodeId"), mapIds);
            AssertContains(route.GetProperty("toNodeId"), mapIds);
        }

        // Demo ma byc spojnoscia trojek incydent - jednostka - trasa, nie lista samotnych encji.
        Assert.Equal(3, payload.GetProperty("incidents").GetArrayLength());
        Assert.Equal(3, payload.GetProperty("units").GetArrayLength());
        Assert.Equal(3, payload.GetProperty("routes").GetArrayLength());
    }

    [Fact]
    public async Task RuntimeMapServiceWithoutCityMap_EmitsNoInventedNodes()
    {
        var payload = await new PlayableRuntimeService().GetPlayableRuntimeMapAsync(null, CancellationToken.None);

        Assert.Empty(payload.CurrentZoneId);
        Assert.Empty(payload.Incidents);
        Assert.Empty(payload.Units);
        Assert.Empty(payload.Routes);
    }

    private async Task<HashSet<string>> CityMapNodeIdsAsync()
    {
        var response = await _client.GetAsync("/api/city-map");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var map = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in map.RootElement.GetProperty("nodes").EnumerateArray())
        {
            ids.Add(node.GetProperty("nodeId").GetString() ?? string.Empty);
        }

        return ids;
    }

    private static void AssertContains(JsonElement value, HashSet<string> knownNodeIds)
    {
        var nodeId = value.GetString();
        Assert.False(string.IsNullOrWhiteSpace(nodeId));
        Assert.Contains(nodeId, knownNodeIds);
    }
}
