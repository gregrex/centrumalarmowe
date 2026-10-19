
using Alarm112.Application.Factories;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Obsługuje tryb QuickPlay: bootstrap danych i natychmiastowe uruchomienie sesji bez pełnego lobby.
/// Używa <see cref="Factories.VerticalSliceFactory"/> do generowania danych sesji vertical-slice.
/// </summary>
public sealed class QuickPlayService : IQuickPlayService
{
    private readonly ISessionStore _sessionStore;

    public QuickPlayService(ISessionStore sessionStore)
    {
        _sessionStore = sessionStore;
    }

    /// <summary>Zwraca dane bootstrap dla trybu QuickPlay (scenariusze, role, konfiguracja).</summary>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>DTO z danymi potrzebnymi do wyświetlenia ekranu wyboru w QuickPlay.</returns>
    public Task<QuickPlayBootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(VerticalSliceFactory.CreateBootstrap());
    }

    /// <summary>Uruchamia sesję QuickPlay z podanymi preferencjami gracza.</summary>
    /// <param name="request">Żądanie startu z preferowaną rolą gracza.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>Snapshot nowo utworzonej sesji gotowy do wyświetlenia w HUD.</returns>
    public Task<SessionSnapshotDto> StartAsync(QuickPlayStartRequestDto request, CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid().ToString("N");
        var snapshot = VerticalSliceFactory.CreateSession(sessionId, request.PreferredRole);
        _sessionStore.Save(snapshot);
        return Task.FromResult(snapshot);
    }

    /// <summary>Pobiera raport po zakończeniu rundy dla podanej sesji.</summary>
    /// <param name="sessionId">Identyfikator zakończonej sesji.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>DTO raportu z wynikami rundy, statystykami graczy i oceną końcową.</returns>
    public Task<SessionReportDto> GetReportAsync(string sessionId, CancellationToken cancellationToken)
    {
        return Task.FromResult(VerticalSliceFactory.CreateReport(sessionId));
    }
}
