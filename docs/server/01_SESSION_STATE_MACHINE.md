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

## SignalR authorization

- `JoinSession` records the pending session on the connection but does not add it to the broadcast group.
- `ClaimRole` requires a preceding join, an existing session, one of the four supported roles, and—when the caller is authenticated—a matching JWT role claim. It returns `true` only after adding the connection to the session group and completing reconnect handling; clients treat `false` as a failed claim.
- `PlayerAction` and `Heartbeat` require the connection registry to match the requested session and role. Joining without claiming a role cannot receive session broadcasts or submit actions.
- Web and Stride clients send a SignalR `Heartbeat` once per second while a session role is claimed. After SignalR reconnect, both clients repeat `JoinSession` and `ClaimRole` before reporting the session as connected.
- SignalR bearer tokens are read from `access_token` only on `/hubs/*`; normal API requests continue to use the Authorization header.
- Production startup rejects disabled authentication and enabled dev-token issuance. Session ownership across accounts is not yet modeled; any authenticated player with a valid role may still join an existing session ID. This remains a release blocker for TASK-003 and requires an explicit membership/authorization model. The current `InMemoryConnectionRegistry` is process-local even when SignalR uses its Redis backplane, so multi-instance role-presence and bot takeover are not proven.
