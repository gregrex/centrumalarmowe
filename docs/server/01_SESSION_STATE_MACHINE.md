# Session State Machine

## Stany
- Draft
- Lobby
- Countdown
- Active
- Recovery
- Summary
- Archived

## Przejścia
- Draft -> Lobby po utworzeniu sesji.
- Lobby -> Countdown gdy spełnione minimalne warunki startu.
- Countdown -> Active po potwierdzeniu gotowości.
- Active -> Recovery gdy utracono część połączeń lub serwer przełącza boty.
- Recovery -> Active po odzyskaniu spójności.
- Active -> Summary po upływie czasu lub spełnieniu warunków końca.
- Summary -> Archived po zapisaniu raportu.

## Reguły AI takeover
- jeżeli rola jest pusta w lobby: start z botem,
- jeżeli gracz rozłączy się w Active: bot wchodzi po grace period,
- jeżeli gracz wraca: bot oddaje sterowanie po snapshot sync.

## Implementacja

- Dozwolone przejścia są centralnie zdefiniowane w `src/Alarm112.Domain/SessionStateMachine.cs`.
- `POST /api/sessions/{sessionId}/state` wykonuje walidowane przejście i emituje
  `session.state.changed` przez SignalR.
- `SessionService` chroni zmianę lockiem sesji i zapisuje alert oraz `LastUpdatedAt`.
- Rozłączenie aktywnego gracza przełącza sesję do `Recovery` i zapisuje marker takeoveru
  w cache; reconnect usuwa marker, przywraca rolę i wraca do `Active`, gdy nie ma innych
  aktywnych takeoverów.
- Stan `Archived` jest terminalny. Ponowne żądanie tego samego stanu jest bezpiecznym no-opem.
