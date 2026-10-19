# Serwery i środowiska

## Lokalne
- API,
- DB,
- Redis,
- SignalR gateway,
- admin,
- test telemetry collector.

## QA/Staging
- pełny stack kontenerowy,
- separacja content bundle,
- testowe buildy klienta.

## Production
- API w kontenerach,
- session gateway,
- Redis,
- DB,
- storage dla bundles i telemetry export,
- panel admina,
- monitoring.

## Trwałość sesji i błędy infrastruktury
- `PostgresSessionStore` czyta i zapisuje snapshoty bez cache'u procesowego, aby węzły API nie widziały lokalnych/starych kopii i nie zgłaszały niezapisanego stanu jako trwałego.
- Błąd PostgreSQL podczas odczytu, zapisu, listowania lub usuwania propaguje się do żądania; warstwa API może zwrócić błąd serwera zamiast pomylić awarię bazy z brakiem sesji.
- Readiness sprawdza również dostęp do `session_snapshots` i kolumn używanych przez store, nie tylko możliwość połączenia z samą bazą.
- `GetOrAdd` serializuje tworzenie tego samego session ID blokadą advisory w PostgreSQL.
- `BotTickHostedService`, `SessionCleanupHostedService` i `SessionPresenceReaper` logują chwilowe problemy store/Redis i ponawiają w kolejnym cyklu; operacje klienta nie używają cache fallback dla produkcyjnego PostgreSQL.

## Porty konfigurowalne
- API_PORT
- ADMIN_PORT
- REDIS_PORT
- DB_PORT
- GATEWAY_PORT
- OTEL_PORT

## Kluczowe usługi
- auth/profile,
- gameplay session,
- content/liveops,
- analytics,
- notifications,
- bot inference / decision service.
