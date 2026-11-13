using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

public interface IAdminContentWorkflowStore
{
    Task<IReadOnlyList<AdminContentVersionRecord>> GetVersionsAsync(
        string bundleKey,
        CancellationToken cancellationToken = default);

    Task<AdminContentVersionRecord?> GetReleasedVersionAsync(
        string bundleKey,
        CancellationToken cancellationToken = default);

    Task<long> CreateDraftAsync(
        string bundleKey,
        string revision,
        string payloadJson,
        string? notes,
        string actor,
        CancellationToken cancellationToken = default);

    Task<bool> TransitionAsync(
        long versionId,
        string targetState,
        string actor,
        string? notes,
        CancellationToken cancellationToken = default);

    Task<bool> PublishAsync(
        long versionId,
        string actor,
        string? notes,
        CancellationToken cancellationToken = default);

    Task<bool> RollbackAsync(
        long versionId,
        string actor,
        string? notes,
        CancellationToken cancellationToken = default);
}
