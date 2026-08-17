using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// DEV-ONLY: Śledzi finalny handoff do sklepu (Store Compliance, demo package, playtest/release/liveops loop).
/// Nie jest częścią logiki produktowej gry. Może być przeniesiony do DevTools przed wdrożeniem produkcyjnym.
/// </summary>
public interface IFinalHandoffService
{
    Task<FinalHandoffPackDto> GetFinalHandoffPackAsync(CancellationToken cancellationToken);
    Task<StoreComplianceDto> GetStoreComplianceAsync(CancellationToken cancellationToken);
    Task<InternalDemoPackageDto> GetInternalDemoPackageAsync(CancellationToken cancellationToken);
    Task<PlaytestReleaseLiveopsLoopDto> GetPlaytestReleaseLiveopsLoopAsync(CancellationToken cancellationToken);
    Task<ReleaseReadinessV25Dto> GetReleaseReadinessV25Async(CancellationToken cancellationToken);
}
