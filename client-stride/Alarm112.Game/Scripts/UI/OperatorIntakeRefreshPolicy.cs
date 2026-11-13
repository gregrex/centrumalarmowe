// Kadencja odswiezania panelu zgloszen (docs/implementation/66_OPERATOR_INTAKE_PANEL.md).
//
// Autorytetem jest serwer: OperatorIntakeState z GET /api/v1/operator-intake/{id} oraz drut
// "session.snapshot.delta" (SessionEndpoints). Klient tylko projektuje te dane, dlatego PULL GET
// jest korekta, a envelope ja przyspiesza. Engine-free tak jak DispatchRefreshPolicy.
namespace Alarm112.Game.Scripts.UI;

/// <summary>Prosta polityka tempa: klient nie zalewa migawki operatora po kazdym tapie.</summary>
public static class OperatorIntakeRefreshPolicy
{
    /// <summary>
    /// Okno PULL korekty. Wyższe niz poll audytu botow (6 s), bo migawka operatora zmienia sie
    /// rzadziej niz kolejka wspolnych akcji (4 s) i panel dyspozycji (5 s).
    /// </summary>
    public const double PollIntervalSeconds = 7.0;

    /// <summary>Szybka korekta zaraz po envelope o deltach sesji - potwierdza, ze skutek dochl do tego klienta.</summary>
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
