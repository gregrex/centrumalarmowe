using Stride.Core;
using Stride.Engine;
using Stride.UI;
using Stride.UI.Controls;
using Stride.UI.Panels;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Controls mobile bottom sheet presentation with 3 states: Collapsed, Expanded, Full.
/// Ensures only one incident or unit card is expanded at a time on portrait mobile screens.
/// </summary>
[DataContract("BottomSheetController")]
[ComponentCategory("112 - UI")]
public class BottomSheetController : SyncScript
{
    public enum SheetState
    {
        Collapsed,
        Expanded,
        Full
    }

    [DataMember(10)] public string SheetPanelName = "BottomSheetPanel";
    [DataMember(20)] public string TitleBlockName = "SheetTitle";
    [DataMember(30)] public string DetailsPanelName = "SheetDetails";
    [DataMember(40)] public float CollapsedHeight = 120f;
    [DataMember(50)] public float ExpandedHeight = 480f;
    [DataMember(60)] public float FullHeight = 850f;

    private UIComponent? _ui;
    private UIElement? _sheetPanel;
    private TextBlock? _titleBlock;
    private UIElement? _detailsPanel;
    private readonly BottomSheetModel _model = new();

    public SheetState CurrentState { get; private set; } = SheetState.Collapsed;

    public override void Start()
    {
        _ui = Entity.Get<UIComponent>();
        if (_ui?.Page?.RootElement != null)
        {
            var root = _ui.Page.RootElement;
            _sheetPanel = root.FindName(SheetPanelName);
            _titleBlock = root.FindName(TitleBlockName) as TextBlock;
            _detailsPanel = root.FindName(DetailsPanelName);
        }

        SetState(SheetState.Collapsed);
    }

    public override void Update()
    {
        // Smooth height interpolation or drag handling can be updated here
    }

    public void SetState(SheetState newState)
    {
        CurrentState = newState;
        if (_sheetPanel == null) return;

        _model.CollapsedHeight = CollapsedHeight;
        _model.ExpandedHeight = ExpandedHeight;
        _model.FullHeight = FullHeight;
        _model.SetState(ToPlacement(newState));
        _sheetPanel.Height = _model.Height;
        if (_detailsPanel != null) _detailsPanel.Visibility = _model.IsDetailsVisible ? Visibility.Visible : Visibility.Hidden;

        Log.Debug($"BottomSheet state changed to: {newState}");
    }

    public void PresentCard(string title, string detailsText)
    {
        _model.PresentCard(title, detailsText); if (_titleBlock != null) _titleBlock.Text = _model.Title;
        SetState(SheetState.Expanded);
    }

    public void Collapse()
    {
        SetState(SheetState.Collapsed);
    }
    private static SheetPlacement ToPlacement(SheetState s) => s switch { SheetState.Expanded => SheetPlacement.Expanded, SheetState.Full => SheetPlacement.Full, _ => SheetPlacement.Collapsed };

}
