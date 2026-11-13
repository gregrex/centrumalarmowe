using System.Security.Cryptography;
using System.Text;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Builds the validated AdminWeb operations view. Schema rules live in
/// <see cref="ContentBundleSchemaRules"/> so the CMS workflow gates and this read view agree.
/// The Released CMS version wins over the checked-in file; this service never writes or publishes.
/// </summary>
public sealed class AdminOperationsCatalogService(
    IContentBundleLoader loader,
    IAdminContentWorkflowStore? workflowStore = null) : IAdminOperationsCatalogService
{
    public async Task<AdminOperationsCatalogDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var issues = new List<ContentValidationIssueDto>();
        var sourceJson = new List<string>();

        var incidentTypes = await ReadBundleAsync(
            ContentBundleSchemaRules.IncidentTypeBundle,
            sourceJson,
            issues,
            cancellationToken,
            json => ContentBundleSchemaRules.IncidentTypes(json, issues));

        var actions = await ReadBundleAsync(
            ContentBundleSchemaRules.IncidentActionBundle,
            sourceJson,
            issues,
            cancellationToken,
            json => ContentBundleSchemaRules.IncidentActions(json, issues));

        var roles = await ReadBundleAsync(
            ContentBundleSchemaRules.RoleBundle,
            sourceJson,
            issues,
            cancellationToken,
            json => ContentBundleSchemaRules.Roles(json, issues));

        var botProfiles = await ReadBundleAsync(
            ContentBundleSchemaRules.BotProfileBundle,
            sourceJson,
            issues,
            cancellationToken,
            json => ContentBundleSchemaRules.BotProfiles(json, issues));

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

    private async Task<IReadOnlyList<T>> ReadBundleAsync<T>(
        string bundleKey,
        ICollection<string> sourceJson,
        ICollection<ContentValidationIssueDto> issues,
        CancellationToken cancellationToken,
        Func<string, IReadOnlyList<T>> parse)
    {
        var json = await ReadPayloadAsync(bundleKey, issues, cancellationToken);
        if (json is null)
            return [];

        sourceJson.Add(json);
        return parse(json);
    }

    private async Task<string?> ReadPayloadAsync(
        string bundleKey,
        ICollection<ContentValidationIssueDto> issues,
        CancellationToken cancellationToken)
    {
        if (workflowStore is not null)
        {
            try
            {
                var released = (await workflowStore.GetVersionsAsync(bundleKey, cancellationToken))
                    .FirstOrDefault(version => version.LifecycleState.Equals("Released", StringComparison.OrdinalIgnoreCase));
                if (released is not null && !string.IsNullOrWhiteSpace(released.PayloadJson))
                    return released.PayloadJson;
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException)
            {
                // A broken workflow store must not hide the checked-in content view.
            }
        }

        var filePath = Path.Combine(loader.DataRoot, bundleKey.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(filePath))
        {
            issues.Add(new("Error", bundleKey, "Content bundle file is missing."));
            return null;
        }

        try
        {
            return await File.ReadAllTextAsync(filePath, cancellationToken);
        }
        catch (IOException exception)
        {
            issues.Add(new("Error", bundleKey, $"Could not read bundle: {exception.Message}"));
            return null;
        }
    }
}