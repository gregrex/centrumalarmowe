using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Read-only admin view of the scenario bundle. The service deliberately validates the
/// bundle on every request so an operator never sees a successful catalog after a bad edit.
/// </summary>
public sealed class AdminScenarioCatalogService : IAdminScenarioCatalogService
{
    private const string BundleName = "scenarios.catalog.json";
    private static readonly HashSet<string> AllowedSeverities = new(StringComparer.OrdinalIgnoreCase)
        { "Low", "Medium", "High", "Critical" };
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
        { "CallOperator", "Dispatcher", "Coordinator", "OperationsCoordinator", "CrisisOfficer" };

    private readonly IContentBundleLoader _loader;
    private readonly IAdminContentWorkflowStore? _workflowStore;
    private readonly ILogger<AdminScenarioCatalogService>? _logger;

    public AdminScenarioCatalogService(
        IContentBundleLoader loader,
        IAdminContentWorkflowStore? workflowStore = null,
        ILogger<AdminScenarioCatalogService>? logger = null)
    {
        _loader = loader;
        _workflowStore = workflowStore;
        _logger = logger;
    }

    public Task<AdminScenarioCatalogDto> ValidateAsync(string json, CancellationToken cancellationToken = default)
    {
        var issues = new List<ContentValidationIssueDto>();
        var chapters = new List<AdminScenarioChapterDto>();
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("chapters", out var chaptersElement) ||
                chaptersElement.ValueKind != JsonValueKind.Array)
            {
                issues.Add(new("Error", $"config/{BundleName}", "Root property 'chapters' must be an array."));
            }
            else
            {
                ParseChapters(chaptersElement, chapters, issues);
            }
        }
        catch (JsonException exception)
        {
            issues.Add(new("Error", $"config/{BundleName}", $"Invalid JSON: {exception.Message}"));
        }

        return Task.FromResult(CreateResult(chapters, issues, json));
    }

    public async Task<AdminScenarioCatalogDto> GetAsync(CancellationToken cancellationToken)
    {
        var filePath = Path.Combine(_loader.DataRoot, "config", BundleName);
        string json = string.Empty;
        try
        {
            if (_workflowStore is not null)
            {
                var released = (await _workflowStore.GetVersionsAsync(
                        $"config/{BundleName}", cancellationToken))
                    .FirstOrDefault(version => version.LifecycleState.Equals("Released", StringComparison.OrdinalIgnoreCase));
                json = released?.PayloadJson ?? string.Empty;
            }

            if (string.IsNullOrEmpty(json) && File.Exists(filePath))
                json = await File.ReadAllTextAsync(filePath, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            _logger?.LogWarning(exception, "Could not load scenario catalog.");
        }

        if (string.IsNullOrEmpty(json) && !File.Exists(filePath))
        {
            return CreateResult(
                [],
                [new ContentValidationIssueDto("Error", $"config/{BundleName}", "Scenario catalog file is missing.")]);
        }

        return await ValidateAsync(json, cancellationToken);
    }

    private static void ParseChapters(
        JsonElement chaptersElement,
        ICollection<AdminScenarioChapterDto> chapters,
        ICollection<ContentValidationIssueDto> issues)
    {
        var chapterIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var chapter in chaptersElement.EnumerateArray())
        {
            var path = $"chapter[{chapters.Count}]";
            if (chapter.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new("Error", path, "Chapter must be an object."));
                continue;
            }

            var id = ReadString(chapter, "id", path, issues);
            var title = ReadString(chapter, "title", path, issues);
            var theme = ReadString(chapter, "theme", path, issues);
            var difficulty = ReadString(chapter, "difficulty", path, issues);
            if (!string.IsNullOrWhiteSpace(id) && !chapterIds.Add(id))
                issues.Add(new("Error", path, $"Duplicate chapter id '{id}'."));

            var missions = new List<AdminScenarioMissionDto>();
            if (!chapter.TryGetProperty("missions", out var missionsElement) ||
                missionsElement.ValueKind != JsonValueKind.Array)
            {
                issues.Add(new("Error", path, "Property 'missions' must be an array."));
            }
            else
            {
                foreach (var mission in missionsElement.EnumerateArray())
                {
                    var missionPath = $"{path}.missions[{missions.Count}]";
                    if (mission.ValueKind != JsonValueKind.Object)
                    {
                        issues.Add(new("Error", missionPath, "Mission must be an object."));
                        continue;
                    }

                    var missionId = ReadString(mission, "id", missionPath, issues);
                    var missionTitle = ReadString(mission, "title", missionPath, issues);
                    var duration = ReadInt(mission, "durationMinutes", missionPath, issues);
                    var severity = ReadString(mission, "severity", missionPath, issues);
                    var weather = ReadString(mission, "weather", missionPath, issues);
                    var timeOfDay = ReadString(mission, "timeOfDay", missionPath, issues);
                    if (!string.IsNullOrWhiteSpace(missionId) && !missionIds.Add(missionId))
                        issues.Add(new("Error", missionPath, $"Duplicate mission id '{missionId}'."));
                    if (!string.IsNullOrWhiteSpace(severity) && !AllowedSeverities.Contains(severity))
                        issues.Add(new("Error", missionPath, $"Unknown severity '{severity}'."));
                    if (duration is < 1 or > 180)
                        issues.Add(new("Error", missionPath, "durationMinutes must be between 1 and 180."));

                    var roles = ReadRoles(mission, missionPath, issues);
                    if (!string.IsNullOrWhiteSpace(missionId) &&
                        !string.IsNullOrWhiteSpace(missionTitle) &&
                        duration is >= 1 and <= 180 &&
                        !string.IsNullOrWhiteSpace(severity) &&
                        !string.IsNullOrWhiteSpace(weather) &&
                        !string.IsNullOrWhiteSpace(timeOfDay))
                    {
                        missions.Add(new AdminScenarioMissionDto(
                            missionId, missionTitle, duration, severity, roles, weather, timeOfDay));
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(title) &&
                !string.IsNullOrWhiteSpace(theme) && !string.IsNullOrWhiteSpace(difficulty))
            {
                chapters.Add(new AdminScenarioChapterDto(id, title, theme, difficulty, missions));
            }
        }
    }

    private static IReadOnlyCollection<string> ReadRoles(
        JsonElement element,
        string path,
        ICollection<ContentValidationIssueDto> issues)
    {
        if (!element.TryGetProperty("recommendedRoles", out var roles) || roles.ValueKind != JsonValueKind.Array)
        {
            issues.Add(new("Error", path, "Property 'recommendedRoles' must be an array."));
            return [];
        }

        var result = new List<string>();
        foreach (var role in roles.EnumerateArray())
        {
            if (role.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(role.GetString()))
            {
                issues.Add(new("Error", path, "recommendedRoles must contain non-empty strings."));
                continue;
            }

            var value = role.GetString()!;
            result.Add(value);
            if (!AllowedRoles.Contains(value))
                issues.Add(new("Warning", path, $"Unknown recommended role '{value}'."));
        }

        return result;
    }

    private static string ReadString(
        JsonElement element,
        string property,
        string path,
        ICollection<ContentValidationIssueDto> issues)
    {
        if (!element.TryGetProperty(property, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            issues.Add(new("Error", path, $"Property '{property}' must be a non-empty string."));
            return string.Empty;
        }

        return value.GetString()!;
    }

    private static int ReadInt(
        JsonElement element,
        string property,
        string path,
        ICollection<ContentValidationIssueDto> issues)
    {
        if (!element.TryGetProperty(property, out var value) || !value.TryGetInt32(out var result))
        {
            issues.Add(new("Error", path, $"Property '{property}' must be an integer."));
            return 0;
        }

        return result;
    }

    private static AdminScenarioCatalogDto CreateResult(
        IReadOnlyCollection<AdminScenarioChapterDto> chapters,
        IReadOnlyCollection<ContentValidationIssueDto> issues,
        string json = "")
    {
        var revision = string.IsNullOrEmpty(json)
            ? "unavailable"
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant()[..12];
        return new AdminScenarioCatalogDto(
            $"config/{BundleName}",
            issues.Any(issue => issue.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase)) ? "invalid" : "released",
            revision,
            DateTimeOffset.UtcNow,
            !issues.Any(issue => issue.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase)),
            chapters,
            issues);
    }
}
