
using Alarm112.Application.Factories;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;
using System.Text.Json;

namespace Alarm112.Application.Services;

/// <summary>
/// Obsługuje tryb QuickPlay: bootstrap danych i natychmiastowe uruchomienie sesji bez pełnego lobby.
/// Używa <see cref="Factories.VerticalSliceFactory"/> do generowania danych sesji vertical-slice.
/// </summary>
public sealed class QuickPlayService : IQuickPlayService
{
    private readonly ISessionStore _sessionStore;
    private readonly IContentBundleLoader _contentBundleLoader;

    public QuickPlayService(ISessionStore sessionStore, IContentBundleLoader contentBundleLoader)
    {
        _sessionStore = sessionStore;
        _contentBundleLoader = contentBundleLoader;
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
    public async Task<SessionReportDto> GetReportAsync(string sessionId, CancellationToken cancellationToken)
    {
        var snapshot = _sessionStore.TryGet(sessionId);
        if (snapshot is null)
        {
            return VerticalSliceFactory.CreateReport(sessionId);
        }

        var thresholds = SessionReportGrader.ResolveThresholds(await LoadGradingConfigAsync(cancellationToken));
        var grade = SessionReportGrader.Grade(snapshot.Incidents, snapshot.Units, thresholds);

        // Bazowe pola narracyjne i ciśnienie zostają z raportu vertical-slice (brak telemetrii czasowej rundy - punkt integracji).
        var baseline = VerticalSliceFactory.CreateReport(sessionId);
        var metrics = baseline.Metrics
            .Select(metric => metric.MetricId switch
            {
                "metric.incidents.resolved" => metric with { Value = grade.Resolved.ToString() },
                "metric.incidents.failed" => metric with { Value = grade.Failed.ToString() },
                "metric.incidents.escalated" => metric with { Value = grade.Escalated.ToString() },
                "metric.incidents.sla_breaches" => metric with { Value = grade.SlaBreaches.ToString() },
                _ => metric
            })
            .ToList();

        return baseline with { Grade = grade.Letter, Metrics = metrics };
    }

    private async Task<RoundGradingConfigJson?> LoadGradingConfigAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _contentBundleLoader.LoadConfigAsync<RoundGradingConfigJson>("round_grading.json", cancellationToken);
        }
        catch (Exception ex) when (ex is FileNotFoundException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
