# Raport końcowy wdrożenia

## Wynik

Stan: **DONE** dla wdrożenia web/API. Reklamy pozostają osobnym, świadomie zablokowanym zakresem wymagającym zewnętrznej konfiguracji.

- Produkt / slug: `112: Centrum Alarmowe` / `centrum-alarmowe`.
- Release: `20260803T0715Z-local` (lokalny stan roboczy; repozytorium miało niezatwierdzone zmiany, dlatego nie deklaruje się hasha commita).
- SELECTED_SERVER: `SERVER_2`, `gbcom2`, `51.38.129.135`, Ubuntu 22.04.5.
- SERVER_1: audyt tylko do odczytu, bez zmian wdrożeniowych.

## Architektura i izolacja

Na wybranym VPS działają wyłącznie kontenery projektu `centrum-alarmowe-db`, `centrum-alarmowe-api` i `centrum-alarmowe-web`, prywatna sieć `centrum_alarmowe_internal`, współdzielona sieć `gbcom_proxy` oraz wolumen `centrum_alarmowe_postgres_data`. PostgreSQL nie ma opublikowanego portu. Caddy pozostaje pojedynczym wspólnym kontenerem `shared-caddy`; nie dodano Caddy do stosu projektu.

Landing jest zintegrowany z kontenerem web, ponieważ rzeczywista strona produktu jest trasą `Alarm112.AdminWeb`; nie utworzono sztucznego drugiego kontenera. API i web są osobnymi kontenerami.

## Adresy i testy

- Web produkcyjny: `https://centrumalarmowe.gbcom.pl` — `200`.
- Instrukcja: `https://centrumalarmowe.gbcom.pl/instrukcja` — `200`; odpowiedź GET ma `X-Robots-Tag: noindex, nofollow, noarchive, nosnippet, noimageindex`.
- Opis projektu: `https://centrumalarmowe.gbcom.pl/opis` — `200`; publiczna strona biznesowa, merytoryczna i funkcjonalna bez `noindex` oraz bez `X-Robots-Tag`.
- Web tymczasowy: `https://centrumalarmowe.51.38.129.135.sslip.io` — `200`.
- API produkcyjne: `https://api.centrumalarmowe.gbcom.pl/health` — `200` z poprawnym certyfikatem TLS.
- API tymczasowe: `https://api.centrumalarmowe.51.38.129.135.sslip.io/health` — `200`.
- Kontenery: db, API i web — `healthy`.
- Restart wyłącznie API projektu wraz z ponownym testem `/health` — PASS.
- Quickplay po poprawce izolacji sieci Docker — PASS: bootstrap `scenario.verticalslice.quickplay`, 3 incydenty, 4 role; `/api/user/dashboard` ma status Quickplay `ok`.
- Weryfikacja końcowa: build Release 0 błędów/ostrzeżeń; 7 dopasowanych testów Quickplay/Admin — PASS; Caddy validate — PASS; trasy web/API, autoryzacja, 404, rozdzielenie robots i kontenery — PASS.
- Build lokalny: `dotnet build Alarm112.sln -c Release --no-restore` — 0 błędów, 0 ostrzeżeń. Testy xUnit uruchomione z limitem czasu nie zakończyły się w 124 s, więc nie są deklarowane jako zaliczone w tym wydaniu.
- Regresja istniejących hostów Caddy: PASS — szczegóły w `EXISTING_PROJECTS_BASELINE.md`.

## Caddy, backup i rollback

Jedyny zmieniony plik współdzielonego proxy: `/opt/infra/caddy/sites/centrum-alarmowe.caddy`. Został sprawdzony `caddy validate` przed i po reloadzie; pliki innych projektów pozostały bez zmian. Backup: `/opt/apps/centrum-alarmowe/backups/20260803T0715Z-local/`.

Do aktualizacji używaj: `sudo docker compose --env-file .env -p centrum-alarmowe -f deploy/ovh/compose.production.yml up -d --build` w katalogu projektu. Przed kolejną zmianą wykonaj backup bazy i fragmentu Caddy.

## Rekordy DNS i blokery

Rekordy A `centrumalarmowe.gbcom.pl` oraz `api.centrumalarmowe.gbcom.pl` wskazują `51.38.129.135`.

Reklamy AdSense/AdMob, CMP/UMP i SSV są celowo wyłączone. Wymagają konfiguracji w panelach Google, publicznego callbacku SSV oraz decyzji opisanych w `docs/legal/13-lista-brakujacych-decyzji.md`; nie wolno ich włączać przed tym etapem.
