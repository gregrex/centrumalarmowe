# Dziennik wykonania wdrożenia

## 2026-10-19 UTC — read-only health recheck

- HTTPS GET `https://api.centrumalarmowe.gbcom.pl/health` and `/health/ready` returned 200. API health reported `Alarm112.Api` v26, `status=ready`, `PostgresSessionStore`, and `ok` for content roots, content directories, seed bundles, and database connectivity.
- HTTPS GET `https://centrumalarmowe.gbcom.pl/health` returned 200 with `Alarm112.AdminWeb` v26. Temporary `sslip.io` API health returned 200 with the same API readiness checks.
- The public API response does not expose a source revision. This is an availability check only; no deployment, backup, restore, or rollback operation was performed.
- Read-only SSH to the documented `gbcom2` host found API/web/PostgreSQL healthy and up seven weeks; the API image creation time is 2026-08-31 and `org.opencontainers.image.revision` is absent. The latest backup directory is `20260831T095948Z`; `source.tar.gz` passes `gzip -t` and contains 2,578 entries. No dump contents or `.env` values were read. Restore and rollback remain untested.

## 2026-08-03 UTC

- Odczytano procedurę wdrożenia jednego z dwóch VPS-ów.
- Rozpoczęto wyłącznie odczytowy audyt `SERVER_1` i `SERVER_2` przez SSH z `BatchMode=yes`.
- Audyt potwierdził Ubuntu 22.04.5, Docker i wspólny Caddy uruchomiony w Dockerze na obu hostach.
- W trybie AUTO wybrano wyłącznie `SERVER_2` z uwagi na niższe obciążenie i większą wolną przestrzeń; `SERVER_1` po audycie nie został zmieniony.
- Przed wdrożeniem zapisano kopię źródeł, pliku środowiskowego i dump bazy w `/opt/apps/centrum-alarmowe/backups/20260803T0715Z-local/`.
- Zbudowano obrazy .NET 10, odtworzono tylko kontenery `centrum-alarmowe-api` i `centrum-alarmowe-web`, a baza pozostała zachowana.
- Naprawiono healthcheck API i web: oba używają endpointu GET `/health`; wszystkie trzy kontenery projektu są healthy.
- Dodano wyłącznie `/opt/infra/caddy/sites/centrum-alarmowe.caddy`, zwalidowano pełną konfigurację Caddy przed i po reloadzie.
- Smoke testy HTTPS: root, `/instrukcja` i API `/health` przez `sslip.io` — PASS; root produkcyjny i `/instrukcja` — PASS.
- Zrestartowano tylko API projektu; po restarcie healthcheck i API `sslip.io` — PASS.
- DNS `api.centrumalarmowe.gbcom.pl` został dodany i potwierdzony przez resolver publiczny. Aktywowano host API w Caddy, wydano certyfikat Let's Encrypt i potwierdzono `200` na produkcyjnym `/health`.
- Dodano publiczną trasę `/opis`, link z `/instrukcja`, wdrożono web i potwierdzono `200` oraz brak nagłówka `X-Robots-Tag` dla `/opis`.
- Rozszerzono instrukcję do 11 scenariuszy web/API. Test produkcyjny potwierdził trasy publiczne `200`, admin bez autoryzacji `401`, błędne podścieżki `404`, walidację kontaktu `400/202`, dashboard API `200` oraz zdrowie wszystkich kontenerów.
- Zdiagnozowano Quickplay: ogólny host Docker `api` rozwiązywał się do aliasów wielu projektów na sieci proxy. Zmieniono `ApiBaseUrl` na jednoznaczny `http://centrum-alarmowe-api:8080` i dodano ten host do `AllowedHosts` API.
- Po wdrożeniu poprawki `/api/user/dashboard` zwraca Quickplay `ok`, scenariusz `scenario.verticalslice.quickplay`, 3 incydenty i 4 role; skonfigurowane konto admina przechodzi `/admin` z kodem `200`.
- Wykonano końcowy preflight i `docker compose config`; Caddy validate, 11 tras HTTP, Quickplay, admin, robots separation i stan trzech kontenerów — PASS. Build Release oraz 7 testów Quickplay/Admin — PASS.
