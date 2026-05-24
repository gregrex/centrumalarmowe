using System;
using System.Collections;
using System.Net.Http;
using Alarm112.Client.Runtime.Networking;
using UnityEngine;

namespace Alarm112.Client.Session;

/// <summary>
/// Orchestruje showcase demo: Operator przyjmuje incydent → eskaluje →
/// Dispatcher dysponuje jednostkę → wyświetla wynik → escalacja jeśli potrzeba.
/// Flow: Idle → OperatorReceiving → OperatorEscalating → DispatcherAssigning → OutcomeDisplay → Done
///
/// Tryb live: jeśli _useLiveApi=true tworzy sesję na backendzie i woła POST /dispatch-action.
/// Tryb offline: używa lokalnego mock JSON — zawsze działa bez sieci.
/// </summary>
public sealed class OperatorDispatcherShowcaseController : MonoBehaviour
{
    [SerializeField] private string _apiBaseUrl = Alarm112ApiClient.ProductionBaseUrl;
    [SerializeField] private float _stepDelaySeconds = 1.5f;
    [SerializeField] private bool _useLiveApi = true;

    public string CurrentStep { get; private set; } = "Idle";
    public bool IsRunning { get; private set; }
    public string LastOutcome { get; private set; } = string.Empty;
    public string LiveSessionId { get; private set; } = string.Empty;

    private readonly Alarm112.Client.Runtime.UI.Huds.OperatorHudController _operatorHud = new();
    private readonly Alarm112.Client.Runtime.UI.Huds.DispatcherHudController _dispatcherHud = new();

    public void StartShowcaseLoop()
    {
        if (IsRunning) return;
        Debug.Log("[ShowcaseController] Uruchamiam flow Operator + Dispatcher...");
        StartCoroutine(RunShowcaseFlow());
    }

    public void StopShowcaseLoop()
    {
        StopAllCoroutines();
        IsRunning = false;
        CurrentStep = "Idle";
    }

    private IEnumerator RunShowcaseFlow()
    {
        IsRunning = true;

        // ── Krok 1 — Operator: pusty HUD ─────────────────────────────────────
        CurrentStep = "OperatorReceiving";
        Debug.Log("[Operator] Oczekuję na incydenty...");
        yield return new WaitForSeconds(_stepDelaySeconds);

        // ── Krok 2 — Pobierz snapshot (live API lub mock) ────────────────────
        var sessionId = "showcase-offline";
        var demoJson = BuildDemoSnapshotJson(sessionId);

        if (_useLiveApi)
        {
            yield return FetchLiveSessionCoroutine(result =>
            {
                if (!string.IsNullOrEmpty(result.sessionId))
                {
                    sessionId = result.sessionId;
                    LiveSessionId = sessionId;
                    demoJson = result.json;
                    Debug.Log($"[ShowcaseController] Live sesja: {sessionId}");
                }
                else
                {
                    Debug.LogWarning("[ShowcaseController] Nie udało się pobrać sesji — używam mock.");
                }
            });
        }

        _operatorHud.BindSnapshot(demoJson);
        _dispatcherHud.BindSnapshot(demoJson);
        Debug.Log($"[Operator] Stan HUD: {_operatorHud.State}, " +
                  $"incydenty_oczekujące={_operatorHud.PendingIncidentCount}, " +
                  $"alerty_krytyczne={_operatorHud.CriticalAlertCount}");
        yield return new WaitForSeconds(_stepDelaySeconds);

        // ── Krok 3 — Operator: eskaluje najważniejszy incydent ───────────────
        CurrentStep = "OperatorEscalating";
        var escalatedId = _operatorHud.EscalateTopIncident(demoJson);
        Debug.Log($"[Operator] Eskalacja incydentu: {escalatedId} (stan={_operatorHud.State})");
        yield return new WaitForSeconds(_stepDelaySeconds);

        // ── Krok 4 — Dispatcher: przypisuje jednostkę ────────────────────────
        CurrentStep = "DispatcherAssigning";
        var unitId = _dispatcherHud.PrimaryAvailableUnitId;

        if (!string.IsNullOrEmpty(unitId) && !string.IsNullOrEmpty(escalatedId))
        {
            if (_useLiveApi && !string.IsNullOrEmpty(LiveSessionId))
            {
                // Wywołanie live API
                var corrId = Guid.NewGuid().ToString("N");
                yield return PostDispatchActionCoroutine(
                    LiveSessionId, unitId, escalatedId, "assign", corrId,
                    outcome =>
                    {
                        _dispatcherHud.ApplyServerOutcome(unitId, outcome.accepted, outcome.message, outcome.cooldown);
                        Debug.Log($"[Dispatcher][API] {unitId}→{escalatedId} accepted={outcome.accepted} msg={outcome.message}");
                    });
            }
            else
            {
                _dispatcherHud.AssignUnit(unitId, escalatedId);
                Debug.Log($"[Dispatcher][Mock] Przypisano {unitId} → {escalatedId}. Wynik: {_dispatcherHud.LastOutcomeMessage}");
            }
        }
        else
        {
            Debug.LogWarning("[Dispatcher] Brak dostępnej jednostki — hold fallback.");
            _dispatcherHud.HoldUnit(!string.IsNullOrEmpty(unitId) ? unitId : "unit-fallback");
        }
        yield return new WaitForSeconds(_stepDelaySeconds);

        // ── Krok 5 — Wynik na HUD ────────────────────────────────────────────
        CurrentStep = "OutcomeDisplay";
        LastOutcome = _dispatcherHud.LastOutcomeMessage;
        Debug.Log($"[ShowcaseController] Wynik: {LastOutcome} | Accepted={_dispatcherHud.LastActionAccepted}");
        yield return new WaitForSeconds(_stepDelaySeconds * 2);

        // ── Krok 6 — Koniec ──────────────────────────────────────────────────
        CurrentStep = "Done";
        IsRunning = false;
        Debug.Log("[ShowcaseController] Flow showcase zakończony.");
    }

    // ── Coroutine pomocnicze ──────────────────────────────────────────────────

    private IEnumerator FetchLiveSessionCoroutine(Action<(string sessionId, string json)> callback)
    {
        var client = new HttpClient { BaseAddress = new Uri(_apiBaseUrl) };
        var task = new Alarm112ApiClient(client).CreateDemoSessionAsync();
        yield return new WaitUntil(() => task.IsCompleted);
        client.Dispose();
        if (task.IsCompletedSuccessfully)
            callback((ExtractField(task.Result, "sessionId"), task.Result));
        else
            callback((string.Empty, string.Empty));
    }

    private IEnumerator PostDispatchActionCoroutine(
        string sid, string unitId, string incidentId, string actionType, string corrId,
        Action<(bool accepted, string message, int cooldown)> callback)
    {
        var client = new HttpClient { BaseAddress = new Uri(_apiBaseUrl) };
        var apiClient = new Alarm112ApiClient(client);
        var task = apiClient.DispatchActionAsync(
            sid, "showcase-player", "Dispatcher", actionType, unitId, incidentId, corrId);
        yield return new WaitUntil(() => task.IsCompleted);
        client.Dispose();

        if (task.IsCompletedSuccessfully)
        {
            var json = task.Result;
            var accepted = json.Contains("\"accepted\":true");
            var msg = ExtractField(json, "outcomeMessage");
            var cooldown = 0;
            var cooldownStr = ExtractField(json, "cooldownSeconds");
            int.TryParse(cooldownStr, out cooldown);
            callback((accepted, msg, cooldown));
        }
        else
        {
            callback((false, "Błąd połączenia z API.", 0));
        }
    }

    /// <summary>Prosta ekstrakcja wartości pola JSON bez zewnętrznych zależności.</summary>
    private static string ExtractField(string json, string field)
    {
        if (string.IsNullOrEmpty(json)) return string.Empty;
        var key = $"\"{field}\":\"";
        var idx = json.IndexOf(key, StringComparison.Ordinal);
        if (idx < 0)
        {
            // Szukaj wartości liczbowej
            key = $"\"{field}\":";
            idx = json.IndexOf(key, StringComparison.Ordinal);
            if (idx < 0) return string.Empty;
            var start2 = idx + key.Length;
            var end2 = json.IndexOfAny(new[] { ',', '}' }, start2);
            return end2 < 0 ? json[start2..] : json[start2..end2].Trim();
        }
        var start = idx + key.Length;
        var end = json.IndexOf('"', start);
        return end < 0 ? string.Empty : json[start..end];
    }

    private static string BuildDemoSnapshotJson(string sessionId) =>
        $@"{{
  ""sessionId"": ""{sessionId}"",
  ""incidents"": [
    {{""incidentId"":""inc-fire-01"",""title"":""Pożar budynku mieszkalnego"",""severity"":""critical"",""status"":""pending""}},
    {{""incidentId"":""inc-acc-02"",""title"":""Wypadek drogowy"",""severity"":""high"",""status"":""pending""}}
  ],
  ""units"": [
    {{""unitId"":""psp-01"",""status"":""available"",""kind"":""fire"",""location"":""Stacja 1""}},
    {{""unitId"":""pogotowie-01"",""status"":""dispatched"",""kind"":""ambulance"",""location"":""Trasa""}}
  ],
  ""alerts"": [
    {{""alertId"":""alert-01"",""message"":""POŻAR: ul. Marszałkowska 12"",""severity"":""critical""}},
    {{""alertId"":""alert-02"",""message"":""Kolizja A1 km 234"",""severity"":""high""}}
  ],
  ""roles"": [
    {{""role"":""CallOperator"",""hasHuman"":true,""hasBot"":false,""occupantId"":""player-1""}},
    {{""role"":""Dispatcher"",""hasHuman"":true,""hasBot"":false,""occupantId"":""player-2""}}
  ]
}}";
}
