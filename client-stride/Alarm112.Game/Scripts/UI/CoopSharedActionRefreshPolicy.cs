// Kadencja odswiezania kolejki wspoldzielonych akcji w trakcie dyzuru
// (docs/network/08, docs/implementation/62_COOP_SHARED_ACTIONS.md).
//
// Silnik autorytetu nadaje envelope "session.shared-action.*" natychmiast po ACK,
// dlatego PULL GET /sessions/{id}/shared-actions jest tylko korekta po rejoin/bootstrap.
// Engine-free tak jak CoopLobbyRefreshPolicy, żeby ten sam rytm pinsily testy i gracz.
namespace Alarm112.Game.Scripts.UI;

/// <summary>Prosta polityka tempa: klient nie zalewa kolejki shared actions.</summary>
public static class CoopSharedActionRefreshPolicy
{
    /// <summary>
    /// Okno PULL korekty. Wieksze niz poll lobby (2 s) i znacznie mniejsze niz timeout
    /// wspoldzielonej akcji (20 s), dzieki czemu nic nie znika przed widocznym rozstrzygnieciem.
    /// </summary>
    public const double PollIntervalSeconds = 4.0;

    /// <summary>Szybka korekta zaraz po envelope - potwierdza, ze stan dotarl do tego klienta.</summary>
    public const double EnvelopeCorrectionSeconds = 0.5;

    public static bool ShouldPoll(double elapsedSeconds, bool roundActive)
        => roundActive && elapsedSeconds >= PollIntervalSeconds;

    /// <summary>Po envelope skracamy okno, ale nie schodzimy ponizej progu korekty.</summary>
    public static double NextIntervalSeconds(bool envelopeJustArrived)
        => envelopeJustArrived ? EnvelopeCorrectionSeconds : PollIntervalSeconds;

    /// <summary>Zabezpieczenie przed wlamanym interwalem (ujemny / zero = ryzyko zapetli HTTP).</summary>
    public static double ClampInterval(double requestedSeconds)
        => requestedSeconds < EnvelopeCorrectionSeconds ? PollIntervalSeconds : requestedSeconds;
}
