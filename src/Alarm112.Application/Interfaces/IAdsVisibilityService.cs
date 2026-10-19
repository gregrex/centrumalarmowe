using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>Jedno centralne miejsce decyzji o renderowaniu reklam webowych.</summary>
public interface IAdsVisibilityService
{
    Task<bool> ShouldShowAdsAsync(
        AdsViewerContext viewer,
        AdsPageContext page,
        CancellationToken cancellationToken = default);
}
