using Stride.Core;
using Stride.Engine;
using Stride.UI;
using Stride.UI.Controls;

namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// First-Time User Experience (FTUE) onboarding overlay controller.
/// Highlights critical UI controls step-by-step for new players.
/// </summary>
[DataContract("FtueOnboardingController")]
[ComponentCategory("112 - UI")]
public class FtueOnboardingController : SyncScript
{
    [DataMember(10)] public string OverlayPanelName = "FTUEOverlay";
    [DataMember(20)] public string InstructionTextBlockName = "FTUEInstructionText";
    [DataMember(30)] public string NextButtonName = "FTUENextButton";
    [DataMember(40)] public string SkipButtonName = "FTUESkipButton";

    private UIComponent? _ui;
    private UIElement? _overlayPanel;
    private TextBlock? _instructionText;
    private Button? _nextButton;
    private Button? _skipButton;

    private FtueProgress _progress = new FtueProgress();

    public override void Start()
    {
        _ui = Entity.Get<UIComponent>();
        if (_ui?.Page?.RootElement != null)
        {
            var root = _ui.Page.RootElement;
            _overlayPanel = root.FindName(OverlayPanelName);
            _instructionText = root.FindName(InstructionTextBlockName) as TextBlock;
            _nextButton = root.FindName(NextButtonName) as Button;
            _skipButton = root.FindName(SkipButtonName) as Button;

            if (_nextButton != null) _nextButton.Click += (sender, args) => AdvanceStep();
            if (_skipButton != null) _skipButton.Click += (sender, args) => CompleteFtue();
        }

        _progress.Start();
        ShowStep(_progress.CurrentIndex);
    }

    public override void Update()
    {
    }

    public void AdvanceStep()
    {
        if (!_progress.Advance())
        {
            CompleteFtue();
            return;
        }

        ShowStep(_progress.CurrentIndex);
    }

    public void ShowStep(int index)
    {
        if (_overlayPanel != null) _overlayPanel.Visibility = Visibility.Visible;
        if (_instructionText != null)
        {
            _instructionText.Text = FtueStepSequence.TextAt(index) ?? _instructionText.Text;
        }
    }

    public void CompleteFtue()
    {
        _progress.Complete();
        if (_overlayPanel != null) _overlayPanel.Visibility = Visibility.Hidden;
        Log.Info("FTUE Onboarding completed.");
    }
}
