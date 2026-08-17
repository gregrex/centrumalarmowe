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

    private int _currentStep = 0;
    private readonly string[] _steps = new[]
    {
        "Witaj w Centrum Alarmowym 112! Jesteś gotów na swój pierwszy dyżur?",
        "1. KROK OPERATORA: Kliknij migające czerwone zgłoszenie na liście, aby odebrać telefon.",
        "2. KROK DYSPOZYTORA: Wybierz odpowiednią jednostkę i przydziel ją do zdarzenia.",
        "3. KOORDYNACJA: Monitoruj wskaźnik presji miasta i wysyłaj rezerwy w razie eskalacji.",
        "Samouczek zakończony! Życzymy udanego dyżuru."
    };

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

        ShowStep(0);
    }

    public override void Update()
    {
    }

    public void AdvanceStep()
    {
        _currentStep++;
        if (_currentStep >= _steps.Length)
        {
            CompleteFtue();
        }
        else
        {
            ShowStep(_currentStep);
        }
    }

    public void ShowStep(int index)
    {
        _currentStep = index;
        if (_overlayPanel != null) _overlayPanel.Visibility = Visibility.Visible;
        if (_instructionText != null && index < _steps.Length)
        {
            _instructionText.Text = _steps[index];
        }
    }

    public void CompleteFtue()
    {
        if (_overlayPanel != null) _overlayPanel.Visibility = Visibility.Hidden;
        Log.Info("FTUE Onboarding completed.");
    }
}
