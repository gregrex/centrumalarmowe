using Alarm112.Game.Scripts.Session;
using Stride.Core;
using Stride.Engine;
using Stride.UI;
using Stride.UI.Controls;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Role-aware HUD controller.
/// Each of the 4 roles (CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer)
/// gets a different panel layout loaded from the UI Page named "HUD_{RoleType}".
///
/// Attach to the HUD entity. Wire GameSessionManagerEntity in editor.
/// </summary>
[DataContract("RoleHudController")]
[ComponentCategory("112 - UI")]
public class RoleHudController : AsyncScript
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [DataMember(10)] public Entity? GameSessionManagerEntity;

    // Panel names in the UI Page (one per role)
    [DataMember(20)] public string CallOperatorPanel    = "HUD_CallOperator";
    [DataMember(30)] public string DispatcherPanel      = "HUD_Dispatcher";
    [DataMember(40)] public string CoordinatorPanel     = "HUD_Coordinator";
    [DataMember(50)] public string CrisisOfficerPanel   = "HUD_CrisisOfficer";

    // Common HUD elements (present in all roles)
    [DataMember(60)] public string AlertToastName       = "AlertToast";
    [DataMember(70)] public string IncidentCounterName  = "IncidentCounter";
    [DataMember(80)] public string ConnectionStatusName = "ConnectionStatus";

    // ── Private ───────────────────────────────────────────────────────────────
    private GameSessionManager? _session;
    private UIComponent? _ui;
    private TextBlock? _toastBlock;
    private TextBlock? _incidentCounter;
    private TextBlock? _connectionStatus;
    private readonly Dictionary<string, UIElement?> _rolePanels = new();

    public override async Task Execute()
    {
        _ui = Entity.Get<UIComponent>();
        _session = GameSessionManagerEntity?.Get<GameSessionManager>()
            ?? Entity.Scene.Entities
                .Select(e => e.Get<GameSessionManager>())
                .FirstOrDefault(c => c != null);

        if (_session == null || _ui?.Page == null)
        {
            Log.Error("RoleHudController: missing dependencies.");
            return;
        }

        await Script.NextFrame(); // ensure UI page is loaded

        BindElements();
        BindSessionEvents();
        ShowRolePanel(_session.RoleType);
        UpdateConnectionStatus(_session.IsConnected);

        while (!CancellationToken.IsCancellationRequested)
            await Script.NextFrame();
    }

    // ── Setup ─────────────────────────────────────────────────────────────────

    private void BindElements()
    {
        var root = _ui!.Page!.RootElement;

        _toastBlock        = root.FindName(AlertToastName)       as TextBlock;
        _incidentCounter   = root.FindName(IncidentCounterName)  as TextBlock;
        _connectionStatus  = root.FindName(ConnectionStatusName) as TextBlock;

        _rolePanels[RoleType.CallOperator]           = root.FindName(CallOperatorPanel);
        _rolePanels[RoleType.Dispatcher]             = root.FindName(DispatcherPanel);
        _rolePanels[RoleType.OperationsCoordinator]  = root.FindName(CoordinatorPanel);
        _rolePanels[RoleType.CrisisOfficer]          = root.FindName(CrisisOfficerPanel);

        // Hide all panels initially
        foreach (var kv in _rolePanels)
            if (kv.Value != null) kv.Value.Visibility = Visibility.Hidden;
    }

    private void BindSessionEvents()
    {
        _session!.OnIncidentAdded   += inc => UpdateIncidentCounter();
        _session.OnIncidentResolved += _  => UpdateIncidentCounter();
        _session.OnSystemAlert      += ShowToast;
        _session.OnConnectionChanged += UpdateConnectionStatus;
        _session.OnStateChanged     += state =>
        {
            if (state == ClientSessionState.Active)
                ShowRolePanel(_session.RoleType);
        };
    }

    // ── HUD updates ──────────────────────────────────────────────────────────

    private void ShowRolePanel(string roleType)
    {
        foreach (var kv in _rolePanels)
            if (kv.Value != null)
                kv.Value.Visibility = kv.Key == roleType
                    ? Visibility.Visible
                    : Visibility.Hidden;
    }

    private void UpdateIncidentCounter()
    {
        if (_incidentCounter == null || _session == null) return;
        _incidentCounter.Text = $"Zdarzenia: {_session.ActiveIncidents.Count}";
    }

    private void UpdateConnectionStatus(bool connected)
    {
        if (_connectionStatus == null) return;
        _connectionStatus.Text = connected ? "🟢 Online" : "🔴 Offline";
    }

    private async void ShowToast(string message)
    {
        if (_toastBlock == null) return;
        _toastBlock.Text = message;
        _toastBlock.Visibility = Visibility.Visible;
        await Task.Delay(3000, CancellationToken);
        _toastBlock.Visibility = Visibility.Hidden;
    }
}

/// <summary>Role type string constants (mirrors Alarm112.Domain.RoleType enum).</summary>
public static class RoleType
{
    public const string CallOperator          = "CallOperator";
    public const string Dispatcher            = "Dispatcher";
    public const string OperationsCoordinator = "OperationsCoordinator";
    public const string CrisisOfficer         = "CrisisOfficer";

    public static readonly IReadOnlyList<string> All = new[]
    {
        CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer
    };
}
