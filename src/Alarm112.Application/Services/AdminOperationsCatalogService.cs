using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Builds a validated read-only view for the AdminWeb operations catalog.
/// Source JSON remains the content authority; this service never writes or publishes it.
/// </summary>
public sealed class AdminOperationsCatalogService(IContentBundleLoader loader) : IAdminOperationsCatalogService
{
    private static readonly HashSet<string> AllowedSeverities = new(StringComparer.OrdinalIgnoreCase)
        { "Low", "Medium", "High", "Critical" };

    public async Task<AdminOperationsCatalogDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var issues = new List<ContentValidationIssueDto>();
        var sourceJson = new List<string>();
        var incidentTypes = new List<AdminIncidentTypeDto>();
        var actions = new List<AdminIncidentActionDto>();
        var roles = new List<AdminRoleDto>();
        var botProfiles = new List<AdminBotProfileDto>();

        await ReadBundleAsync(
            Path.Combine(loader.DataRoot, "content", "incident-type-catalog.v2.json"),
            "content/incident-type-catalog.v2.json",
            sourceJson,
            issues,
            cancellationToken,
            document => ParseIncidentTypes(document.RootElement, incidentTypes, issues));

        await ReadBundleAsync(
            Path.Combine(loader.DataRoot, "content", "incident-actions.v1.json"),
            "content/incident-actions.v1.json",
            sourceJson,
            issues,
            cancellationToken,
            document => ParseActions(document.RootElement, actions, issues));

        await ReadBundleAsync(
            Path.Combine(loader.DataRoot, "config", "roles.json"),
            "config/roles.json",
            sourceJson,
            issues,
            cancellationToken,
            document => ParseRoles(document.RootElement, roles, issues));

        await ReadBundleAsync(
            Path.Combine(loader.DataRoot, "config", "bot_profiles.json"),
            "config/bot_profiles.json",
            sourceJson,
            issues,
            cancellationToken,
            document => ParseBotProfiles(document.RootElement, botProfiles, issues));

        var revision = sourceJson.Count == 0
            ? "unavailable"
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", sourceJson))))
                .ToLowerInvariant()[..12];
        var isValid = !issues.Any(issue => issue.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase));

        return new AdminOperationsCatalogDto(
            revision,
            isValid ? "released" : "invalid",
            DateTimeOffset.UtcNow,
            isValid,
            incidentTypes,
            actions,
            roles,
            botProfiles,
            issues);
    }

    private static async Task ReadBundleAsync(
        string filePath,
        string source,
        ICollection<string> sourceJson,
        ICollection<ContentValidationIssueDto> issues,
        CancellationToken cancellationToken,
        Action<JsonDocument> parse)
    {
        if (!File.Exists(filePath))
        {
            issues.Add(new("Error", source, "Content bundle file is missing."));
            return;
        }

        try
        {
            var json = await File.ReadAllTextAsync(filePath, cancellationToken);
            using var document = JsonDocument.Parse(json);
            sourceJson.Add(json);
            parse(document);
        }
        catch (JsonException exception)
        {
            issues.Add(new("Error", source, $"Invalid JSON: {exception.Message}"));
        }
        catch (IOException exception)
        {
            issues.Add(new("Error", source, $"Could not read bundle: {exception.Message}"));
        }
    }

    private static void ParseIncidentTypes(
        JsonElement root,
        ICollection<AdminIncidentTypeDto> output,
        ICollection<ContentValidationIssueDto> issues)
    {
        const string source = "content/incident-type-catalog.v2.json";
        if (!TryGetArray(root, "incidents", source, issues, out var items)) return;
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{source}:incidents[{index++}]";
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
    }

    private static void ParseActions(
        JsonElement root,
        ICollection<AdminIncidentActionDto> output,
        ICollection<ContentValidationIssueDto> issues)
    {
        const string source = "content/incident-actions.v1.json";
        if (!TryGetArray(root, "actions", source, issues, out var items)) return;
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{source}:actions[{index++}]";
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
    }

    private static void ParseRoles(
        JsonElement root,
        ICollection<AdminRoleDto> output,
        ICollection<ContentValidationIssueDto> issues)
    {
        const string source = "config/roles.json";
        if (!TryGetArray(root, "roles", source, issues, out var items)) return;
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{source}:roles[{index++}]";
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
    }

    private static void ParseBotProfiles(
        JsonElement root,
        ICollection<AdminBotProfileDto> output,
        ICollection<ContentValidationIssueDto> issues)
    {
        const string source = "config/bot_profiles.json";
        if (!TryGetArray(root, "profiles", source, issues, out var items)) return;
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var path = $"{source}:profiles[{index++}]";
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
            if (cooldown is < 100 or > 60000)
                issues.Add(new("Error", path, "cooldownMs must be between 100 and 60000."));
            if (risk is < 0 or > 1)
                issues.Add(new("Error", path, "riskTolerance must be between 0 and 1."));
            if (id.Length > 0 && style.Length > 0 && cooldown is >= 100 and <= 60000 && risk is >= 0 and <= 1)
                output.Add(new(id, style, cooldown, risk));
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
