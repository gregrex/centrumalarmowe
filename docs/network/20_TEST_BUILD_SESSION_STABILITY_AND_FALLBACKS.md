# Test build session stability and fallbacks

## Zakres
- offline showcase,
- online review room,
- bot fill fallback,
- rejoin do runtime,
- retry po utracie połączenia.

## Wymagania
- brak crasha przy utracie jednego gracza,
- bot fill może przejąć rolę w review build,
- retry flow nie gubi stanu misji demo,
- capture mode działa niezależnie od trybu sesji.

## Presence i reconnect
- Z Redis skonfigurowanym w `Redis:Url` / `REDIS_URL` rejestr połączeń jest współdzielony; heartbeat odnawia 30-sekundowy lease.
- Bez Redis rejestr pozostaje lokalny i jest przeznaczony dla dev/test.
- Testy bez serwera Redis sprawdzają wybór implementacji DI i zachowanie in-memory. Konkurencyjność skryptów Redis, reconnect na dwóch instancjach oraz bot takeover po zerwaniu transportu wymagają testu integracyjnego na Redis i pozostają kryteriami release.
