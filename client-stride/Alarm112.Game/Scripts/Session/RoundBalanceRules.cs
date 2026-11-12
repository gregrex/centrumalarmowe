using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Alarm112.Game.Scripts.Session;

// Progi balansu oceny dyzuru jako content (docs/gameplay/31, docs/implementation/18).
// Serwer pozostaje autorytetem wyniku; ten config ujednolica progi fallbacku klienta z trescia gry (liveops).

/// <summary>Progi progowania oceny i gwiazdek w punktach score. Nierozdzielne, immutable.</summary>
public sealed record RoundBalanceThresholds(
    int GradeS, int GradeA, int GradeB, int GradeC, int Star3, int Star2,
    int SlaPenalty = 40, int MaxBreachesTwoStars = 2)
{
    /// <summary>Defaults MVP (docs/gameplay/31). Stosowane, gdy configu brak albo jest niepoprawny.</summary>
    public static RoundBalanceThresholds Default { get; } = new(900, 800, 700, 600, 900, 700);
}

/// <summary>Parser + ladowanie data/config/round_grading.json. Fail-safe: kazdy blad => defaults MVP.</summary>
public static class RoundBalanceRules
{
    public const string ConfigFileName = "round_grading.json";

    // Kary SLA jako content (docs/implementation/53); parzystosc z SessionReportGrader po stronie serwera.
    public const int DefaultSlaPenalty = 40;
    public const int DefaultMaxBreachesTwoStars = 2;
    public const int SlaPenaltyCeiling = 200;
    public const int MaxBreachesTwoStarsCeiling = 10;

    /// <summary>Sciezki szukania configu wzgledem katalogu roboczego builda klienta.</summary>
    public static IReadOnlyList<string> DefaultCandidatePaths { get; } =
    [
        Path.Combine("data", "config", ConfigFileName),
        Path.Combine("..", "data", "config", ConfigFileName),
        Path.Combine("..", "..", "data", "config", ConfigFileName),
        Path.Combine("..", "..", "..", "data", "config", ConfigFileName),
        Path.Combine("..", "..", "..", "..", "data", "config", ConfigFileName)
    ];

    /// <summary>Parse contentu; struktura niekompletna lub progi niesopadne => defaults MVP.</summary>
    public static RoundBalanceThresholds Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return RoundBalanceThresholds.Default;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return RoundBalanceThresholds.Default;
            }

            var grades = ReadObject(document.RootElement, "grades");
            var stars = ReadObject(document.RootElement, "stars");
            if (grades is null || stars is null)
            {
                return RoundBalanceThresholds.Default;
            }

            var gradeS = ReadInt(grades.Value, "S");
            var gradeA = ReadInt(grades.Value, "A");
            var gradeB = ReadInt(grades.Value, "B");
            var gradeC = ReadInt(grades.Value, "C");
            var starThree = ReadInt(stars.Value, "three");
            var starTwo = ReadInt(stars.Value, "two");
            if (gradeS is null || gradeA is null || gradeB is null || gradeC is null ||
                starThree is null || starTwo is null)
            {
                return RoundBalanceThresholds.Default;
            }

            var slaPenalty = Clamped(ReadInt(document.RootElement, "slaPenalty"), DefaultSlaPenalty, 0, SlaPenaltyCeiling);
            var maxBreachesTwoStars = Clamped(
                ReadInt(document.RootElement, "slaMaxBreachesTwoStars"), DefaultMaxBreachesTwoStars, 0, MaxBreachesTwoStarsCeiling);

            var thresholds = new RoundBalanceThresholds(
                gradeS.Value, gradeA.Value, gradeB.Value, gradeC.Value, starThree.Value, starTwo.Value,
                slaPenalty, maxBreachesTwoStars);
            return IsCoherent(thresholds) ? thresholds : RoundBalanceThresholds.Default;
        }
        catch (JsonException)
        {
            return RoundBalanceThresholds.Default;
        }
    }

    /// <summary>Ladowanie pierwszego dostepnego pliku configu; brak pliku lub blad IO => defaults MVP.</summary>
    public static RoundBalanceThresholds LoadOrDefault(IReadOnlyList<string>? candidatePaths = null)
    {
        foreach (var path in candidatePaths ?? DefaultCandidatePaths)
        {
            try
            {
                if (!File.Exists(path))
                {
                    continue;
                }

                return Parse(File.ReadAllText(path));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return RoundBalanceThresholds.Default;
    }

    /// <summary>Sciezka configu w repo (worst-case w gore od katalogu builda); null gdy nie znaleziono.</summary>
    public static string? LocateConfigPath(string? startDirectory = null)
    {
        var directory = new DirectoryInfo(startDirectory ?? Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "data", "config", ConfigFileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static bool IsCoherent(RoundBalanceThresholds t) =>
        t.GradeS >= t.GradeA && t.GradeA >= t.GradeB && t.GradeB >= t.GradeC && t.GradeC >= 0 &&
        t.Star3 >= t.Star2 && t.Star2 >= 0 && t.SlaPenalty >= 0 && t.MaxBreachesTwoStars >= 0;

    private static JsonElement? ReadObject(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    private static int? ReadInt(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : null;

    /// <summary>Knob z contentu: brak wartosci => default MVP, wartosc poza zakresem => klamp (fail-safe liveops).</summary>
    private static int Clamped(int? value, int fallback, int min, int max) =>
        Math.Clamp(value ?? fallback, min, max);
}
