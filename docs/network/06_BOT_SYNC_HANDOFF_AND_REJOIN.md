
# BOT sync, handoff and rejoin

## Cel
Nie dopuścić, aby rozłączenie jednego gracza zniszczyło całą sesję.

## Tryby przejęcia
1. Assist mode — BOT tylko podpowiada.
2. Soft takeover — BOT wykonuje bezpieczne akcje rutynowe.
3. Full takeover — BOT przejmuje slot i działa sam.

## Reguły
- po 2 sekundach braku heartbeat: soft takeover,
- po 6 sekundach: full takeover,
- po reconnect gracz może odzyskać rolę bez resetu sesji,
- wszystkie akcje BOT-a muszą mieć `reason_code`.

## Registry obecności (implementacja backendu)
- Gdy ustawiono `Redis:Url` lub `REDIS_URL`, API używa wspólnego `RedisConnectionRegistry`; bez Redis używa rejestru in-memory (dev/test).
- Claim zapisuje atomowo mapowanie connection → session/role i członkostwo roli. Każdy heartbeat odnawia lease 30 sekund.
- Wygasłe członkostwo jest usuwane leniwie przy odczycie połączeń danej roli. `SessionPresenceReaper` co 5 sekund sprawdza aktywne sesje i uruchamia istniejący bot takeover dla slotu `HasHuman`, który nie ma żywego lease. Zwykłe zamknięcie połączenia SignalR nadal uruchamia handoff od razu.
- Jeśli Redis lease wygaśnie, ale transport SignalR pozostanie otwarty, heartbeat może odzyskać lease tylko wtedy, gdy to samo połączenie wcześniej poprawnie claimowało tę sesję i rolę. Samo `JoinSession` nie wystarcza do odzyskania claimu.
- Redis keyspace używa wspólnego hash tagu `{alarm112:presence}` dla atomowych skryptów. Wymaga to walidacji obciążenia i testu z rzeczywistym Redis przed wdrożeniem na Redis Cluster.

## Zdarzenia realtime
- `player.connection.lost`,
- `bot.takeover.started`,
- `bot.takeover.full`,
- `player.rejoined`,
- `player.control.restored`.
