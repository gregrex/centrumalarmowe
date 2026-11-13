using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Implements the content lifecycle required by the AdminWeb CMS. Drafts are persisted
/// separately from the checked-in files and only become active after validation, playtest
/// and approval transitions. Scenarios and schema bundles (events, actions, bots, missions, mission runtime, mission script) share
/// the same gate pipeline; only the validation rules differ per entity.
/// </summary>
public sealed class AdminContentWorkflowService(
    IContentBundleLoader loader,
    IAdminContentWorkflowStore store,
    AdminScenarioCatalogService scenarioCatalog) : IAdminContentWorkflowService
{
    public const string ScenarioBundle = "config/scenarios.catalog.json";

    public static readonly IReadOnlyDictionary<string, AdminContentBundleDefinition> Bundles =
        new Dictionary<string, AdminContentBundleDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["scenarios"] = new("scenarios", ScenarioBundle, "config/scenarios.catalog.json", true),
            ["events"] = new("events", ContentBundleSchemaRules.IncidentTypeBundle, ContentBundleSchemaRules.IncidentTypeBundle, false),
            ["actions"] = new("actions", ContentBundleSchemaRules.IncidentActionBundle, ContentBundleSchemaRules.IncidentActionBundle, false),
            ["bots"] = new("bots", ContentBundleSchemaRules.BotProfileBundle, ContentBundleSchemaRules.BotProfileBundle, false),
            ["missions"] = new("missions", ContentBundleSchemaRules.MissionBundle, ContentBundleSchemaRules.MissionBundle, false),
            ["mission-runtime"] = new("mission-runtime", ContentBundleSchemaRules.MissionRuntimeBundle, ContentBundleSchemaRules.MissionRuntimeBundle, false),
            ["mission-script"] = new("mission-script", ContentBundleSchemaRules.MissionScriptBundle, ContentBundleSchemaRules.MissionScriptBundle, false)
        };

    private static readonly IReadOnlyDictionary<string, string> AllowedTransitions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Validation"] = "Draft",
            ["Playtest"] = "Validation",
            ["Approved"] = "Playtest"
        };

    public static bool IsKnownEntity(string? entity) => entity is not null && Bundles.ContainsKey(entity);

    public async Task<AdminScenarioWorkflowDto> GetScenarioWorkflowAsync(CancellationToken cancellationToken = default)
    {
        var definition = Bundles["scenarios"];
        await EnsureBaselineAsync(definition, cancellationToken);
        var versions = await store.GetVersionsAsync(definition.BundleKey, cancellationToken);
        var active = FindReleased(versions);
        var working = FindWorking(versions);
        var validation = await scenarioCatalog.ValidateAsync(
            working?.PayloadJson ?? active?.PayloadJson ?? await ReadSourceAsync(definition, cancellationToken),
            cancellationToken);

        return new AdminScenarioWorkflowDto(
            definition.BundleKey,
            ToDto(active, includePayload: false),
            ToDto(working, includePayload: true),
            versions.Select(version => ToDto(version, includePayload: false)!).ToArray(),
            validation.Issues);
    }

    public async Task<(long? VersionId, AdminScenarioCatalogDto Validation)> CreateScenarioDraftAsync(
        AdminScenarioDraftRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var definition = Bundles["scenarios"];
        var payload = request.PayloadJson ?? string.Empty;
        var validation = await scenarioCatalog.ValidateAsync(payload, cancellationToken);
        if (string.IsNullOrWhiteSpace(payload) || !IsValidJson(payload))
            return (null, validation);

        var actor = NormalizeActor(request.Actor);
        var revision = RevisionOf(payload);
        var id = await store.CreateDraftAsync(definition.BundleKey, revision, payload, NormalizeNotes(request.Notes), actor, cancellationToken);
        return (id, validation);
    }

    public Task<bool> TransitionScenarioAsync(long versionId, string targetState,
        AdminContentTransitionRequestDto request, CancellationToken cancellationToken = default)
        => TransitionBundleAsync("scenarios", versionId, targetState, request, cancellationToken);

    public Task<bool> PublishScenarioAsync(long versionId, AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default)
        => PublishBundleAsync("scenarios", versionId, request, cancellationToken);

    public Task<bool> RollbackScenarioAsync(long versionId, AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default)
        => RollbackBundleAsync("scenarios", versionId, request, cancellationToken);

    public async Task<AdminContentWorkflowDto> GetBundleWorkflowAsync(string entity, CancellationToken cancellationToken = default)
    {
        var definition = RequireBundle(entity);
        await EnsureBaselineAsync(definition, cancellationToken);
        var versions = await store.GetVersionsAsync(definition.BundleKey, cancellationToken);
        var active = FindReleased(versions);
        var working = FindWorking(versions);
        var validation = await ValidateForEntityAsync(definition,
            working?.PayloadJson ?? active?.PayloadJson ?? await ReadSourceAsync(definition, cancellationToken),
            cancellationToken);

        return new AdminContentWorkflowDto(
            definition.BundleKey,
            ToDto(active, includePayload: active is not null),
            ToDto(working, includePayload: true),
            versions.Select(version => ToDto(version, includePayload: false)!).ToArray(),
            validation.Issues);
    }

    public async Task<(long? VersionId, ContentValidationResultDto Validation)> CreateBundleDraftAsync(
        string entity,
        AdminContentDraftRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var definition = RequireBundle(entity);
        var payload = request.PayloadJson ?? string.Empty;
        if (string.IsNullOrWhiteSpace(payload) || !IsValidJson(payload))
            return (null, await ValidateForEntityAsync(definition, payload, cancellationToken));

        var validation = await ValidateForEntityAsync(definition, payload, cancellationToken);
        var actor = NormalizeActor(request.Actor);
        var id = await store.CreateDraftAsync(definition.BundleKey, RevisionOf(payload), payload, NormalizeNotes(request.Notes), actor, cancellationToken);
        return (id, validation);
    }

    public async Task<bool> TransitionBundleAsync(string entity, long versionId, string targetState,
        AdminContentTransitionRequestDto request, CancellationToken cancellationToken = default)
    {
        var definition = RequireBundle(entity);
        if (!AllowedTransitions.TryGetValue(targetState, out var expectedState)) return false;
        var versions = await store.GetVersionsAsync(definition.BundleKey, cancellationToken);
        var version = versions.FirstOrDefault(item => item.Id == versionId);
        if (version is null || !version.LifecycleState.Equals(expectedState, StringComparison.OrdinalIgnoreCase)) return false;

        var validation = await ValidateForEntityAsync(definition, version.PayloadJson, cancellationToken);
        if (!validation.IsValid) return false;

        return await store.TransitionAsync(versionId, targetState, NormalizeActor(request.Actor),
            NormalizeNotes(request.Notes), cancellationToken);
    }

    public async Task<bool> PublishBundleAsync(string entity, long versionId, AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var definition = RequireBundle(entity);
        var versions = await store.GetVersionsAsync(definition.BundleKey, cancellationToken);
        var version = versions.FirstOrDefault(item => item.Id == versionId);
        if (version is null || !version.LifecycleState.Equals("Approved", StringComparison.OrdinalIgnoreCase)) return false;
        var validation = await ValidateForEntityAsync(definition, version.PayloadJson, cancellationToken);
        if (!validation.IsValid) return false;
        return await store.PublishAsync(versionId, NormalizeActor(request.Actor), NormalizeNotes(request.Notes), cancellationToken);
    }

    public async Task<bool> RollbackBundleAsync(string entity, long versionId, AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var definition = RequireBundle(entity);
        var versions = await store.GetVersionsAsync(definition.BundleKey, cancellationToken);
        var version = versions.FirstOrDefault(item => item.Id == versionId);
        if (version is null || !version.LifecycleState.Equals("Archived", StringComparison.OrdinalIgnoreCase)) return false;
        var validation = await ValidateForEntityAsync(definition, version.PayloadJson, cancellationToken);
        if (!validation.IsValid) return false;
        return await store.RollbackAsync(versionId, NormalizeActor(request.Actor), NormalizeNotes(request.Notes), cancellationToken);
    }

    private static AdminContentBundleDefinition RequireBundle(string? entity)
        => entity is not null && Bundles.TryGetValue(entity, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Unknown CMS content entity '{entity}'. Known entities: scenarios, events, actions, bots, missions, mission-runtime, mission-script.");

    private static AdminContentVersionRecord? FindReleased(IReadOnlyList<AdminContentVersionRecord> versions)
        => versions.FirstOrDefault(version => version.LifecycleState.Equals("Released", StringComparison.OrdinalIgnoreCase));

    private static AdminContentVersionRecord? FindWorking(IReadOnlyList<AdminContentVersionRecord> versions)
        => versions.FirstOrDefault(version => version.LifecycleState is "Draft" or "Validation" or "Playtest" or "Approved");

    private async Task EnsureBaselineAsync(AdminContentBundleDefinition definition, CancellationToken cancellationToken)
    {
        var versions = await store.GetVersionsAsync(definition.BundleKey, cancellationToken);
        if (versions.Any(version => version.LifecycleState.Equals("Released", StringComparison.OrdinalIgnoreCase))) return;

        var payload = await ReadSourceAsync(definition, cancellationToken);
        if (string.IsNullOrWhiteSpace(payload) || !IsValidJson(payload)) return;
        var validation = await ValidateForEntityAsync(definition, payload, cancellationToken);
        if (!validation.IsValid) return;

        var id = await store.CreateDraftAsync(definition.BundleKey, RevisionOf(payload), payload, "Initial checked-in content baseline", "system", cancellationToken);
        if (!await store.TransitionAsync(id, "Validation", "system", "Baseline validation", cancellationToken)) return;
        if (!await store.TransitionAsync(id, "Playtest", "system", "Baseline playtest gate", cancellationToken)) return;
        if (!await store.TransitionAsync(id, "Approved", "system", "Baseline approval", cancellationToken)) return;
        await store.PublishAsync(id, "system", "Initial checked-in content release", cancellationToken);
    }

    private async Task<ContentValidationResultDto> ValidateForEntityAsync(
        AdminContentBundleDefinition definition, string payload, CancellationToken cancellationToken)
    {
        if (definition.IsScenario)
        {
            var catalog = await scenarioCatalog.ValidateAsync(payload, cancellationToken);
            return new ContentValidationResultDto(catalog.IsValid, catalog.Issues);
        }

        return ContentBundleSchemaRules.Validate(definition.BundleKey, payload);
    }

    private async Task<string> ReadSourceAsync(AdminContentBundleDefinition definition, CancellationToken cancellationToken)
    {
        var path = Path.Combine(loader.DataRoot, definition.SourceRelativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : string.Empty;
    }

    private static AdminContentVersionDto? ToDto(AdminContentVersionRecord? version, bool includePayload) => version is null
        ? null
        : new AdminContentVersionDto(
            version.Id,
            version.BundleKey,
            version.Revision,
            version.LifecycleState,
            version.Notes,
            version.CreatedBy,
            version.CreatedAtUtc,
            version.ReviewedBy,
            version.ReviewedAtUtc,
            version.ReleasedBy,
            version.ReleasedAtUtc,
            version.ArchivedAtUtc,
            includePayload ? version.PayloadJson : null);

    private static string RevisionOf(string payload)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant()[..12];

    private static bool IsValidJson(string payload)
    {
        try
        {
            using var _ = JsonDocument.Parse(payload);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string NormalizeActor(string? actor)
        => string.IsNullOrWhiteSpace(actor) ? "admin" : actor.Trim()[..Math.Min(actor.Trim().Length, 120)];

    private static string? NormalizeNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return null;
        var trimmed = notes.Trim();
        return trimmed[..Math.Min(trimmed.Length, 2000)];
    }
}