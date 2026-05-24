using System.Collections;
using UnityEngine;

namespace Alarm112.Client.Session;

/// <summary>
/// Orchestruje showcase demo: Operator przyjmuje incydent → eskaluje →
/// Dispatcher dysponuje jednostkę → wyświetla wynik → escalacja jeśli potrzeba.
/// Flow: Idle → OperatorReceiving → OperatorEscalating → DispatcherAssigning → OutcomeDisplay → Done
/// </summary>
public sealed class OperatorDispatcherShowcaseController : MonoBehaviour
{
    [SerializeField] private string _apiBaseUrl = "https://centrumalarmowe.gbcom1.vps.ovh.net";
    [SerializeField] private float _stepDelaySeconds = 1.5f;

    public string CurrentStep { get; private set; } = "Idle";
    public bool IsRunning { get; private set; }
    public string LastOutcome { get; private set; } = string.Empty;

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

        // Krok 1 — Operator: pusty HUD
        CurrentStep = "OperatorReceiving";
        Debug.Log("[Operator] Oczekuję na incydenty...");
        yield return new WaitForSeconds(_stepDelaySeconds);

        // Krok 2 — Inject demo snapshot (pożar + jednostka dostępna)
        var demoJson = BuildDemoSnapshotJson("showcase-001");
        _operatorHud.BindSnapshot(demoJson);
        _dispatcherHud.BindSnapshot(demoJson);
        Debug.Log($"[Operator] Stan HUD: {_operatorHud.State}, " +
                  $"incydenty_oczekujące={_operatorHud.PendingIncidentCount}, " +
                  $"alerty_krytyczne={_operatorHud.CriticalAlertCount}");
        yield return new WaitForSeconds(_stepDelaySeconds);

        // Krok 3 — Operator: eskaluje najważniejszy incydent
        CurrentStep = "OperatorEscalating";
        var escalatedId = _operatorHud.EscalateTopIncident(demoJson);
        Debug.Log($"[Operator] Eskalacja incydentu: {escalatedId} (stan={_operatorHud.State})");
        yield return new WaitForSeconds(_stepDelaySeconds);

        // Krok 4 — Dispatcher: przypisuje jednostkę
        CurrentStep = "DispatcherAssigning";
        var unitId = _dispatcherHud.PrimaryAvailableUnitId;
        if (!string.IsNullOrEmpty(unitId) && !string.IsNullOrEmpty(escalatedId))
        {
            _dispatcherHud.AssignUnit(unitId, escalatedId);
            Debug.Log($"[Dispatcher] Przypisano {unitId} → {escalatedId}. Wynik: {_dispatcherHud.LastOutcomeMessage}");
        }
        else
        {
            Debug.LogWarning("[Dispatcher] Brak dostępnej jednostki — reroute fallback.");
            _dispatcherHud.HoldUnit("unit-fallback");
        }
        yield return new WaitForSeconds(_stepDelaySeconds);

        // Krok 5 — Wynik na HUD
        CurrentStep = "OutcomeDisplay";
        LastOutcome = _dispatcherHud.LastOutcomeMessage;
        Debug.Log($"[ShowcaseController] Wynik: {LastOutcome} | Accepted={_dispatcherHud.LastActionAccepted}");
        yield return new WaitForSeconds(_stepDelaySeconds * 2);

        // Krok 6 — Koniec
        CurrentStep = "Done";
        IsRunning = false;
        Debug.Log("[ShowcaseController] Flow showcase zakończony.");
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
