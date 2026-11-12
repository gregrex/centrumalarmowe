// Engine-free state/height model for the bottom sheet (docs/ui/33_BOTTOM_SHEET_...).
//
// BottomSheetController keeps the Stride bindings and asks this model for the target
// height and visibility, so the sheet behaviour can be unit tested without a page.
namespace Alarm112.Game.Scripts.UI;

public enum SheetPlacement
{
    Collapsed,
    Expanded,
    Full,
}

/// <summary>Heights, current placement and card payload of the bottom sheet.</summary>
public sealed class BottomSheetModel
{
    public float CollapsedHeight { get; set; } = 120f;

    public float ExpandedHeight { get; set; } = 480f;

    public float FullHeight { get; set; } = 850f;

    public SheetPlacement Placement { get; private set; } = SheetPlacement.Collapsed;

    public string Title { get; private set; } = string.Empty;

    public string Details { get; private set; } = string.Empty;

    public float Height => Placement switch
    {
        SheetPlacement.Expanded => ExpandedHeight,
        SheetPlacement.Full => FullHeight,
        _ => CollapsedHeight,
    };

    public bool IsDetailsVisible => Placement != SheetPlacement.Collapsed;

    public void SetState(SheetPlacement newState) => Placement = newState;

    public void PresentCard(string title, string detailsText)
    {
        Title = title ?? string.Empty;
        Details = detailsText ?? string.Empty;
        Placement = SheetPlacement.Expanded;
    }

    public void Collapse() => Placement = SheetPlacement.Collapsed;

    public void CycleState()
    {
        Placement = Placement switch
        {
            SheetPlacement.Collapsed => SheetPlacement.Expanded,
            SheetPlacement.Expanded => SheetPlacement.Full,
            _ => SheetPlacement.Collapsed,
        };
    }
}
