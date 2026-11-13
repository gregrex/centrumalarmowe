using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Jeden wiersz slownika kategorii: klucz serwerowy, etykieta HUD i kolejnosc na pasku filtrow.
/// </summary>
public sealed record IncidentCategoryEntry(string Key, string Label, int OrderIndex, bool IsDefault);

/// <summary>
/// Wiersz tabeli z data/config/incident_categories.json w formacie liveops (id, key, label,
/// orderIndex, isDefault, notes). Klucz jest prawda serwerowa, etykieta tylko prezentacja.
/// </summary>
public sealed record IncidentCategoryRow(
    string Id,
    string Key,
    string Label,
    int OrderIndex,
    bool IsDefault,
    string? Notes = null);

/// <summary>
/// Slownik kategorii zgloszen (R2.15): maksymalnie osiem kategori, etykiety ASCII dla HUDu,
/// dokladnie jeden wpis fallbackowy. Resolve wybacza zapis z przewodu (medical, WATER-RESCUE).
/// Zrodlo: docs/implementation/67_OPERATOR_INTAKE_CATEGORY_FILTERS.md.
/// </summary>
public sealed record IncidentCategoryRules(IReadOnlyList<IncidentCategoryEntry> Entries)
{
    public const int MaxEntries = 8;
    public const int MaxLabelLength = 14;
    public const int MaxFilterChips = 4;
    public const string FallbackKey = "Other";
    public const string FallbackLabel = "INNE";

    /// <summary>Czysci konfiguracje z liveops: dedupe kluczy, clamp etykiet, jeden fallback, limit osmiu.</summary>
    public IncidentCategoryRules Sanitize()
    {
        var cleaned = new List<IncidentCategoryEntry>();
        foreach (var entry in Entries ?? Array.Empty<IncidentCategoryEntry>())
        {
            if (entry is null)
            {
                continue;
            }

            var key = (entry.Key ?? string.Empty).Trim();
            if (key.Length == 0)
            {
                continue;
            }

            if (cleaned.Exists(existing => string.Equals(existing.Key, key, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var label = (entry.Label ?? string.Empty).Trim().ToUpperInvariant();
            if (label.Length > MaxLabelLength)
            {
                label = label[..MaxLabelLength];
            }

            cleaned.Add(new IncidentCategoryEntry(key, label.Length == 0 ? key.ToUpperInvariant() : label, entry.OrderIndex, entry.IsDefault));
        }

        if (cleaned.Count == 0)
        {
            return IncidentCategoryPolicy.Default();
        }

        var ordered = cleaned
            .OrderBy(candidate => candidate.OrderIndex)
            .ThenBy(candidate => candidate.Key, StringComparer.OrdinalIgnoreCase)
            .Take(MaxEntries)
            .ToList();

        var fallbackIndex = ordered.FindIndex(candidate => candidate.IsDefault);
        if (fallbackIndex < 0)
        {
            fallbackIndex = ordered.FindIndex(candidate => string.Equals(candidate.Key, FallbackKey, StringComparison.OrdinalIgnoreCase));
        }

        if (fallbackIndex < 0)
        {
            fallbackIndex = ordered.Count - 1;
        }

        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index] = ordered[index] with { IsDefault = index == fallbackIndex };
        }

        return new IncidentCategoryRules(ordered);
    }

    /// <summary>Kategoria dla wartosci z przewodu: klucz, potem etykieta, potem zbitka liter; brak trafienia = fallback.</summary>
    public IncidentCategoryEntry Resolve(string? raw)
    {
        var entries = Entries ?? Array.Empty<IncidentCategoryEntry>();
        var value = (raw ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return Fallback(entries);
        }

        foreach (var entry in entries)
        {
            if (string.Equals(entry.Key, value, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        foreach (var entry in entries)
        {
            if (string.Equals(entry.Label, value, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        var compact = Compact(value);
        if (compact.Length > 0)
        {
            foreach (var entry in entries)
            {
                if (string.Equals(Compact(entry.Key), compact, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }
        }

        return Fallback(entries);
    }

    private static IncidentCategoryEntry Fallback(IReadOnlyList<IncidentCategoryEntry> entries)
    {
        if (entries.Count == 0)
        {
            return new IncidentCategoryEntry(FallbackKey, FallbackLabel, int.MaxValue, true);
        }

        return entries.First(entry => entry.IsDefault);
    }

    private static string Compact(string value) => new(value.Where(char.IsLetterOrDigit).ToArray());
}

/// <summary>
/// Autorytet slownika kategorii: sklada defaulty MVP, tlumaczy wiersze z pliku liveops i liczy
/// opcje filtra na pasku panelu operatora. Brak pliku nie wolno wywrocic HUDu (AGENTS.md punkt 5).
/// </summary>
public static class IncidentCategoryPolicy
{
    /// <summary>Defaulty MVP = kategorie z data/config/incidents.catalog.json plus fallback INNE.</summary>
    public static IncidentCategoryRules Default() => new IncidentCategoryRules(new[]
    {
        new IncidentCategoryEntry("Medical", "MEDYCZNE", 10, false),
        new IncidentCategoryEntry("Fire", "POZAR", 20, false),
        new IncidentCategoryEntry("Police", "POLICJA", 30, false),
        new IncidentCategoryEntry("Hazmat", "HAZMAT", 40, false),
        new IncidentCategoryEntry("Transit", "KOMUNIKACJA", 50, false),
        new IncidentCategoryEntry("WaterRescue", "WODA", 60, false),
        new IncidentCategoryEntry("Crisis", "KRYZYS", 70, false),
        new IncidentCategoryEntry(IncidentCategoryRules.FallbackKey, IncidentCategoryRules.FallbackLabel, 999, true),
    }).Sanitize();

    /// <summary>Slownik z wierszy tabeli liveops; brak lub pusta tabela = defaulty MVP (fail-safe).</summary>
    public static IncidentCategoryRules FromRows(IEnumerable<IncidentCategoryRow>? rows)
    {
        var entries = new List<IncidentCategoryEntry>();
        foreach (var row in rows ?? Enumerable.Empty<IncidentCategoryRow>())
        {
            if (row is null)
            {
                continue;
            }

            entries.Add(new IncidentCategoryEntry(row.Key, row.Label, row.OrderIndex, row.IsDefault));
        }

        return new IncidentCategoryRules(entries).Sanitize();
    }

    /// <summary>
    /// Opcje filtra dla migawki operatora: tylko kategorie faktycznie obecne w kartach,
    /// w kolejnosci slownika, maksymalnie cztery chipy (mobilny portret).
    /// </summary>
    public static IReadOnlyList<OperatorIntakeCategoryOptionDto> OptionsFor(
        IncidentCategoryRules? rules,
        IEnumerable<OperatorIntakeCardDto>? cards)
    {
        var sanitized = (rules ?? Default()).Sanitize();
        if (cards is null)
        {
            return Array.Empty<OperatorIntakeCategoryOptionDto>();
        }

        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in cards)
        {
            if (card is null)
            {
                continue;
            }

            var key = sanitized.Resolve(card.Category).Key;
            counts.TryGetValue(key, out var seen);
            counts[key] = seen + 1;
        }

        return sanitized.Entries
            .Where(entry => counts.TryGetValue(entry.Key, out var count) && count > 0)
            .Select(entry => new OperatorIntakeCategoryOptionDto(entry.Key, entry.Label, counts[entry.Key]))
            .Take(IncidentCategoryRules.MaxFilterChips)
            .ToList();
    }
}
