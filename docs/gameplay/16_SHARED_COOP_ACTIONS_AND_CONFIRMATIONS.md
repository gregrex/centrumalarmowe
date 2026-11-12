# Shared coop actions i potwierdzenia

## Dlaczego
Coop ma dawać realną współpracę, a nie 4 osoby klikające te same przyciski.

## Typy shared actions
- `shared.escalate.major-incident`
- `shared.reallocate.cross-district`
- `shared.lock.high-priority-lane`

## Reguły
- inicjator nie powinien sam zamykać akcji wymagającej drugiej roli,
- bot może potwierdzić tylko jeśli rola jest pusta lub offline,
- timeout shared action nie może być długi,
- wynik shared action musi być czytelny i natychmiast widoczny w timeline.

## Bot assist
Jeżeli gracz zniknie:
- bot przejmuje tylko zakres swojej roli,
- nie generuje decyzji przekraczających poziom ryzyka określony w profilu,
- zapisuje reason code do timeline.

## Implementacja risk gate (MVP, V51c)
- Poziom ryzyka jest liczony z mapy typow akcji (SharedActionCoordinator.ActionTypeRisk): `shared.lock.high-priority-lane` = 0.2, `shared.escalate.major-incident` = 0.5, `shared.reallocate.cross-district` = 0.9.
- Typ akcji poza mapa = ryzyko `MaxValue`, czyli asysta bota jest zawsze zablokowana (reason code `bot-assist.blocked.risk-profile`).
- Tolerancja ryzyka profilu bota (kolejnosc jak `data/config/bot_profiles.json`): conservative 0.25, balanced 0.5, aggressive 0.8. Asysta dozwolona tylko gdy ryzyko <= tolerancja.
- Profil sesji wybierany deterministycznie tak samo jak w BotDirector (`StableBotProfileSelector.GetIndex(sessionId, liczba_profili)`), zeby gate byl spojnym i predyskowalny miedzy watkami.
- Zrodlo tolerancji (V53): tolerancje pobierane sa w czasie uruchomienia z `data/config/bot_profiles.json` przez `IContentBundleLoader` (to samo zrodlo co `BotDirector`), z fallbackiem na stale 0.25/0.5/0.8 gdy plik nie istnieje lub jest uszkodzony. Jawna lista w konstruktorze sluzy tylko nadpisaniu w testach i w scenariuszu multi-node.
- Unika ryzykownych przekierowan miedzy dzielnicami (docs/gameplay/17): `shared.reallocate.cross-district` = 0.9 jest zablokowany nawet dla profilu aggressive (0.8).
