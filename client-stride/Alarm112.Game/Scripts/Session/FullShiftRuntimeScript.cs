using Alarm112.Contracts;
using Alarm112.Game.Scripts.Network;
using Alarm112.Game.Scripts.Session;
using Stride.Core;
using Stride.Engine;

namespace Alarm112.Game.Scripts.Session;

/// <summary>
/// Pętla pełnego dyżuru po stronie klienta (docs/implementation/75_FULL_SHIFT_RUNTIME.md):
/// uruchamia dyżur przez REST, tyka fale zdarzeń w kadencji <see cref="FullShiftClientModel.DefaultTickIntervalSeconds"/>
/// i po zakończeniu ciągnie raport. Stan i eventy mieszka w <see cref="FullShiftClientModel"/>
/// (silnikowo niezależny, pokryty testami); ten skrypt jest tylko cienką pętlą Stride.
/// Attach once to the GameManager entity; HUD subskrybuje eventy modelu.
/// </summary>
[DataContract("FullShiftRuntimeScript")]
[ComponentCategory("112 - Session")]
public class FullShiftRuntimeScript : AsyncScript
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    /// <summary>Bazowy adres API (kanał /api/v1/full-shift/...); pusty = błąd startu.</summary>
    [DataMember(10)] public string ApiBaseUrl = "https://api.centrumalarmowe.gbcom.pl";

    /// <summary>Id dyżuru z data/config/full_shift.json; pusty = domyślny serwerowy.</summary>
    [DataMember(20)] public string ShiftId = string.Empty;

    /// <summary>Kadencja ticka w sekundach (zabezpieczona w modelu, minimum 1 s).</summary>
    [DataMember(30)] public int TickIntervalSeconds = FullShiftClientModel.DefaultTickIntervalSeconds;

    // ── Public ────────────────────────────────────────────────────────────────
    /// <summary>Model kliencki dyżuru — HUD subskrybuje jego eventy i czyta jego stan.</summary>
    public FullShiftClientModel Model { get; } = new();

    /// <summary>Ostatni błąd REST (null = brak); HUD może go pokazać jako toast.</summary>
    public string? LastError { get; private set; }

    // ── Private ───────────────────────────────────────────────────────────────
    private readonly CancellationTokenSource _cts = new();
    private IFullShiftApiClient _api = null!;
    private DateTimeOffset _nextTickAt;

    public override async Task Execute()
    {
        if (string.IsNullOrWhiteSpace(ApiBaseUrl))
        {
            LastError = "full_shift.api_base_url_missing";
            return;
        }

        _api = new HttpFullShiftApiClient(new System.Net.Http.HttpClient { BaseAddress = new Uri(ApiBaseUrl) });
        Model.OnStarted += _ => _nextTickAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(1, TickIntervalSeconds));

        while (!_cts.IsCancellationRequested)
        {
            await Script.NextFrame();

            if (Model.SessionId is null || Model.IsCompleted ||
                DateTimeOffset.UtcNow < _nextTickAt)
            {
                continue;
            }

            _nextTickAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(1, TickIntervalSeconds));
            try
            {
                var tick = await _api.TickAsync(Model.SessionId, _cts.Token);
                if (tick is null)
                {
                    LastError = "full_shift.tick_failed";
                    continue;
                }

                Model.ApplyTick(tick);

                if (Model.IsCompleted && Model.Report is null)
                {
                    var report = await _api.GetReportAsync(Model.SessionId, _cts.Token);
                    if (report is not null)
                    {
                        Model.AttachReport(report);
                    }
                }
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
                break;
            }
            catch (HttpRequestException)
            {
                LastError = "full_shift.network_error";
            }
        }
    }

    /// <summary>Uruchamia dyżur z menu HUDu; zwraca false gdy start nie powiódł się.</summary>
    public async Task<bool> StartShiftAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ApiBaseUrl))
        {
            LastError = "full_shift.api_base_url_missing";
            return false;
        }

        _api ??= new HttpFullShiftApiClient(new System.Net.Http.HttpClient { BaseAddress = new Uri(ApiBaseUrl) });
        try
        {
            var shiftId = string.IsNullOrWhiteSpace(ShiftId) ? null : ShiftId;
            var result = await _api.StartAsync(shiftId, cancellationToken);
            if (result is null)
            {
                LastError = "full_shift.start_failed";
                return false;
            }

            LastError = null;
            Model.ApplyStart(result);
            return true;
        }
        catch (HttpRequestException)
        {
            LastError = "full_shift.network_error";
            return false;
        }
    }

    public override void Cancel()
    {
        _cts.Cancel();
        base.Cancel();
    }
}
