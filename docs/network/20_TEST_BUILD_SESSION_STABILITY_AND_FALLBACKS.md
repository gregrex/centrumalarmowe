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
- `SessionPresenceReaper` sprawdza co 5 sekund aktywne sesje i uruchamia bot takeover dla slotu człowieka bez aktywnego lease; zwykłe rozłączenie nadal obsługuje handoff natychmiastowo.
- Otwarta sesja SignalR może odtworzyć wygasły lease przez heartbeat tylko dla roli wcześniej claimowanej na tym samym połączeniu.
- Testy bez serwera Redis sprawdzają wybór implementacji DI, zachowanie in-memory i filtrowanie sesji/slotów przez reaper. Konkurencyjność skryptów Redis i reconnect na dwóch instancjach wymagają testu integracyjnego na Redis i pozostają kryteriami release.
