// Shared FTUE step sequence and step cursor.
// Source of truth: docs/ui/56_FIRST_TIME_USER_EXPERIENCE_AND_ONBOARDING.md
//
// Engine-free on purpose: the same texts drive the WinForms fallback launcher, the
// Stride FTUE overlay and the unit tests (see MenuFlowController.FtueSteps and
// FtueOnboardingController).
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Catalog of the five tutorial texts plus a small cursor used by the overlays.</summary>
public static class FtueStepSequence
{
    /// <summary>Sentinel meaning "the tutorial is not running".</summary>
    public const int NotStarted = -1;

    public static IReadOnlyList<string> Steps { get; } = new[]
    {
        "Witaj w Centrum Alarmowym 112! Jesteś gotów na swój pierwszy dyżur?",
        "1. KROK OPERATORA: Kliknij migające czerwone zgłoszenie na liście, aby odebrać telefon.",
        "2. KROK DYSPOZYTORA: Wybierz odpowiednią jednostkę i przydziel ją do zdarzenia.",
        "3. KOORDYNACJA: Monitoruj wskaźnik presji miasta i wysyłaj rezerwy w razie eskalacji.",
        "Samouczek zakończony! Życzymy udanego dyżuru.",
    };

    public static string? TextAt(int index) =>
        index >= 0 && index < Steps.Count ? Steps[index] : null;
}

/// <summary>Step cursor shared by the Stride FTUE overlay and any host that needs it.</summary>
public sealed class FtueProgress
{
    public int CurrentIndex { get; private set; } = FtueStepSequence.NotStarted;

    public bool IsRunning => CurrentIndex >= 0;

    public string? CurrentText => FtueStepSequence.TextAt(CurrentIndex);

    public void Start() => CurrentIndex = 0;

    public bool Advance()
    {
        if (!IsRunning)
        {
            return false;
        }

        if (CurrentIndex >= FtueStepSequence.Steps.Count - 1)
        {
            Complete();
            return false;
        }

        CurrentIndex++;
        return true;
    }

    public void Complete() => CurrentIndex = FtueStepSequence.NotStarted;
}
