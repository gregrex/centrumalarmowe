# Raport wykonania instrukcji testów ręcznych

## Stan

- Adres: `/instrukcja` oraz `/instrukcja/`.
- Z instrukcji prowadzi publiczny link do `/opis`, zawierającego pełny opis biznesowy, merytoryczny i funkcjonalny projektu.
- Instrukcja zawiera 11 scenariuszy web/API: landing i formularz, dashboard gracza, dashboard operacyjny, admin, opis publiczny, responsywność, błędy API oraz sesję coop i bot fallback.
- Implementacja: jednoplikiowy dokument HTML w `src/Alarm112.AdminWeb/wwwroot/instrukcja/index.html` bez JavaScriptu i z responsywnym CSS osadzonym w pliku.
- Ochrona przed indeksowaniem: meta `robots` oraz nagłówek `X-Robots-Tag` ustawiany przez aplikację dla całej ścieżki.

## Weryfikacja wdrożenia

3 sierpnia 2026 r. wykonano żądania `GET` do `/instrukcja` przez domenę produkcyjną i `sslip.io`; oba zwróciły `200`. Odpowiedź zawiera nagłówek `X-Robots-Tag: noindex, nofollow, noarchive, nosnippet, noimageindex`.

Strona `/opis` zwraca `200`, zawiera opis projektu i nie otrzymuje nagłówka `X-Robots-Tag`; pozostaje publicznym, indeksowalnym materiałem informacyjnym.

## Test produkcyjny web

3 sierpnia 2026 r. po wdrożeniu wykonano testy HTTP na `https://centrumalarmowe.gbcom.pl` oraz `https://api.centrumalarmowe.gbcom.pl`:

- trasy `/`, `/app`, `/ops`, `/opis`, `/instrukcja`, `/instrukcja/` i oba healthchecki — `200`;
- `/admin` i endpoint administracyjny bez autoryzacji — `401`;
- nieistniejące podścieżki `/opis/...` i `/instrukcja/...` — `404`;
- instrukcja — 11 elementów `<details>` i poprawny link do `/opis`;
- `/opis` — brak `X-Robots-Tag` i meta robots;
- formularz kontaktowy: dane błędne `400`, dane fikcyjne `202`;
- API dashboardu operacyjnego i gracza oraz assety CSS/JS — `200`;
- kontenery DB, API i web — `healthy`.

Test przeglądarkowy interaktywny nie został wykonany, ponieważ lokalny dodatek przeglądarkowy nie posiadał wymaganego pliku dokumentacji; test HTTP/HTML wykonano bezpośrednio po HTTPS na serwerze produkcyjnym.

## Zakres

Instrukcja obejmuje rzeczywiste komponenty projektu: panel webowy, API, klient Windows oraz Stride Android/iOS, role dyżuru, sesję, mapę operacyjną, błędy i test mobilny. Scenariusze nie deklarują gotowości reklam/CMP/SSV — te elementy pozostają fail-closed do konfiguracji zewnętrznej.
