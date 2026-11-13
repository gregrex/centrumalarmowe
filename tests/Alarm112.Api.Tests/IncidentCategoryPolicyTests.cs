using System.Text.Json;
using Alarm112.Application.Services;
using Alarm112.Contracts;

namespace Alarm112.Api.Tests;

/// <summary>
/// Slownik kategorii zgloszen operatora (R2.15): klucz serwerowy jest prawda, etykieta to tylko HUD.
/// Resolve wybacz zapis z przewodu, Sanitize pilnuje osmiu wpisow i jednego fallbacku,
/// a chipy filtra pokazuja tylko kategorie obecne w kartach (maksymalnie cztery, portret).
/// Zrodlo: docs/implementation/67_OPERATOR_INTAKE_CATEGORY_FILTERS.md, data/config/incident_categories.json.
/// </summary>
public sealed class IncidentCategoryPolicyTests
{
    [Fact]
    public void Default_IsTheEightCategoryMvpDictionary_InOrder_WithOneFallback()
    {
        var entries = IncidentCategoryPolicy.Default().Entries;

        Assert.Equal(IncidentCategoryRules.MaxEntries, entries.Count);
        Assert.Single(entries, entry => entry.IsDefault);
        Assert.Equal(IncidentCategoryRules.FallbackKey, entries[entries.Count - 1].Key);
        Assert.True(entries[entries.Count - 1].IsDefault);
        Assert.Equal(IncidentCategoryRules.FallbackLabel, entries[entries.Count - 1].Label);
        for (var index = 1; index < entries.Count; index++)
        {
            Assert.True(entries[index - 1].OrderIndex < entries[index].OrderIndex);
        }
    }

    [Fact]
    public void Default_LabelsAreAsciiAndFitTheHudWidth()
    {
        foreach (var entry in IncidentCategoryPolicy.Default().Entries)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Label));
            Assert.True(entry.Label.Length <= IncidentCategoryRules.MaxLabelLength);
            Assert.All(entry.Label, character => Assert.True(character < 128));
        }
    }

    [Fact]
    public void Resolve_MatchesTheKeyIgnoringCase()
    {
        var rules = IncidentCategoryPolicy.Default();

        Assert.Equal("Medical", rules.Resolve("medical").Key);
        Assert.Equal("WaterRescue", rules.Resolve("WATERRESCUE").Key);
    }

    [Fact]
    public void Resolve_MatchesTheHudLabelIgnoringCase()
    {
        var rules = IncidentCategoryPolicy.Default();

        Assert.Equal("Medical", rules.Resolve("medyczne").Key);
        Assert.Equal("Crisis", rules.Resolve("KRYZYS").Key);
    }

    [Fact]
    public void Resolve_MatchesTheCompactFormOfTheWireValue()
    {
        var rules = IncidentCategoryPolicy.Default();

        Assert.Equal("WaterRescue", rules.Resolve("water-rescue").Key);
        Assert.Equal("WaterRescue", rules.Resolve("water rescue").Key);
        Assert.Equal("WaterRescue", rules.Resolve("water_rescue!").Key);
    }

    [Fact]
    public void Resolve_UnknownValueFallsBackInsteadOfBlankingTheFilter()
    {
        var entry = IncidentCategoryPolicy.Default().Resolve("ufo-sighting");

        Assert.Equal(IncidentCategoryRules.FallbackKey, entry.Key);
        Assert.Equal(IncidentCategoryRules.FallbackLabel, entry.Label);
        Assert.True(entry.IsDefault);
    }

    [Fact]
    public void Resolve_NullOrBlankValueFallsBack()
    {
        var rules = IncidentCategoryPolicy.Default();

        Assert.Equal(IncidentCategoryRules.FallbackKey, rules.Resolve(null).Key);
        Assert.Equal(IncidentCategoryRules.FallbackKey, rules.Resolve("   ").Key);
    }

    [Fact]
    public void Resolve_OnEmptyRulesSynthesizesTheFallbackEntry()
    {
        var entry = new IncidentCategoryRules(Array.Empty<IncidentCategoryEntry>()).Resolve("Medical");

        Assert.Equal(IncidentCategoryRules.FallbackKey, entry.Key);
        Assert.Equal(IncidentCategoryRules.FallbackLabel, entry.Label);
        Assert.True(entry.IsDefault);
    }

    [Fact]
    public void Sanitize_DropsBlankKeysAndKeepsTheFirstOfDuplicateKeys()
    {
        var rules = new IncidentCategoryRules(new[]
        {
            new IncidentCategoryEntry("Fire", "POZAR", 10, false),
            new IncidentCategoryEntry("  ", "BRAK KLUCZA", 20, false),
            new IncidentCategoryEntry("fire", "OGIEN", 30, false),
            new IncidentCategoryEntry("Other", "INNE", 999, true),
        }).Sanitize();

        Assert.Equal(new[] { "Fire", "Other" }, rules.Entries.Select(entry => entry.Key));
        Assert.Equal("POZAR", rules.Entries[0].Label);
    }

    [Fact]
    public void Sanitize_UpperCasesAndClampsLabelsToTheHudWidth()
    {
        var rules = new IncidentCategoryRules(new[]
        {
            new IncidentCategoryEntry("Transit", "zdarzenie komunikacyjne bardzo dlugie", 10, false),
            new IncidentCategoryEntry("Other", "inne", 20, true),
        }).Sanitize();

        Assert.Equal("ZDARZENIE KOMU", rules.Entries[0].Label);
        Assert.Equal(IncidentCategoryRules.MaxLabelLength, rules.Entries[0].Label.Length);
        Assert.Equal("INNE", rules.Entries[1].Label);
    }

    [Fact]
    public void Sanitize_BlankLabelFallsBackToTheKeySoTheChipIsNeverEmpty()
    {
        var rules = new IncidentCategoryRules(new[]
        {
            new IncidentCategoryEntry("Hazmat", "   ", 10, false),
            new IncidentCategoryEntry("Other", "INNE", 20, true),
        }).Sanitize();

        Assert.Equal("HAZMAT", rules.Entries[0].Label);
    }

    [Fact]
    public void Sanitize_KeepsTheFlaggedEntryAsTheOnlyFallback()
    {
        var rules = new IncidentCategoryRules(new[]
        {
            new IncidentCategoryEntry("Medical", "MEDYCZNE", 10, true),
            new IncidentCategoryEntry("Other", "INNE", 20, true),
            new IncidentCategoryEntry("Fire", "POZAR", 30, false),
        }).Sanitize();

        Assert.Single(rules.Entries, entry => entry.IsDefault);
        Assert.Equal("Medical", rules.Entries.First(entry => entry.IsDefault).Key);
    }

    [Fact]
    public void Sanitize_PrefersTheOtherKey_WhenNothingIsFlagged()
    {
        var rules = new IncidentCategoryRules(new[]
        {
            new IncidentCategoryEntry("Medical", "MEDYCZNE", 10, false),
            new IncidentCategoryEntry("Other", "INNE", 20, false),
        }).Sanitize();

        Assert.Equal("Other", rules.Entries.First(entry => entry.IsDefault).Key);
    }

    [Fact]
    public void Sanitize_UsesTheLastEntryAsFallback_WhenNoFlagAndNoOtherKey()
    {
        var rules = new IncidentCategoryRules(new[]
        {
            new IncidentCategoryEntry("Medical", "MEDYCZNE", 10, false),
            new IncidentCategoryEntry("Fire", "POZAR", 20, false),
        }).Sanitize();

        Assert.Equal("Fire", rules.Entries.First(entry => entry.IsDefault).Key);
    }

    [Fact]
    public void Sanitize_OrdersByIndexThenKey_AndCapsTheDictionaryAtEightEntries()
    {
        var entries = new List<IncidentCategoryEntry>();
        for (var index = 0; index < 10; index++)
        {
            entries.Add(new IncidentCategoryEntry("kategoria" + index, "KAT" + index, 100, false));
        }

        entries.Add(new IncidentCategoryEntry("Other", "INNE", 10, true));
        var rules = new IncidentCategoryRules(entries).Sanitize();

        Assert.Equal(IncidentCategoryRules.MaxEntries, rules.Entries.Count);
        Assert.Equal("Other", rules.Entries[0].Key);
        var ordered = rules.Entries.OrderBy(entry => entry.OrderIndex).ThenBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(rules.Entries.Select(entry => entry.Key), ordered.Select(entry => entry.Key));
    }

    [Fact]
    public void Sanitize_OnEmptyEntriesReturnsTheMvpDefaults()
    {
        var rules = new IncidentCategoryRules(Array.Empty<IncidentCategoryEntry>()).Sanitize();
        var defaults = IncidentCategoryPolicy.Default();

        Assert.Equal(defaults.Entries.Select(entry => entry.Key), rules.Entries.Select(entry => entry.Key));
        Assert.Equal(defaults.Entries.Select(entry => entry.Label), rules.Entries.Select(entry => entry.Label));
    }

    [Fact]
    public void FromRows_NullTableReturnsTheMvpDefaults()
    {
        var rules = IncidentCategoryPolicy.FromRows(null);

        Assert.Equal(IncidentCategoryRules.MaxEntries, rules.Entries.Count);
        Assert.Single(rules.Entries, entry => entry.IsDefault);
    }

    [Fact]
    public void FromRows_NormalisesTheLiveopsTableIntoTheDictionary()
    {
        var rules = IncidentCategoryPolicy.FromRows(new[]
        {
            new IncidentCategoryRow("category.fire", "fire", "pozary", 20, false, "Straz."),
            new IncidentCategoryRow("category.other", "Other", "inne", 999, true, null),
        });

        Assert.Equal(new[] { "fire", "Other" }, rules.Entries.Select(entry => entry.Key));
        Assert.Equal(new[] { "POZARY", "INNE" }, rules.Entries.Select(entry => entry.Label));
    }

    [Fact]
    public async Task Catalog_MatchesTheDictionarySoConfigChangesAreAuditable()
    {
        var catalog = new IncidentCategoryCatalog(null);
        var rules = await catalog.GetRulesAsync(default);

        Assert.Equal(IncidentCategoryPolicy.Default().Entries.Select(entry => entry.Key), rules.Entries.Select(entry => entry.Key));
    }

    [Fact]
    public void ConfigFile_MirrorsTheMvpDictionary_KeyLabelOrderAndFallback()
    {
        var rows = ReadConfigRows();
        var fromFile = IncidentCategoryPolicy.FromRows(rows);
        var expected = IncidentCategoryPolicy.Default();

        Assert.Equal(expected.Entries.Count, fromFile.Entries.Count);
        Assert.Equal(expected.Entries.Select(entry => entry.Key), fromFile.Entries.Select(entry => entry.Key));
        Assert.Equal(expected.Entries.Select(entry => entry.Label), fromFile.Entries.Select(entry => entry.Label));
        Assert.Equal(expected.Entries.Select(entry => entry.OrderIndex), fromFile.Entries.Select(entry => entry.OrderIndex));
        Assert.Equal(expected.Entries.Select(entry => entry.IsDefault), fromFile.Entries.Select(entry => entry.IsDefault));
        Assert.All(rows, row => Assert.StartsWith("category.", row.Id));
        Assert.All(rows, row => Assert.False(string.IsNullOrWhiteSpace(row.Notes)));
        Assert.Single(rows, row => row.IsDefault);
    }

    [Fact]
    public void OptionsFor_CountsCardsPerCategory_InDictionaryOrder()
    {
        var rules = IncidentCategoryPolicy.Default();
        var cards = new[]
        {
            Card("inc-1", "police"),
            Card("inc-2", "medical"),
            Card("inc-3", "MEDYCZNE"),
        };

        var options = IncidentCategoryPolicy.OptionsFor(rules, cards);

        Assert.Equal(new[] { "Medical", "Police" }, options.Select(option => option.Key));
        Assert.Equal(new[] { 2, 1 }, options.Select(option => option.Count));
        Assert.Equal(new[] { "MEDYCZNE", "POLICJA" }, options.Select(option => option.Label));
    }

    [Fact]
    public void OptionsFor_SkipsCategoriesThatHaveNoCards()
    {
        var options = IncidentCategoryPolicy.OptionsFor(IncidentCategoryPolicy.Default(), new[] { Card("inc-1", "fire") });

        Assert.Single(options);
        Assert.Equal("Fire", options[0].Key);
    }

    [Fact]
    public void OptionsFor_CapsChipsAtFourInDictionaryOrder_AndChipsMatchCards()
    {
        var cards = new[]
        {
            Card("inc-1", "crisis"),
            Card("inc-2", "transit"),
            Card("inc-3", "hazmat"),
            Card("inc-4", "police"),
            Card("inc-5", "fire"),
            Card("inc-6", "medical"),
        };

        var options = IncidentCategoryPolicy.OptionsFor(IncidentCategoryPolicy.Default(), cards);

        Assert.Equal(IncidentCategoryRules.MaxFilterChips, options.Count);
        Assert.Equal(new[] { "Medical", "Fire", "Police", "Hazmat" }, options.Select(option => option.Key));
        Assert.All(options, option => Assert.True(option.Count > 0));
    }

    [Fact]
    public void OptionsFor_NullCardsReturnNoChips()
    {
        Assert.Empty(IncidentCategoryPolicy.OptionsFor(IncidentCategoryPolicy.Default(), null));
    }

    [Fact]
    public void OptionsFor_WithoutRulesUsesTheMvpDictionary()
    {
        var options = IncidentCategoryPolicy.OptionsFor(null, new[] { Card("inc-1", "water rescue") });

        Assert.Single(options);
        Assert.Equal("WaterRescue", options[0].Key);
        Assert.Equal("WODA", options[0].Label);
    }

    [Fact]
    public void OptionsFor_UnknownCardCategoriesLandInTheFallbackChip()
    {
        var options = IncidentCategoryPolicy.OptionsFor(IncidentCategoryPolicy.Default(), new[]
        {
            Card("inc-1", "something-else"),
            Card("inc-2", ""),
        });

        Assert.Single(options);
        Assert.Equal(IncidentCategoryRules.FallbackKey, options[0].Key);
        Assert.Equal(2, options[0].Count);
    }

    [Fact]
    public void MaxFilterChips_FitsFourTouchTargetsInThePortraitRail()
    {
        Assert.Equal(4, IncidentCategoryRules.MaxFilterChips);
        Assert.Equal(8, IncidentCategoryRules.MaxEntries);
        Assert.Equal(14, IncidentCategoryRules.MaxLabelLength);
    }

    private static OperatorIntakeCardDto Card(string id, string category) =>
        new(id, "incident." + id + ".title", category, "active", "high", 120, false, null);

    private static IReadOnlyList<IncidentCategoryRow> ReadConfigRows()
    {
        var root = FindSolutionRoot();
        Assert.NotNull(root);
        var path = Path.Combine(root!, "data", "config", "incident_categories.json");
        Assert.True(File.Exists(path));

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var rows = new List<IncidentCategoryRow>();
        foreach (var node in document.RootElement.GetProperty("categories").EnumerateArray())
        {
            rows.Add(new IncidentCategoryRow(
                node.GetProperty("id").GetString() ?? string.Empty,
                node.GetProperty("key").GetString() ?? string.Empty,
                node.GetProperty("label").GetString() ?? string.Empty,
                node.GetProperty("orderIndex").GetInt32(),
                node.GetProperty("isDefault").GetBoolean(),
                node.TryGetProperty("notes", out var notes) ? notes.GetString() : null));
        }

        return rows;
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

