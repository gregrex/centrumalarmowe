// Kadencja odswiezania panelu dyspozycji (docs/implementation/65_DISPATCH_PANEL.md).
//
// Autorytetem jest serwer: DispatcherStatus z GET /api/v1/dispatcher-status/{id} oraz drut
// "session.dispatch-action.result" (SessionEndpoints). Klient tylko projektuje te dane, dlatego
// PULL GET jest korekta, a envelope ja przyspiesza. Engine-free tak jak BotFillRefreshPolicy.
namespace Alarm112.Game.Scripts.UI;

/// <summary>Prosta polityka tempa: klient nie zalewa statusu jednostek po kazdym tapie.</summary>
public static class DispatchRefreshPolicy
{
    /// <summary>
    /// Okno PULL korekty. Nizsze niz poll audytu botow (6 s), bo status i cooldown jednostek
    /// powoduja sie szybciej, ale wyzsze niz poll kolejki wspolnych akcji (4 s).
    /// </summary>
    public const double PollIntervalSeconds = 5.0;

    /// <summary>Szybka korekta zaraz po envelope o wyniku akcji - potwierdza, ze skutek dotarl do tego klienta.</summary>
    public const double EnvelopeCorrectionSeconds = 0.5;

    public static bool ShouldPoll(double elapsedSeconds, bool sessionJoined)
        => sessionJoined && elapsedSeconds >= PollIntervalSeconds;

    /// <summary>Po envelope skracamy okno, ale nie schodzimy ponizej progu korekty.</summary>
    public static double NextIntervalSeconds(bool envelopeJustArrived)
        => envelopeJustArrived ? EnvelopeCorrectionSeconds : PollIntervalSeconds;

    /// <summary>Zabezpieczenie przed zlamany interwalem (ujemny / zero = ryzyko zapetli HTTP).</summary>
    public static double ClampInterval(double requestedSeconds)
        => requestedSeconds < EnvelopeCorrectionSeconds ? PollIntervalSeconds : requestedSeconds;
}