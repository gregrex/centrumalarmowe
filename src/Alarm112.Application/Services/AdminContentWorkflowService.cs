using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Implements the minimal content lifecycle required by the AdminWeb CMS.
/// Drafts are persisted separately from the checked-in file and can only become
/// active after validation, playtest and approval transitions.
/// </summary>
public sealed class AdminContentWorkflowService(
    IContentBundleLoader loader,
    IAdminContentWorkflowStore store,
    AdminScenarioCatalogService scenarioCatalog) : IAdminContentWorkflowService
{
    public const string ScenarioBundle = "config/scenarios.catalog.json";

    private static readonly IReadOnlyDictionary<string, string> AllowedTransitions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Validation"] = "Draft",
            ["Playtest"] = "Validation",
            ["Approved"] = "Playtest"
        };

    public async Task<AdminScenarioWorkflowDto> GetScenarioWorkflowAsync(CancellationToken cancellationToken = default)
    {
        await EnsureBaselineAsync(cancellationToken);
        var versions = await store.GetVersionsAsync(ScenarioBundle, cancellationToken);
        var active = versions.FirstOrDefault(version => version.LifecycleState.Equals("Released", StringComparison.OrdinalIgnoreCase));
        var working = versions.FirstOrDefault(version => version.LifecycleState is "Draft" or "Validation" or "Playtest" or "Approved");
        var validation = await ValidatePayloadAsync(working?.PayloadJson ?? active?.PayloadJson ?? await ReadSourceAsync(cancellationToken), cancellationToken);

        return new AdminScenarioWorkflowDto(
            ScenarioBundle,
            active is null ? null : ToDto(active, includePayload: false),
            working is null ? null : ToDto(working, includePayload: true),
            versions.Select(version => ToDto(version, includePayload: false)).ToArray(),
            validation.Issues);
    }

    public async Task<(long? VersionId, AdminScenarioCatalogDto Validation)> CreateScenarioDraftAsync(
        AdminScenarioDraftRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var payload = request.PayloadJson ?? string.Empty;
        var validation = await ValidatePayloadAsync(payload, cancellationToken);
        if (string.IsNullOrWhiteSpace(payload) || !IsValidJson(payload))
            return (null, validation);

        var actor = NormalizeActor(request.Actor);
        var revision = RevisionOf(payload);
        var id = await store.CreateDraftAsync(ScenarioBundle, revision, payload, NormalizeNotes(request.Notes), actor, cancellationToken);
        return (id, validation);
    }

    public async Task<bool> TransitionScenarioAsync(long versionId, string targetState,
        AdminContentTransitionRequestDto request, CancellationToken cancellationToken = default)
    {
        if (!AllowedTransitions.TryGetValue(targetState, out var expectedState)) return false;
        var versions = await store.GetVersionsAsync(ScenarioBundle, cancellationToken);
        var version = versions.FirstOrDefault(item => item.Id == versionId);
        if (version is null || !version.LifecycleState.Equals(expectedState, StringComparison.OrdinalIgnoreCase)) return false;

        var validation = await ValidatePayloadAsync(version.PayloadJson, cancellationToken);
        if (targetState.Equals("Validation", StringComparison.OrdinalIgnoreCase) && !validation.IsValid) return false;
        if (targetState is "Playtest" or "Approved")
        {
            if (!validation.IsValid) return false;
        }

        return await store.TransitionAsync(versionId, targetState, NormalizeActor(request.Actor),
            NormalizeNotes(request.Notes), cancellationToken);
    }

    public async Task<bool> PublishScenarioAsync(long versionId, AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var versions = await store.GetVersionsAsync(ScenarioBundle, cancellationToken);
        var version = versions.FirstOrDefault(item => item.Id == versionId);
        if (version is null || !version.LifecycleState.Equals("Approved", StringComparison.OrdinalIgnoreCase)) return false;
        var validation = await ValidatePayloadAsync(version.PayloadJson, cancellationToken);
        if (!validation.IsValid) return false;
        return await store.PublishAsync(versionId, NormalizeActor(request.Actor), NormalizeNotes(request.Notes), cancellationToken);
    }

    public async Task<bool> RollbackScenarioAsync(long versionId, AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var versions = await store.GetVersionsAsync(ScenarioBundle, cancellationToken);
        var version = versions.FirstOrDefault(item => item.Id == versionId);
        if (version is null || !version.LifecycleState.Equals("Archived", StringComparison.OrdinalIgnoreCase)) return false;
        var validation = await ValidatePayloadAsync(version.PayloadJson, cancellationToken);
        if (!validation.IsValid) return false;
        return await store.RollbackAsync(versionId, NormalizeActor(request.Actor), NormalizeNotes(request.Notes), cancellationToken);
    }

    private async Task EnsureBaselineAsync(CancellationToken cancellationToken)
    {
        var versions = await store.GetVersionsAsync(ScenarioBundle, cancellationToken);
        if (versions.Any(version => version.LifecycleState.Equals("Released", StringComparison.OrdinalIgnoreCase))) return;

        var payload = await ReadSourceAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(payload) || !IsValidJson(payload)) return;
        var validation = await ValidatePayloadAsync(payload, cancellationToken);
        if (!validation.IsValid) return;

        var id = await store.CreateDraftAsync(ScenarioBundle, RevisionOf(payload), payload, "Initial checked-in content baseline", "system", cancellationToken);
        if (!await store.TransitionAsync(id, "Validation", "system", "Baseline validation", cancellationToken)) return;
        if (!await store.TransitionAsync(id, "Playtest", "system", "Baseline playtest gate", cancellationToken)) return;
        if (!await store.TransitionAsync(id, "Approved", "system", "Baseline approval", cancellationToken)) return;
        await store.PublishAsync(id, "system", "Initial checked-in content release", cancellationToken);
    }

    private async Task<AdminScenarioCatalogDto> ValidatePayloadAsync(string payload, CancellationToken cancellationToken)
        => await scenarioCatalog.ValidateAsync(payload, cancellationToken);

    private async Task<string> ReadSourceAsync(CancellationToken cancellationToken)
    {
        var path = Path.Combine(loader.DataRoot, "config", "scenarios.catalog.json");
        return File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : string.Empty;
    }

    private static AdminContentVersionDto ToDto(AdminContentVersionRecord version, bool includePayload) => new(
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
