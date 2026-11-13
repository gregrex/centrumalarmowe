using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface IAdminContentWorkflowService
{
    Task<AdminScenarioWorkflowDto> GetScenarioWorkflowAsync(CancellationToken cancellationToken = default);

    Task<(long? VersionId, AdminScenarioCatalogDto Validation)> CreateScenarioDraftAsync(
        AdminScenarioDraftRequestDto request,
        CancellationToken cancellationToken = default);

    Task<bool> TransitionScenarioAsync(
        long versionId,
        string targetState,
        AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default);

    Task<bool> PublishScenarioAsync(
        long versionId,
        AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default);

    Task<bool> RollbackScenarioAsync(
        long versionId,
        AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default);

    Task<AdminContentWorkflowDto> GetBundleWorkflowAsync(
        string entity,
        CancellationToken cancellationToken = default);

    Task<(long? VersionId, ContentValidationResultDto Validation)> CreateBundleDraftAsync(
        string entity,
        AdminContentDraftRequestDto request,
        CancellationToken cancellationToken = default);

    Task<bool> TransitionBundleAsync(
        string entity,
        long versionId,
        string targetState,
        AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default);

    Task<bool> PublishBundleAsync(
        string entity,
        long versionId,
        AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default);

    Task<bool> RollbackBundleAsync(
        string entity,
        long versionId,
        AdminContentTransitionRequestDto request,
        CancellationToken cancellationToken = default);
}