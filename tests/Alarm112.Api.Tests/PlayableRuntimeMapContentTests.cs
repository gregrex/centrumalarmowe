using System.Net;
using System.Text.Json;

namespace Alarm112.Api.Tests;

// data/content/playable-runtime-map.v1.json to tresciowe lustro scenariusza demo.
// Kazde id strefy musi istniec jako wezel w data/content/city-map.v1.json, bo klient
// odrzuca encje bez geometrii (client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs).
// Drugi fakt spinania plik z drutem, wiec CMS (R2) nie opublikuje payloadu bez mapy.
public sealed class PlayableRuntimeMapContentTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private static readonly string[] PriorityRank = { "low", "medium", "high", "critical" };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public void RuntimeMapContent_EveryZoneResolvesInCityMapGeometry()
    {
        using var map = ParseContent("city-map.v1.json");
        using var runtime = ParseContent("playable-runtime-map.v1.json");

        var geometry = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in map.RootElement.GetProperty("nodes").EnumerateArray())
        {
            geometry[node.GetProperty("nodeId").GetString()!] = node.GetProperty("typeId").GetString() ?? string.Empty;
        }

        Assert.NotEmpty(geometry);

        var declared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var zone in runtime.RootElement.GetProperty("zones").EnumerateArray())
        {
            var zoneId = zone.GetProperty("id").GetString()!;
            Assert.True(geometry.TryGetValue(zoneId, out var typeId), $"Strefa {zoneId} nie ma wezla w data/content/city-map.v1.json");
            Assert.Equal(typeId, zone.GetProperty("type").GetString());
            Assert.True(declared.Add(zoneId), $"Dublik strefy {zoneId} w data/content/playable-runtime-map.v1.json");
        }

        foreach (var incident in runtime.RootElement.GetProperty("incidents").EnumerateArray())
        {
            Assert.Contains(incident.GetProperty("zoneId").GetString() ?? string.Empty, declared);
        }
    }

    [Fact]
    public async Task RuntimeMapContent_MirrorsRuntimeDemoPayload()
    {
        using var runtime = ParseContent("playable-runtime-map.v1.json");
        using var wire = JsonDocument.Parse(await _client.GetStringAsync("/api/playable-runtime-map/demo"));

        Assert.Equal(
            runtime.RootElement.GetProperty("missionId").GetString(),
            wire.RootElement.GetProperty("missionId").GetString());

        var fileIncidents = ToList(runtime.RootElement.GetProperty("incidents"));
        var wireIncidents = ToList(wire.RootElement.GetProperty("incidents"));
        Assert.Equal(fileIncidents.Count, wireIncidents.Count);

        for (var index = 0; index < fileIncidents.Count; index++)
        {
            var file = fileIncidents[index];
            var api = wireIncidents[index];
            Assert.Equal(file.GetProperty("id").GetString(), api.GetProperty("incidentId").GetString());
            Assert.Equal(file.GetProperty("zoneId").GetString(), api.GetProperty("nodeId").GetString());
            Assert.Equal(file.GetProperty("type").GetString(), api.GetProperty("incidentTypeId").GetString());
            Assert.Equal(file.GetProperty("priority").GetString(), api.GetProperty("severity").GetString());
        }

        Assert.Equal(
            fileIncidents[0].GetProperty("zoneId").GetString(),
            wire.RootElement.GetProperty("currentZoneId").GetString());
    }

    [Fact]
    public void RuntimeMapContent_ZoneRiskMatchesHighestIncidentPriorityInZone()
    {
        using var runtime = ParseContent("playable-runtime-map.v1.json");

        var highest = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var incident in runtime.RootElement.GetProperty("incidents").EnumerateArray())
        {
            var zoneId = incident.GetProperty("zoneId").GetString()!;
            var priority = incident.GetProperty("priority").GetString();
            var rank = Array.IndexOf(PriorityRank, priority);
            Assert.True(rank >= 0, $"Nieznana priorytet incydentu: {priority}");
            highest[zoneId] = Math.Max(highest.TryGetValue(zoneId, out var known) ? known : 0, rank);
        }

        var idleRank = Array.IndexOf(PriorityRank, "medium");
        foreach (var zone in runtime.RootElement.GetProperty("zones").EnumerateArray())
        {
            var zoneId = zone.GetProperty("id").GetString()!;
            var expected = PriorityRank[highest.TryGetValue(zoneId, out var rank) ? rank : idleRank];
            Assert.Equal(expected, zone.GetProperty("risk").GetString());
        }
    }

    private static List<JsonElement> ToList(JsonElement array)
    {
        var items = new List<JsonElement>();
        foreach (var item in array.EnumerateArray())
            items.Add(item.Clone());
        return items;
    }

    private static JsonDocument ParseContent(string fileName)
    {
        var path = Path.Combine(FindSolutionRoot(), "data", "content", fileName);
        Assert.True(File.Exists(path), $"Brak pliku content: {path}");
        return JsonDocument.Parse(File.ReadAllText(path));
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Alarm112.sln")))
                return directory.FullName;
            directory = directory.Parent!;
        }

        return AppContext.BaseDirectory;
    }
}
