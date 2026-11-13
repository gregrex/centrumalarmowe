using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Uzupełnia konteksty reklam o uprawnienia z monetyzacji. Bez tego elementy reklam
/// nie mają autorytatywnego źródła informacji, czy użytkownik wykupił brak reklam.
/// </summary>
public interface IEntitlementContextService
{
    /// <summary>Ustawia flagi płatne/bez reklam na podstawie aktywnych uprawnień podmiotu.</summary>
    Task<RewardedAdViewerContext> ApplyToRewardedAdViewerAsync(
        RewardedAdViewerContext viewer,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// To samo dla kontekstu reklam webowych. Ten kontekst nie nosi tozsamosci, wiec
    /// subject musi podac warstwa transportu (panel lub strona z sesja gracza).
    /// </summary>
    Task<AdsViewerContext> ApplyToAdsViewerAsync(
        string? subjectId,
        AdsViewerContext viewer,
        CancellationToken cancellationToken = default);
}
