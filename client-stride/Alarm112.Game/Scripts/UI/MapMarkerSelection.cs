// Projekcja zaznaczenia na mapie miasta (docs/ui/12 "tap marker -> open card", docs/ui/41 city status).
// Silnikowo niezalezny model: pracuje wylacznie na MapMarkerView z RuntimeMapPresentation.
// Nie wymysla pozycji ani danych - liczby i etykiety ida z pinow zlozonych wylacznie z drutu
// (CityMapDto + PlayableRuntimeMapDto). Autorytetem selekcji, cooldownow i wysylki pozostaje serwer.
namespace Alarm112.Game.Scripts.UI;

/// <summary>Tekstowa karta zaznaczenia pinezki mapy; pola zgodne z docs/ui/12 i docs/ui/41.</summary>
public sealed record MapSelectionCard(
    string Kind,
    string EntityId,
    string Title,
    string StateLine,
    string BadgeLine,
    string HintLine);

/// <summary>
/// Rozwiazuje, ktory pin mapy graczy dotknal, i sklada jego karte oraz pasek statusu miasta.
/// Flag IsCritical ma znaczenie zalezne od typu ( INCIDENT severity, UNIT bot-backfill ) dokladnie tak,
/// jak ustawia ja RuntimeMapPresentation.Rebuild i tak jak czyta ja MarkerColor w renderze.
/// </summary>
public static class MapMarkerSelection
{
    /// <summary>Promien trafienia w znormalizowanej przestrzeni mapy 0..1 (palec na mapie ~300 px).</summary>
    public const double DefaultTolerance = 0.06d;

    /// <summary>Indeks najblizszego pinu w zasiegu tolerancji; -1 gdy zadny. Tie-break: dystans, potem indeks.</summary>
    public static int ResolveNearestMarker(IReadOnlyList<MapMarkerView>? markers, double tapX, double tapY,
        double tolerance = DefaultTolerance)
    {
        if (markers is null || markers.Count == 0)
            return -1;

        var reach = tolerance < 0d ? 0d : tolerance;
        var reachSq = reach * reach;
        var bestIndex = -1;
        var bestDistanceSq = double.MaxValue;
        for (var index = 0; index < markers.Count; index++)
        {
            var marker = markers[index];
            if (marker is null)
                continue;

            var dx = marker.X - tapX;
            var dy = marker.Y - tapY;
            var distanceSq = dx * dx + dy * dy;
            if (distanceSq <= reachSq && distanceSq < bestDistanceSq)
            {
                bestDistanceSq = distanceSq;
                bestIndex = index;
            }
        }

        return bestIndex;
    }

    /// <summary>Pin pod dotknieciem lub null, gdy gracz pudluje i nic nie jest w zasiegu.</summary>
    public static MapMarkerView? ResolveMarkerAt(IReadOnlyList<MapMarkerView>? markers, double tapX, double tapY,
        double tolerance = DefaultTolerance)
    {
        var index = ResolveNearestMarker(markers, tapX, tapY, tolerance);
        return index < 0 ? null : markers![index];
    }

    /// <summary>True gdy encja wciaz ma pin na mapie; sluzy do autoczyszczenia stalego zaznaczenia.</summary>
    public static bool IsPresent(IReadOnlyList<MapMarkerView>? markers, string? entityId)
    {
        if (markers is null || string.IsNullOrWhiteSpace(entityId))
            return false;

        foreach (var marker in markers)
        {
            if (marker is not null && marker.EntityId == entityId)
                return true;
        }

        return false;
    }

    /// <summary>Null dla braku pinu; w przeciwnym razie karta z tytulem, stanem, badge i podpowiedzia CTA.</summary>
    public static MapSelectionCard? BuildCard(MapMarkerView? marker)
    {
        if (marker is null)
            return null;

        var isIncident = marker.MarkerKind == RuntimeMapPresentation.MarkerIncident;
        var title = isIncident ? marker.Label : "ZESPOL " + marker.Label;
        var badge = isIncident
            ? (marker.IsCritical ? "POZIOM KRYTYCZNY" : "POZIOM ZGLOSZENIA")
            : (marker.IsCritical ? "W ZESPOLE BOT AI" : "W ZESPOLE SLUZBY");
        var hint = isIncident
            ? (marker.IsCritical ? "KRYTYCZNE - WYSLIJ POMOC NATYCHMIAST" : "WYBIERZ JEDNOSTKE I WYSLIJ POMOC")
            : "WYBIERZ JEDNOSTKE ABY PRZYPISAC ZADANIE";
        return new MapSelectionCard(marker.MarkerKind, marker.EntityId, title, marker.StateLabel, badge, hint);
    }

    /// <summary>Karta dla zaznaczonej encji po id; null gdy encja nie ma juz pinu na mapie.</summary>
    public static MapSelectionCard? BuildCardFor(IReadOnlyList<MapMarkerView>? markers, string? entityId)
    {
        if (string.IsNullOrWhiteSpace(entityId))
            return null;

        foreach (var marker in markers ?? Array.Empty<MapMarkerView>())
        {
            if (marker is not null && marker.EntityId == entityId)
                return BuildCard(marker);
        }

        return null;
    }

    /// <summary>Pasek statusu miasta (docs/ui/41): liczy tylko istniejace piny, nigdy nie wymysla wartosci.</summary>
    public static string StatusStrip(IReadOnlyList<MapMarkerView>? markers)
    {
        var incidents = 0;
        var critical = 0;
        var units = 0;
        var bots = 0;
        foreach (var marker in markers ?? Array.Empty<MapMarkerView>())
        {
            if (marker is null)
                continue;

            if (marker.MarkerKind == RuntimeMapPresentation.MarkerIncident)
            {
                incidents++;
                if (marker.IsCritical)
                    critical++;
            }
            else if (marker.MarkerKind == RuntimeMapPresentation.MarkerUnit)
            {
                units++;
                if (marker.IsCritical)
                    bots++;
            }
        }

        return "ZGLOSZENIA " + incidents + "  KRYTYCZNE " + critical + "  ZESPOLY " + units + "  BOTY " + bots;
    }
}

