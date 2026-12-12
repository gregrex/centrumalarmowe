using System.Text.Json.Serialization;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Runtime pełnego dyżuru (vertical slice): wczytuje data/config/incidents.catalog.json
/// (20-30 typow zdarzen) i data/config/full_shift.json (jedno miasto, fale zdarzen),
/// waliduje spolnosc referencji i buduje deterministyczna chronologie dyzuru.
/// Fail-safe: brak lub uszkodzenie pliku nie rzuca wyjatku — zwraca walidacje z issue
/// (AGENTS.md punkt 5, wzorzec IncidentCategoryCatalog).
/// Zrodla: docs/implementation/01_VERTICAL_SLICE_SCOPE.md, docs/implementation/75_FULL_SHIFT_RUNTIME.md.
/// </summary>
public sealed class FullShiftRuntimeService : IFullShiftRuntimeService
{
    public const int MinCatalogSize = 20;
    public const int MaxCatalogSize = 30;

    private static readonly HashSet<string> KnownCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Medical", "Fire", "Police", "Hazmat", "Transit", "WaterRescue", "Crisis", "Other",
    };

    private static readonly HashSet<string> KnownSeverities = new(StringComparer.OrdinalIgnoreCase)
    {
        "Low", "Medium", "High", "Critical",
    };

    private readonly IContentBundleLoader? _loader;

    public FullShiftRuntimeService(IContentBundleLoader? loader = null)
    {
        _loader = loader;
    }

    internal sealed record CatalogFile(
        [property: JsonPropertyName("incidents")] List<CatalogIncident>? Incidents);

    internal sealed record CatalogIncident(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("category")] string? Category,
        [property: JsonPropertyName("severity")] string? Severity,
        [property: JsonPropertyName("zone")] string? Zone,
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("requiredUnits")] List<string>? RequiredUnits);

    internal sealed record ShiftFile(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("city")] string? City,
        [property: JsonPropertyName("durationMinutes")] int DurationMinutes,
        [property: JsonPropertyName("roles")] List<string>? Roles,
        [property: JsonPropertyName("botFillEmptySlots")] bool BotFillEmptySlots,
        [property: JsonPropertyName("directorProfile")] string? DirectorProfile,
        [property: JsonPropertyName("waves")] List<ShiftWave>? Waves);

    internal sealed record ShiftWave(
        [property: JsonPropertyName("atMinute")] int AtMinute,
        [property: JsonPropertyName("label")] string? Label,
        [property: JsonPropertyName("events")] List<ShiftWaveEvent>? Events);

    internal sealed record ShiftWaveEvent(
        [property: JsonPropertyName("incidentId")] string? IncidentId);

    /// <summary>Waliduje katalog (20-30 typow) i definicje dyzuru (odwolania, harmonogram 20-30 zdarzen).</summary>
    public async Task<FullShiftValidationDto> ValidateAsync(CancellationToken cancellationToken = default)
    {
        var issues = new List<string>();
        var catalog = await LoadCatalogAsync(issues, cancellationToken);
        var shift = await LoadShiftAsync(issues, cancellationToken);

        if (catalog?.Incidents is not { Count: > 0 })
        {
            issues.Add("Brak lub pusty katalog zdarzen (data/config/incidents.catalog.json).");
        }

        if (shift is null)
        {
            issues.Add("Brak lub nieprawidlowa definicja pełnego dyżuru (data/config/full_shift.json).");
        }

        if (issues.Count > 0 || catalog is null || shift is null)
        {
            return new FullShiftValidationDto(false, catalog?.Incidents?.Count ?? 0, 0, issues);
        }

        return ValidateCore(catalog, shift, issues);
    }

    /// <summary>Buduje deterministyczna chronologie dyzuru o danym id; null gdy pliki lub walidacja sa nieprawidlowe.</summary>
    public async Task<FullShiftTimelineDto?> GetTimelineAsync(string shiftId, CancellationToken cancellationToken = default)
    {
        var issues = new List<string>();
        var catalog = await LoadCatalogAsync(issues, cancellationToken);
        var shift = await LoadShiftAsync(issues, cancellationToken);
        if (catalog?.Incidents is not { Count: > 0 } incidents || shift?.Waves is not { Count: > 0 })
        {
            return null;
        }

        if (!ValidateCore(catalog, shift, issues).IsValid)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(shiftId) &&
            !string.Equals(shift.Id, shiftId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return BuildTimeline(shift!, incidents);
    }

    /// <summary>Stan dyzuru w elapsedMinutes: zdarzenia wyplucone przez fale, oczekujace i faza (Active/Completed).</summary>
    public async Task<FullShiftStateDto?> GetStateAsync(string shiftId, int elapsedMinutes, CancellationToken cancellationToken = default)
    {
        var timeline = await GetTimelineAsync(shiftId, cancellationToken);
        if (timeline is null)
        {
            return null;
        }

        var clamped = Math.Max(0, elapsedMinutes);
        var spawned = timeline.Events.Where(candidate => candidate.AtMinute <= clamped).ToList();
        var pending = timeline.Events.Where(candidate => candidate.AtMinute > clamped).ToList();
        var isComplete = clamped >= timeline.DurationMinutes;

        return new FullShiftStateDto(
            timeline.ShiftId,
            clamped,
            isComplete ? "Completed" : "Active",
            timeline.Events.Count,
            spawned.Count,
            pending.Count,
            isComplete,
            spawned,
            pending);
    }

    private static FullShiftValidationDto ValidateCore(CatalogFile catalog, ShiftFile shift, List<string> issues)
    {
        var catalogSize = catalog.Incidents?.Count ?? 0;
        if (catalogSize is < MinCatalogSize or > MaxCatalogSize)
        {
            issues.Add($"Katalog musi miec {MinCatalogSize}-{MaxCatalogSize} typow zdarzen, ma {catalogSize}.");
        }

        var byId = new Dictionary<string, CatalogIncident>(StringComparer.OrdinalIgnoreCase);
        foreach (var incident in catalog.Incidents ?? [])
        {
            if (string.IsNullOrWhiteSpace(incident.Id))
            {
                issues.Add("Katalog: zdarzenie bez id.");
                continue;
            }

            if (!byId.TryAdd(incident.Id, incident))
            {
                issues.Add($"Katalog: zduplikowane id '{incident.Id}'.");
            }

            ValidateIncident(incident, issues);
        }

        if (string.IsNullOrWhiteSpace(shift.Id))
        {
            issues.Add("Dyzur: brak id.");
        }

        if (shift.DurationMinutes <= 0)
        {
            issues.Add($"Dyzur: durationMinutes musi byc > 0, jest {shift.DurationMinutes}.");
        }

        if (shift.Roles is null or { Count: 0 })
        {
            issues.Add("Dyzur: brak rol.");
        }

        if (shift.Waves is null or { Count: 0 })
        {
            issues.Add("Dyzur: brak fal zdarzen.");
        }

        var scheduled = 0;
        foreach (var wave in shift.Waves ?? [])
        {
            if (wave.AtMinute < 0 || (shift.DurationMinutes > 0 && wave.AtMinute >= shift.DurationMinutes))
            {
                issues.Add($"Dyzur: fala atMinute={wave.AtMinute} poza zakresem [0, {shift.DurationMinutes}).");
            }

            foreach (var waveEvent in wave.Events ?? [])
            {
                scheduled++;
                if (string.IsNullOrWhiteSpace(waveEvent.IncidentId))
                {
                    issues.Add($"Dyzur: zdarzenie fali atMinute={wave.AtMinute} bez incidentId.");
                    continue;
                }

                if (!byId.ContainsKey(waveEvent.IncidentId))
                {
                    issues.Add($"Dyzur: fala atMinute={wave.AtMinute} reference'uje nieznany incident '{waveEvent.IncidentId}'.");
                }
            }
        }

        if (scheduled < MinCatalogSize || scheduled > MaxCatalogSize)
        {
            issues.Add($"Dyzur: harmonogram planuje {scheduled} zdarzen, oczekiwano {MinCatalogSize}-{MaxCatalogSize}.");
        }

        return new FullShiftValidationDto(issues.Count == 0, catalogSize, scheduled, issues);
    }

    private static void ValidateIncident(CatalogIncident incident, List<string> issues)
    {
        if (string.IsNullOrWhiteSpace(incident.Category) || !KnownCategories.Contains(incident.Category))
        {
            issues.Add($"Katalog '{incident.Id}': nieznana kategoria '{incident.Category}'.");
        }

        if (string.IsNullOrWhiteSpace(incident.Severity) || !KnownSeverities.Contains(incident.Severity))
        {
            issues.Add($"Katalog '{incident.Id}': nieznana waga '{incident.Severity}'.");
        }

        if (string.IsNullOrWhiteSpace(incident.Zone))
        {
            issues.Add($"Katalog '{incident.Id}': brak strefy.");
        }

        if (incident.RequiredUnits is null or { Count: 0 })
        {
            issues.Add($"Katalog '{incident.Id}': brak wymaganych jednostek.");
        }
        else if (incident.RequiredUnits.Any(unit => string.IsNullOrWhiteSpace(unit) || !unit.StartsWith("unit.", StringComparison.OrdinalIgnoreCase)))
        {
            issues.Add($"Katalog '{incident.Id}': jednostka poza slownikiem 'unit.*'.");
        }
    }

    private static FullShiftTimelineDto BuildTimeline(ShiftFile shift, List<CatalogIncident> incidents)
    {
        var byId = incidents.ToDictionary(incident => incident.Id!, StringComparer.OrdinalIgnoreCase);
        var events = new List<FullShiftEventDto>();
        foreach (var wave in (shift.Waves ?? []).OrderBy(candidate => candidate.AtMinute))
        {
            foreach (var waveEvent in wave.Events ?? [])
            {
                var incident = byId[waveEvent.IncidentId!];
                events.Add(new FullShiftEventDto(
                    InstanceId: $"{shift.Id}-E{events.Count + 1:D3}",
                    IncidentId: incident.Id!,
                    Title: incident.Title ?? incident.Id!,
                    Category: incident.Category ?? "Other",
                    Severity: incident.Severity ?? "Medium",
                    Zone: incident.Zone ?? string.Empty,
                    AtMinute: wave.AtMinute,
                    RequiredUnits: incident.RequiredUnits ?? []));
            }
        }

        return new FullShiftTimelineDto(
            shift.Id!,
            shift.Name ?? shift.Id!,
            shift.City ?? string.Empty,
            shift.DurationMinutes,
            shift.Roles ?? [],
            shift.BotFillEmptySlots,
            shift.DirectorProfile ?? "balanced",
            events);
    }

    private async Task<CatalogFile?> LoadCatalogAsync(List<string> issues, CancellationToken cancellationToken)
    {
        if (_loader is null)
        {
            return null;
        }

        try
        {
            return await _loader.LoadConfigAsync<CatalogFile>("incidents.catalog.json", cancellationToken);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or IOException or FileNotFoundException or UnauthorizedAccessException or InvalidOperationException)
        {
            issues.Add($"Katalog zdarzen nie do odczytania: {exception.Message}");
            return null;
        }
    }

    private async Task<ShiftFile?> LoadShiftAsync(List<string> issues, CancellationToken cancellationToken)
    {
        if (_loader is null)
        {
            return null;
        }

        try
        {
            return await _loader.LoadConfigAsync<ShiftFile>("full_shift.json", cancellationToken);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or IOException or FileNotFoundException or UnauthorizedAccessException or InvalidOperationException)
        {
            issues.Add($"Definicja pełnego dyżuru nie do odczytania: {exception.Message}");
            return null;
        }
    }
}

