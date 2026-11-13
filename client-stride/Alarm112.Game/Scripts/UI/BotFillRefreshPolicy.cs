// Kadencja odświeżania badge’a BOT, powodu przejęcia i historii akcji AI (docs/ai/06,
// docs/implementation/63_BOT_FILL_CLIENT.md).
//
// Autorytetem jest serwer (SessionPresenceReaper + BotDirector) - to on decyduje KIEDY bot
// przejmuje rolę. Klient tylko projektuje roster RoleSlotDto oraz audyt /bot-activity, dlatego
// PULL GET jest korektą, a envelope "session.player.*" / "session.snapshot.delta" ją przyspiesza.
// Engine-free tak jak CoopSharedActionRefreshPolicy, żeby ten sam rytm pinsiły testy i gracz.
namespace Alarm112.Game.Scripts.UI;

/// <summary>Prosta polityka tempa: klient nie zalewa rosteru sesji ani logu akcji botów.</summary>
public static class BotFillRefreshPolicy
{
    /// <summary>
    /// Okno PULL korekty. Wyższe niż poll kolejki wspólnych akcji (4 s), bo roster i audyt
    /// botów zmieniają się rzadziej niż quorum akcji, a i tak szybciej niż reaper (>= 5 s grace).
    /// </summary>
    public const double PollIntervalSeconds = 6.0;

    /// <summary>Szybka korekta zaraz po envelope o graczu - potwierdza, że przejęcie dotarło do tego klienta.</summary>
    public const double EnvelopeCorrectionSeconds = 0.5;

    public static bool ShouldPoll(double elapsedSeconds, bool roundActive)
        => roundActive && elapsedSeconds >= PollIntervalSeconds;

    /// <summary>Po envelope skracamy okno, ale nie schodzimy poniżej progu korekty.</summary>
    public static double NextIntervalSeconds(bool envelopeJustArrived)
        => envelopeJustArrived ? EnvelopeCorrectionSeconds : PollIntervalSeconds;

    /// <summary>Zabezpieczenie przed złamanym interwałem (ujemny / zero = ryzyko zapętli HTTP).</summary>
    public static double ClampInterval(double requestedSeconds)
        => requestedSeconds < EnvelopeCorrectionSeconds ? PollIntervalSeconds : requestedSeconds;
}
