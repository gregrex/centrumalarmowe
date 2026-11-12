# Offline and missing player fill

## Scenariusze
- gracz nie dołączył do lobby,
- gracz wyszedł w trakcie,
- gracz ma wysoki ping,
- gracz AFK,
- pełny mecz botów do testu.

## Reguły przejęcia
1. Rola pusta przy starcie dostaje bota z profilu scenariusza.
2. Rola opuszczona w trakcie dostaje takeover po krótkim grace period.
3. Po powrocie gracza bot oddaje kontrolę w bezpiecznym punkcie.
4. Bot zostawia audit trail swoich działań.
5. Jeśli bez gracza jest co najmniej połowa ról (minimum 2 role), director przełącza sesję w stabilizację.

Implementacja (v54, `BotDirector.IsStabilizationMode`):
- Próg: `offlineRoles >= 2 && offlineRoles*2 >= totalRoles`; pojedyncze rozłączenie zostaje przy zwykłym takeoverze.
- W trybie stabilizacji CrisisBot podnosi próg aktywacji procedur o 1 i przy ≥3 rolach botowymi emituje marker `coordinate(signal='stabilization_hold')` zamiast eskalacyjnego alertu high_bot_backfill_alert.
- Stabilizacja jest behawioralna: bot nie zmienia `State` ani `Roles` (por. `BOT_POLICIES.md` §6); marker trafia do logu audytu `IBotActionLog`.
- Testy: `tests/Alarm112.Api.Tests/BotDirectorTests.cs` (sekcja stabilizacji: ludzka większość / bot-majority / podwyższony próg).

## Minimalny UX
- widoczny badge BOT,
- tooltip dlaczego bot przejął rolę,
- historia działań bota,
- opcja odzyskania roli przez gracza.
