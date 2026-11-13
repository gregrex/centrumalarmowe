using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Persistence;

public sealed class InMemoryAdminContentWorkflowStore : IAdminContentWorkflowStore
{
    private readonly ConcurrentDictionary<long, AdminContentVersionRecord> _versions = new();
    private long _nextId;

    public Task<IReadOnlyList<AdminContentVersionRecord>> GetVersionsAsync(
        string bundleKey,
        CancellationToken cancellationToken = default)
    {
        var result = _versions.Values
            .Where(version => version.BundleKey.Equals(bundleKey, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(version => version.CreatedAtUtc)
            .ToArray();
        return Task.FromResult<IReadOnlyList<AdminContentVersionRecord>>(result);
    }

    public Task<AdminContentVersionRecord?> GetReleasedVersionAsync(
        string bundleKey,
        CancellationToken cancellationToken = default)
    {
        var released = _versions.Values
            .Where(version => version.BundleKey.Equals(bundleKey, StringComparison.OrdinalIgnoreCase) &&
                              version.LifecycleState.Equals("Released", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(version => version.ReleasedAtUtc ?? version.CreatedAtUtc)
            .FirstOrDefault();
        return Task.FromResult<AdminContentVersionRecord?>(released);
    }

    public Task<long> CreateDraftAsync(string bundleKey, string revision, string payloadJson, string? notes,
        string actor, CancellationToken cancellationToken = default)
    {
        var id = Interlocked.Increment(ref _nextId);
        _versions[id] = new AdminContentVersionRecord(
            id, bundleKey, revision, payloadJson, "Draft", notes, actor,
            DateTimeOffset.UtcNow, null, null, null, null, null);
        return Task.FromResult(id);
    }

    public Task<bool> TransitionAsync(long versionId, string targetState, string actor, string? notes,
        CancellationToken cancellationToken = default)
    {
        if (!_versions.TryGetValue(versionId, out var current)) return Task.FromResult(false);
        var updated = current with
        {
            LifecycleState = targetState,
            Notes = string.IsNullOrWhiteSpace(notes) ? current.Notes : notes,
            ReviewedBy = targetState is "Approved" or "Playtest" ? actor : current.ReviewedBy,
            ReviewedAtUtc = targetState is "Approved" or "Playtest" ? DateTimeOffset.UtcNow : current.ReviewedAtUtc
        };
        _versions[versionId] = updated;
        return Task.FromResult(true);
    }

    public Task<bool> PublishAsync(long versionId, string actor, string? notes,
        CancellationToken cancellationToken = default)
    {
        if (!_versions.TryGetValue(versionId, out var candidate) || candidate.LifecycleState != "Approved")
            return Task.FromResult(false);
        foreach (var pair in _versions.Where(pair =>
                     pair.Value.BundleKey.Equals(candidate.BundleKey, StringComparison.OrdinalIgnoreCase) &&
                     pair.Value.LifecycleState == "Released"))
        {
            _versions[pair.Key] = pair.Value with { LifecycleState = "Archived", ArchivedAtUtc = DateTimeOffset.UtcNow };
        }
        _versions[versionId] = candidate with
        {
            LifecycleState = "Released",
            Notes = string.IsNullOrWhiteSpace(notes) ? candidate.Notes : notes,
            ReleasedBy = actor,
            ReleasedAtUtc = DateTimeOffset.UtcNow
        };
        return Task.FromResult(true);
    }

    public Task<bool> RollbackAsync(long versionId, string actor, string? notes,
        CancellationToken cancellationToken = default)
    {
        if (!_versions.TryGetValue(versionId, out var candidate) || candidate.LifecycleState != "Archived")
            return Task.FromResult(false);
        foreach (var pair in _versions.Where(pair =>
                     pair.Value.BundleKey.Equals(candidate.BundleKey, StringComparison.OrdinalIgnoreCase) &&
                     pair.Value.LifecycleState == "Released"))
        {
            _versions[pair.Key] = pair.Value with { LifecycleState = "Archived", ArchivedAtUtc = DateTimeOffset.UtcNow };
        }
        _versions[versionId] = candidate with
        {
            LifecycleState = "Released",
            Notes = string.IsNullOrWhiteSpace(notes) ? candidate.Notes : notes,
            ReleasedBy = actor,
            ReleasedAtUtc = DateTimeOffset.UtcNow,
            ArchivedAtUtc = null
        };
        return Task.FromResult(true);
    }
}
