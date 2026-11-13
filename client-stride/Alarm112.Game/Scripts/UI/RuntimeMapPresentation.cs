// Prezentacja mapy runtime (docs/ui/22, docs/art/23). Wspolrzedne markerow ida wylacznie
// z geometrii mapy (CityMapDto = data/content/city-map.v1.json, v66), encje z drutu
// (PlayableRuntimeMapDto = GET /api/v1/playable-runtime-map/demo). Encja bez wezla w mapie
// odpada do UnresolvedEntityIds - render nigdy nie wymysla pozycji.
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Piny na mapie: X/Y w Normalizacja 0..1 prosto z wezla mapy.</summary>
public sealed record MapMarkerView(
    string MarkerKind,
    string EntityId,
    string Label,
    string StateLabel,
    string NodeId,
    double X,
    double Y,
    bool IsCritical);

/// <summary>Trasa na luku mapy; oba konce musza istniec w geometrii.</summary>
public sealed record MapRouteView(
    string SegmentId,
    string StyleLabel,
    string FromNodeId,
    string ToNodeId,
    double FromX,
    double FromY,
    double ToX,
    double ToY,
    bool IsCritical,
    int TrafficLevel);

/// <summary>
/// Sklada geometrie mapy z encjami drutu w jeden widok HUD. Kolejnosc docierania zrodel
/// nie ma znaczenia: kazdy set przebudowuje widok, więc reconnect nie gubi markerow.
/// </summary>
public sealed class RuntimeMapPresentation
{
    public const string MarkerIncident = "incident";
    public const string MarkerUnit = "unit";

    private readonly Dictionary<string, CityNodeDto> _nodes = new(StringComparer.Ordinal);
    private readonly List<MapMarkerView> _markers = new();
    private readonly List<MapRouteView> _routes = new();
    private readonly List<string> _unresolved = new();
    private PlayableRuntimeMapDto? _runtime;

    public IReadOnlyList<MapMarkerView> Markers => _markers;

    public IReadOnlyList<MapRouteView> Routes => _routes;

    /// <summary>Id encji odrzuconych przez brak wezla w mapie; widoczne w HUD i telemetrii.</summary>
    public IReadOnlyList<string> UnresolvedEntityIds => _unresolved;

    public bool HasGeometry => _nodes.Count > 0;

    public bool HasRuntime => _runtime is not null;

    public string CurrentZoneId => _runtime?.CurrentZoneId ?? string.Empty;

    public bool CurrentZoneIsResolved => _runtime is not null && _nodes.ContainsKey(_runtime.CurrentZoneId);

    /// <summary>Geometria mapy = jedyne zrodlo wspolrzednych.</summary>
    public void SetGeometry(CityMapDto? map)
    {
        _nodes.Clear();
        foreach (var node in map?.Nodes ?? Array.Empty<CityNodeDto>())
        {
            if (node is not null && !string.IsNullOrWhiteSpace(node.NodeId))
                _nodes[node.NodeId] = node;
        }

        Rebuild();
    }

    /// <summary>Encje z drutu; null czysci encje, ale geometrie zostawia.</summary>
    public void SetRuntime(PlayableRuntimeMapDto? runtime)
    {
        _runtime = runtime;
        Rebuild();
    }

    /// <summary>True gdy wezel jest w mapie; wspolrzedne 0..1 ida z pliku content.</summary>
    public bool TryGetNode(string? nodeId, out double x, out double y)
    {
        x = 0d;
        y = 0d;
        if (string.IsNullOrWhiteSpace(nodeId) || !_nodes.TryGetValue(nodeId, out var node))
            return false;

        x = node.X;
        y = node.Y;
        return true;
    }

    /// <summary>Projekcja wezla 0..1 na prostokat panelu mapy w pikselach widoku.</summary>
    public bool TryProject(string? nodeId, float panelX, float panelY, float panelWidth, float panelHeight,
        out float x, out float y)
    {
        x = 0f;
        y = 0f;
        if (!TryGetNode(nodeId, out var nodeX, out var nodeY))
            return false;

        x = panelX + (float)nodeX * panelWidth;
        y = panelY + (float)nodeY * panelHeight;
        return true;
    }

    public static string IncidentLabel(string? incidentType) => NormalizeKey(incidentType) switch
    {
        "medical" => "MEDYCZNE",
        "fire" => "POZAR",
        "police" => "POLICYJNE",
        "rescue" => "RATOWNICZE",
        "hazmat" => "HAZMAT",
        "traffic" => "DROGOWE",
        "gas" => "GAZOWE",
        _ => FallbackLabel(incidentType, "ZGLOSZENIE"),
    };

    /// <summary>Incident severity z drutu: tylko "critical" podswietla pin (brak progow w renderze).</summary>
    public static bool SeverityIsCritical(string? severity) => NormalizeKey(severity) == "critical";

    public static string SeverityLabel(string? severity) => NormalizeKey(severity) switch
    {
        "critical" => "KRYTYCZNE",
        "high" => "WYSOKIE",
        "medium" => "SREDNIE",
        "low" => "NISKIE",
        _ => FallbackLabel(severity, "PRIORYTET"),
    };

    public static string IncidentStatusLabel(string? status) => NormalizeKey(status) switch
    {
        "queued" => "W KOLEJCE",
        "assigned" => "PRZYDZIELONA",
        "dispatched" => "PRZYDZIELONA",
        "en_route" => "W DRODZE",
        "on_scene" => "NA MIEJSCU",
        "resolved" => "ZAKONCZONE",
        _ => FallbackLabel(status, "STATUS"),
    };

    public static string UnitStatusLabel(string? status) => NormalizeKey(status) switch
    {
        "available" => "DOSTEPNA",
        "busy" => "W AKCJI",
        "en_route" => "W DRODZE",
        "on_scene" => "NA MIEJSCU",
        "offline" => "NIEDOSTEPNA",
        "cooldown" => "ODDECINKOWANA",
        _ => FallbackLabel(status, "STATUS"),
    };

    public static string RouteStyleLabel(string? style) => NormalizeKey(style) switch
    {
        "clear" => "PRZEJEZDNA",
        "delayed" => "OPONIONA",
        "blocked" => "ZABLOKOWANA",
        "reroute" => "OBJAZD",
        _ => FallbackLabel(style, "TRASA"),
    };

    private void Rebuild()
    {
        _markers.Clear();
        _routes.Clear();
        _unresolved.Clear();
        if (_runtime is null)
            return;

        foreach (var incident in _runtime.Incidents)
        {
            if (incident is null)
                continue;

            if (!TryGetNode(incident.NodeId, out var x, out var y))
            {
                TrackUnresolved(incident.IncidentId);
                continue;
            }

            var critical = SeverityIsCritical(incident.Severity);
            _markers.Add(new MapMarkerView(
                MarkerIncident,
                incident.IncidentId,
                IncidentLabel(incident.IncidentTypeId),
                IncidentStatusLabel(incident.Status) + " \u2022 " + SeverityLabel(incident.Severity),
                incident.NodeId,
                x,
                y,
                critical));
        }

        foreach (var unit in _runtime.Units)
        {
            if (unit is null)
                continue;

            if (!TryGetNode(unit.CurrentNodeId, out var x, out var y))
            {
                TrackUnresolved(unit.UnitId);
                continue;
            }

            var state = UnitStatusLabel(unit.Status);
            _markers.Add(new MapMarkerView(
                MarkerUnit,
                unit.UnitId,
                string.IsNullOrWhiteSpace(unit.CallSign) ? unit.UnitId : unit.CallSign.Trim(),
                unit.IsBotBackfilled ? state + " \u2022 AI" : state,
                unit.CurrentNodeId,
                x,
                y,
                unit.IsBotBackfilled));
        }

        foreach (var route in _runtime.Routes)
        {
            if (route is null)
                continue;

            var fromKnown = TryGetNode(route.FromNodeId, out var fromX, out var fromY);
            var toKnown = TryGetNode(route.ToNodeId, out var toX, out var toY);
            if (!fromKnown || !toKnown)
            {
                TrackUnresolved(route.SegmentId);
                continue;
            }

            _routes.Add(new MapRouteView(
                route.SegmentId,
                RouteStyleLabel(route.Style),
                route.FromNodeId,
                route.ToNodeId,
                fromX,
                fromY,
                toX,
                toY,
                route.IsCritical,
                route.TrafficLevel < 0 ? 0 : route.TrafficLevel));
        }
    }

    private void TrackUnresolved(string? entityId)
    {
        var id = string.IsNullOrWhiteSpace(entityId) ? "unknown" : entityId.Trim();
        if (!_unresolved.Contains(id, StringComparer.Ordinal))
            _unresolved.Add(id);
    }

    private static string NormalizeKey(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();

    private static string FallbackLabel(string? value, string whenEmpty)
    {
        var normalized = NormalizeKey(value);
        return normalized.Length == 0 ? whenEmpty : normalized.ToUpperInvariant().Replace('.', '_').Replace('-', '_');
    }
}
