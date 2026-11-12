using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

public sealed class CityMapService : ICityMapService
{
    // Geometria mapy (wezl + polaczenia) ma jedno zrodlo: content bundle
    // data/content/city-map.v1.json. Fallback w kodzie to swiadome lustro pliku
    // (MVP gdy content jest niedostepny); CityMapContentTests pilnuje zgodnosci z plikiem.
    private const string CityMapContentFile = "city-map.v1.json";

    private readonly IContentBundleLoader? _contentLoader;
    private CityMapDto? _cachedMap;

    public CityMapService(IContentBundleLoader? contentLoader = null)
    {
        _contentLoader = contentLoader;
    }

    public async Task<CityMapDto> GetCityMapAsync(CancellationToken cancellationToken)
    {
        var cached = _cachedMap;
        if (cached is not null)
            return cached;

        var map = FallbackCityMap();
        if (_contentLoader is not null)
        {
            try
            {
                var content = await _contentLoader.LoadContentAsync<CityMapDocument>(CityMapContentFile, cancellationToken);
                map = ToCityMapDto(content) ?? map;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Text.Json.JsonException)
            {
                // Brak lub uszkodzony content nie moze wylaczyc mapy - zostaje lustro MVP.
            }
        }

        _cachedMap = map;
        return map;
    }

    // Wezly i polaczenia biora wspolrzedne wylacznie z pliku content. Polaczenie
    // wskazujace na nieznany wezel jest odrzucane, wiec mapa nie dostaje drugiego ukladu.
    private static CityMapDto? ToCityMapDto(CityMapDocument? content)
    {
        var nodes = new List<CityNodeDto>();
        foreach (var node in content?.Nodes ?? Array.Empty<CityMapNodeFile>())
        {
            if (node is null || string.IsNullOrWhiteSpace(node.NodeId))
                continue;

            var nodeId = node.NodeId.Trim();
            var labelKey = string.IsNullOrWhiteSpace(node.LabelKey) ? nodeId : node.LabelKey.Trim();
            nodes.Add(new CityNodeDto(nodeId, labelKey, node.TypeId ?? string.Empty, node.X, node.Y));
        }

        if (nodes.Count == 0)
            return null;

        var known = new HashSet<string>(nodes.Select(node => node.NodeId), StringComparer.OrdinalIgnoreCase);
        var connections = new List<CityConnectionDto>();
        foreach (var connection in content?.Connections ?? Array.Empty<CityMapConnectionFile>())
        {
            if (connection is null || string.IsNullOrWhiteSpace(connection.FromNodeId) || string.IsNullOrWhiteSpace(connection.ToNodeId))
                continue;

            var from = connection.FromNodeId.Trim();
            var to = connection.ToNodeId.Trim();
            if (!known.Contains(from) || !known.Contains(to))
                continue;

            var connectionId = string.IsNullOrWhiteSpace(connection.ConnectionId)
                ? "c" + (connections.Count + 1)
                : connection.ConnectionId!.Trim();
            connections.Add(new CityConnectionDto(connectionId, from, to, connection.TypeId ?? "road.primary"));
        }

        return new CityMapDto(
            string.IsNullOrWhiteSpace(content?.CityId) ? "city.nowogrod" : content!.CityId!.Trim(),
            string.IsNullOrWhiteSpace(content?.PresetId) ? "map.v1.quickplay" : content!.PresetId!.Trim(),
            nodes,
            connections);
    }

    // Lustro data/content/city-map.v1.json - uzyte tylko gdy brakuje content bundle.
    private static CityMapDto FallbackCityMap() => new(
        "city.nowogrod",
        "map.v1.quickplay",
        new[]
        {
            new CityNodeDto("zone.central", "zone.central", "district.center", 0.50, 0.36),
            new CityNodeDto("zone.residential.north", "zone.residential.north", "residential.cluster", 0.32, 0.18),
            new CityNodeDto("zone.industrial.east", "zone.industrial.east", "industrial.site", 0.78, 0.42),
            new CityNodeDto("station.medical.1", "station.medical.1", "station.medical", 0.44, 0.52),
            new CityNodeDto("station.fire.1", "station.fire.1", "station.fire", 0.67, 0.56),
            new CityNodeDto("station.police.1", "station.police.1", "station.police", 0.58, 0.22)
        },
        new[]
        {
            new CityConnectionDto("c1", "station.medical.1", "zone.central", "road.primary"),
            new CityConnectionDto("c2", "station.fire.1", "zone.industrial.east", "road.primary"),
            new CityConnectionDto("c3", "station.police.1", "zone.central", "road.secondary"),
            new CityConnectionDto("c4", "zone.central", "zone.residential.north", "road.secondary"),
            new CityConnectionDto("c5", "zone.central", "zone.industrial.east", "road.primary")
        });

    private sealed record CityMapDocument(
        string? CityId,
        string? PresetId,
        IReadOnlyList<CityMapNodeFile>? Nodes,
        IReadOnlyList<CityMapConnectionFile>? Connections);

    private sealed record CityMapNodeFile(string NodeId, string? LabelKey, string? TypeId, double X, double Y);

    private sealed record CityMapConnectionFile(string? ConnectionId, string FromNodeId, string ToNodeId, string? TypeId);


    public Task<IReadOnlyCollection<SessionTimelineItemDto>> GetTimelineAsync(string sessionId, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<SessionTimelineItemDto> items = new[]
        {
            new SessionTimelineItemDto("t1", DateTimeOffset.UtcNow.AddSeconds(-45), "info", "role.operator", "Call classified: chest pain in central district.", false),
            new SessionTimelineItemDto("t2", DateTimeOffset.UtcNow.AddSeconds(-30), "warning", "role.dispatcher", "Ambulance AMB-01 dispatched.", false),
            new SessionTimelineItemDto("t3", DateTimeOffset.UtcNow.AddSeconds(-10), "critical", "role.coordinator", "Secondary response delayed. Pressure increased.", true)
        };

        return Task.FromResult(items);
    }

    public Task<DispatchResultDto> DispatchAsync(string sessionId, DispatchCommandDto command, CancellationToken cancellationToken)
    {
        var accepted = !string.IsNullOrWhiteSpace(command.UnitId) && !string.IsNullOrWhiteSpace(command.IncidentId);
        var resultCode = accepted ? "dispatch.accepted" : "dispatch.rejected";
        var eta = accepted ? 180 : 0;
        var pressureDelta = accepted ? -2 : 3;
        var warningCode = accepted ? string.Empty : "dispatch.invalid";
        var timeline = new SessionTimelineItemDto(
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.UtcNow,
            accepted ? "info" : "warning",
            command.ActorRole,
            accepted
                ? $"Dispatch sent: {command.UnitId} -> {command.IncidentId} via {command.ActionId}."
                : $"Dispatch rejected: {command.UnitId} / {command.IncidentId}.",
            command.IsBot);

        return Task.FromResult(new DispatchResultDto(
            accepted,
            resultCode,
            eta,
            pressureDelta,
            warningCode,
            timeline));
    }
}
