using System.Text.Json;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Shared schema rules for the CMS content bundles. The read-only operations catalog and
/// the content workflow validate through these rules, so a draft can never pass one gate
/// and fail the other.
/// </summary>
public static class ContentBundleSchemaRules
{
    public const string IncidentTypeBundle = "content/incident-type-catalog.v2.json";
    public const string IncidentActionBundle = "content/incident-actions.v1.json";
    public const string RoleBundle = "config/roles.json";
    public const string BotProfileBundle = "config/bot_profiles.json";
    public const string MissionBundle = "content/mission.showcase.master.json";
    public const string MissionRuntimeBundle = "content/full-mission-runtime.v1.json";
    public const string MissionScriptBundle = "content/mission-script.01.full.json";

    private static readonly HashSet<string> AllowedSeverities = new(StringComparer.OrdinalIgnoreCase)
        { "Low", "Medium", "High", "Critical" };
    private static readonly HashSet<string> AllowedBotStyles = new(StringComparer.OrdinalIgnoreCase)
        { "conservative", "balanced", "aggressive" };

    public static ContentValidationResultDto Validate(string bundleKey, string payloadJson)
    {
        var issues = new List<ContentValidationIssueDto>();
        switch (Normalize(bundleKey))
        {
            case IncidentTypeBundle:
                IncidentTypes(payloadJson, issues);
                break;
            case IncidentActionBundle:
                IncidentActions(payloadJson, issues);
                break;
            case RoleBundle:
                Roles(payloadJson, issues);
                break;
            case BotProfileBundle:
                BotProfiles(payloadJson, issues);
                break;
            case MissionBundle:
                Mission(payloadJson, issues);
                break;
            case MissionRuntimeBundle:
                MissionRuntime(payloadJson, issues);
                break;
            case MissionScriptBundle:
                MissionScript(payloadJson, issues);
                break;
            default:
                issues.Add(new("Error", bundleKey, "Unknown content bundle key."));
                break;
        }

        return new ContentValidationResultDto(!issues.Any(issue => issue.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase)), issues);
    }

    public static IReadOnlyList<AdminIncidentTypeDto> IncidentTypes(string json, ICollection<ContentValidationIssueDto> issues)
    {
        var output = new List<AdminIncidentTypeDto>();
        if (!TryParseRoot(json, IncidentTypeBundle, issues, out var root)) return output;
        if (!TryGetArray(root, "incidents", IncidentTypeBundle, issues, out var items)) return output;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{IncidentTypeBundle}:incidents[{index++}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new("Error", path, "Incident type must be an object."));
                continue;
            }

            var id = RequiredString(item, "id", path, issues);
            var category = RequiredString(item, "category", path, issues);
            var severity = RequiredString(item, "severity", path, issues);
            var status = RequiredString(item, "defaultStatus", path, issues);
            var zone = RequiredString(item, "zone", path, issues);
            if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id))
                issues.Add(new("Error", path, $"Duplicate incident type id '{id}'."));
            if (!string.IsNullOrWhiteSpace(severity) && !AllowedSeverities.Contains(severity))
                issues.Add(new("Error", path, $"Unknown severity '{severity}'."));
            if (id.Length > 0 && category.Length > 0 && severity.Length > 0 && status.Length > 0 && zone.Length > 0)
                output.Add(new(id, category, severity, status, zone));
        }

        return output;
    }

    public static IReadOnlyList<AdminIncidentActionDto> IncidentActions(string json, ICollection<ContentValidationIssueDto> issues)
    {
        var output = new List<AdminIncidentActionDto>();
        if (!TryParseRoot(json, IncidentActionBundle, issues, out var root)) return output;
        if (!TryGetArray(root, "actions", IncidentActionBundle, issues, out var items)) return output;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{IncidentActionBundle}:actions[{index++}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new("Error", path, "Incident action must be an object."));
                continue;
            }

            var id = RequiredString(item, "actionId", path, issues);
            var labelKey = RequiredString(item, "labelKey", path, issues);
            var unitTypes = StringArray(item, "allowedUnitTypes", path, issues);
            if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id))
                issues.Add(new("Error", path, $"Duplicate action id '{id}'."));
            if (id.Length > 0 && labelKey.Length > 0)
                output.Add(new(id, labelKey, unitTypes));
        }

        if (output.Count == 0)
            issues.Add(new("Error", IncidentActionBundle, "At least one incident action is required."));

        return output;
    }

    public static IReadOnlyList<AdminRoleDto> Roles(string json, ICollection<ContentValidationIssueDto> issues)
    {
        var output = new List<AdminRoleDto>();
        if (!TryParseRoot(json, RoleBundle, issues, out var root)) return output;
        if (!TryGetArray(root, "roles", RoleBundle, issues, out var items)) return output;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{RoleBundle}:roles[{index++}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new("Error", path, "Role must be an object."));
                continue;
            }

            var id = RequiredString(item, "id", path, issues);
            var name = RequiredString(item, "name", path, issues);
            var hud = RequiredString(item, "hud", path, issues);
            var bot = RequiredString(item, "bot", path, issues);
            if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id))
                issues.Add(new("Error", path, $"Duplicate role id '{id}'."));
            if (id.Length > 0 && name.Length > 0 && hud.Length > 0 && bot.Length > 0)
                output.Add(new(id, name, hud, bot));
        }

        return output;
    }

    public static IReadOnlyList<AdminBotProfileDto> BotProfiles(string json, ICollection<ContentValidationIssueDto> issues)
    {
        var output = new List<AdminBotProfileDto>();
        if (!TryParseRoot(json, BotProfileBundle, issues, out var root)) return output;
        if (!TryGetArray(root, "profiles", BotProfileBundle, issues, out var items)) return output;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{BotProfileBundle}:profiles[{index++}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new("Error", path, "Bot profile must be an object."));
                continue;
            }

            var id = RequiredString(item, "id", path, issues);
            var style = RequiredString(item, "style", path, issues);
            var cooldown = Integer(item, "cooldownMs", path, issues);
            var risk = Number(item, "riskTolerance", path, issues);
            if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id))
                issues.Add(new("Error", path, $"Duplicate bot profile id '{id}'."));
            if (!string.IsNullOrWhiteSpace(style) && !AllowedBotStyles.Contains(style))
                issues.Add(new("Error", path, $"Unknown bot style '{style}'."));
            if (cooldown is < 100 or > 60000)
                issues.Add(new("Error", path, "cooldownMs must be between 100 and 60000."));
            if (risk is < 0 or > 1)
                issues.Add(new("Error", path, "riskTolerance must be between 0 and 1."));
            if (id.Length > 0 && style.Length > 0 && cooldown is >= 100 and <= 60000 && risk is >= 0 and <= 1)
                output.Add(new(id, style, cooldown, risk));
        }

        if (output.Count == 0)
            issues.Add(new("Error", BotProfileBundle, "At least one bot profile is required for the AI fallback."));

        return output;
    }

    public static int Mission(string json, ICollection<ContentValidationIssueDto> issues)
    {
        if (!TryParseRoot(json, MissionBundle, issues, out var root)) return 0;

        RequiredString(root, "missionId", MissionBundle, issues);
        RequiredString(root, "name", MissionBundle, issues);
        RequiredString(root, "description", MissionBundle, issues);
        RequiredString(root, "difficulty", MissionBundle, issues);
        var roles = StringArray(root, "recommendedRoles", MissionBundle, issues);
        if (roles.Count == 0)
            issues.Add(new("Error", MissionBundle, "At least one recommended role is required."));

        if (!root.TryGetProperty("timeline", out var timeline) || timeline.ValueKind != JsonValueKind.Array)
        {
            issues.Add(new("Error", MissionBundle, "Property 'timeline' must be an array."));
            return 0;
        }

        var count = 0;
        long previousSeconds = long.MinValue;
        var index = 0;
        foreach (var item in timeline.EnumerateArray())
        {
            var path = $"{MissionBundle}:timeline[{index++}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new("Error", path, "Timeline entry must be an object."));
                continue;
            }

            RequiredString(item, "event", path, issues);
            RequiredString(item, "label", path, issues);
            if (!item.TryGetProperty("atSeconds", out var seconds) || !seconds.TryGetInt64(out var at) || at < 0)
            {
                issues.Add(new("Error", path, "Property 'atSeconds' must be a non-negative integer."));
                continue;
            }

            if (at < previousSeconds)
                issues.Add(new("Error", path, "Timeline 'atSeconds' must be sorted in ascending order."));
            else
                previousSeconds = at;

            count++;
        }

        if (count == 0)
            issues.Add(new("Error", MissionBundle, "At least one timeline entry is required."));

        return count;
    }

    public static void MissionRuntime(string json, ICollection<ContentValidationIssueDto> issues)
    {
        if (!TryParseRoot(json, MissionRuntimeBundle, issues, out var root)) return;

        RequiredString(root, "missionId", MissionRuntimeBundle, issues);
        RequiredString(root, "titleKey", MissionRuntimeBundle, issues);
        RequiredString(root, "difficulty", MissionRuntimeBundle, issues);
        RequiredString(root, "runtimeState", MissionRuntimeBundle, issues);
        RequiredString(root, "pressureState", MissionRuntimeBundle, issues);

        var stability = Integer(root, "cityStability", MissionRuntimeBundle, issues);
        if (stability is < 0 or > 100)
            issues.Add(new("Error", MissionRuntimeBundle, "Property 'cityStability' must be between 0 and 100."));

        var incidentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var incidentCount = 0;
        if (TryGetArray(root, "activeIncidents", MissionRuntimeBundle, issues, out var incidents))
        {
            var index = 0;
            foreach (var item in incidents.EnumerateArray())
            {
                var path = $"{MissionRuntimeBundle}:activeIncidents[{index++}]";
                if (item.ValueKind != JsonValueKind.Object)
                {
                    issues.Add(new("Error", path, "Incident entry must be an object."));
                    continue;
                }

                var id = RequiredString(item, "id", path, issues);
                if (id.Length > 0 && !incidentIds.Add(id))
                    issues.Add(new("Error", path, $"Duplicate incident id '{id}'."));

                RequiredString(item, "type", path, issues);
                RequiredString(item, "node", path, issues);
                var priority = RequiredString(item, "priority", path, issues);
                if (priority.Length > 0 && !AllowedSeverities.Contains(priority))
                    issues.Add(new("Error", path, $"Unknown incident priority '{priority}'."));

                if (item.TryGetProperty("assignedUnitId", out var assigned) &&
                    (assigned.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(assigned.GetString())))
                    issues.Add(new("Error", path, "Property 'assignedUnitId' must be a non-empty string when present."));

                incidentCount++;
            }
        }

        if (incidentCount == 0)
            issues.Add(new("Error", MissionRuntimeBundle, "At least one active incident is required for the mission runtime."));

        var unitIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unitCount = 0;
        if (TryGetArray(root, "availableUnits", MissionRuntimeBundle, issues, out var units))
        {
            var index = 0;
            foreach (var item in units.EnumerateArray())
            {
                var path = $"{MissionRuntimeBundle}:availableUnits[{index++}]";
                if (item.ValueKind != JsonValueKind.Object)
                {
                    issues.Add(new("Error", path, "Unit entry must be an object."));
                    continue;
                }

                var id = RequiredString(item, "id", path, issues);
                if (id.Length > 0 && !unitIds.Add(id))
                    issues.Add(new("Error", path, $"Duplicate unit id '{id}'."));

                RequiredString(item, "type", path, issues);
                RequiredString(item, "status", path, issues);
                if (item.TryGetProperty("etaSeconds", out var eta) && (!eta.TryGetInt64(out var etaValue) || etaValue < 0))
                    issues.Add(new("Error", path, "Property 'etaSeconds' must be a non-negative integer."));
                if (item.TryGetProperty("cooldownSeconds", out var cooldown) &&
                    (!cooldown.TryGetInt64(out var cooldownValue) || cooldownValue < 0))
                    issues.Add(new("Error", path, "Property 'cooldownSeconds' must be a non-negative integer."));

                unitCount++;
            }
        }

        if (unitCount == 0)
            issues.Add(new("Error", MissionRuntimeBundle, "At least one available unit is required for the mission runtime."));
    }

    public static int MissionScript(string json, ICollection<ContentValidationIssueDto> issues)
    {
        if (!TryParseRoot(json, MissionScriptBundle, issues, out var root)) return 0;

        RequiredString(root, "missionId", MissionScriptBundle, issues);

        if (!TryGetArray(root, "timeline", MissionScriptBundle, issues, out var timeline)) return 0;

        var count = 0;
        long previousSeconds = long.MinValue;
        var index = 0;
        foreach (var item in timeline.EnumerateArray())
        {
            var path = $"{MissionScriptBundle}:timeline[{index++}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new("Error", path, "Timeline entry must be an object."));
                continue;
            }

            RequiredString(item, "event", path, issues);
            if (!item.TryGetProperty("atSeconds", out var seconds) || !seconds.TryGetInt64(out var at) || at < 0)
            {
                issues.Add(new("Error", path, "Property 'atSeconds' must be a non-negative integer."));
                continue;
            }

            if (at < previousSeconds)
                issues.Add(new("Error", path, "Timeline 'atSeconds' must be sorted in ascending order."));
            else
                previousSeconds = at;

            count++;
        }

        if (count == 0)
            issues.Add(new("Error", MissionScriptBundle, "At least one timeline entry is required."));

        return count;
    }

    private static string Normalize(string bundleKey) => (bundleKey ?? string.Empty).Replace('\\', '/').Trim();

    private static bool TryParseRoot(string json, string source, ICollection<ContentValidationIssueDto> issues, out JsonElement root)
    {
        root = default;
        if (string.IsNullOrWhiteSpace(json))
        {
            issues.Add(new("Error", source, "Content bundle payload is empty."));
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            root = document.RootElement.Clone();
            return true;
        }
        catch (JsonException exception)
        {
            issues.Add(new("Error", source, $"Invalid JSON: {exception.Message}"));
            return false;
        }
    }

    private static bool TryGetArray(
        JsonElement root,
        string property,
        string source,
        ICollection<ContentValidationIssueDto> issues,
        out JsonElement items)
    {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(property, out items) &&
            items.ValueKind == JsonValueKind.Array)
            return true;

        issues.Add(new("Error", source, $"Root property '{property}' must be an array."));
        items = default;
        return false;
    }

    private static string RequiredString(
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

    private static IReadOnlyCollection<string> StringArray(
        JsonElement element,
        string property,
        string path,
        ICollection<ContentValidationIssueDto> issues)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            issues.Add(new("Error", path, $"Property '{property}' must be an array."));
            return [];
        }

        var result = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
                issues.Add(new("Error", path, $"Property '{property}' must contain non-empty strings."));
            else
                result.Add(item.GetString()!);
        }

        return result;
    }

    private static int Integer(JsonElement element, string property, string path, ICollection<ContentValidationIssueDto> issues)
    {
        if (!element.TryGetProperty(property, out var value) || !value.TryGetInt32(out var result))
        {
            issues.Add(new("Error", path, $"Property '{property}' must be an integer."));
            return 0;
        }

        return result;
    }

    private static double Number(JsonElement element, string property, string path, ICollection<ContentValidationIssueDto> issues)
    {
        if (!element.TryGetProperty(property, out var value) || !value.TryGetDouble(out var result))
        {
            issues.Add(new("Error", path, $"Property '{property}' must be a number."));
            return -1;
        }

        return result;
    }
}