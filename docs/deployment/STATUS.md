# Status wdrożenia

- Projekt: 112: Centrum Alarmowe
- Marketingowa nazwa produktu: 112: Centrum Alarmowe
- Slug techniczny: centrum-alarmowe
- Wybrany serwer: SERVER_2 — `gbcom2` / `51.38.129.135`
- Aktualna faza: N — publikacja i smoke test aktualnej wersji
- Stan: DEPLOYED_CURRENT_BUILD_SMOKE_TESTED
- Ostatni odczytowy preflight: na `gbcom2` działają kontenery `centrum-alarmowe-api` oraz
  `centrum-alarmowe-web` z `/opt/apps/centrum-alarmowe`; oba są zdrowe i podłączone do
  `gbcom_proxy`.
- Bieżąca paczka została dostarczona po checksumie SHA-256, a przed każdą podmianą wykonano
  backup źródeł, `.env` i dump bazy w `/home/ubuntu/backups/centrum-alarmowe-*`.
- Kontenery `centrum-alarmowe-api/web/db` są zdrowe. Publiczne `/`, `/app`, `/game/`, strony
  prawne, `robots.txt` i `sitemap.xml` zwracają HTTP 200.
- Produkcyjny przepływ gry został sprawdzony: sesja demo, snapshot (`2` incydenty, `3` jednostki)
  i dispatch zakończyły się `accepted=true`, `resultCode=ok`.
- Chroniony `/api/admin/ads/readiness` jest wdrożony; anonimowy dostęp zwraca `401`, a panel
  administracyjny pokazuje stan konfiguracji reklam/CMP/SSV bez ujawniania sekretów.
- Publiczny callback `/api/admob/ssv/reward` jest wdrożony i bez podpisu odrzuca żądanie `400`;
  produkcyjne flagi reklam pozostają wyłączone.
- Ścieżki `/api/rewarded-ads/*` są publicznie dostępne dla anonimowego klienta wyłącznie jako
  fail-closed bramka; grant wymaga poprawnego SSV i konfiguracji produkcyjnej.
- Katalog na VPS nadal nie jest repozytorium Git; kolejne aktualizacje wykonuje się przez
  `deploy/ovh/deploy-update.sh` z checksumowaną paczką i backupem.
- Ostatnia aktualizacja przeszła przez nowy skrypt pakietowy; backupy obejmują źródła, `.env`,
  dump bazy i fragment Caddy.
- Ostatnia paczka v28: `centrumalarmowe-android-ads-20260831095936.tar.gz` (SHA-256:
  `226A4BDB52DCFA5DA377719144FA428EBC2B773D7AC2E26DF62D4D275C95E810`); backup wdrożeniowy:
  `/home/ubuntu/backups/centrum-alarmowe/20260831T095948Z`.
- Paczka nie zawiera `.env`; skrypt aktualizacji odrzuca paczki z sekretnym plikiem, który
  pozostaje wyłącznie na VPS.
- Pozostaje osobna kontrola gotowości prawnej, CMP/SSV, reklam i urządzeń mobilnych.
- Data ostatniego wdrożenia i kontroli UTC: 2026-08-31 09:59
- Read-only HTTPS recheck 2026-10-19: API `https://api.centrumalarmowe.gbcom.pl/health` and
  `/health/ready` both return 200; health reports `Alarm112.Api` v26, `status=ready`,
  `PostgresSessionStore`, and successful content/database checks. Web
  `https://centrumalarmowe.gbcom.pl/health` returns 200 (`Alarm112.AdminWeb` v26). The API
  response does not expose the deployed source SHA; this probe does not verify backup,
  restore, rollback, or the locally current source revision.
- Read-only SSH audit of `gbcom2` on 2026-10-19 found the API, web, and PostgreSQL containers
  healthy and up for seven weeks. The latest visible backup directory is
  `20260831T095948Z`; its 15 MB `source.tar.gz` passes `gzip -t` (2,578 archive entries).
  The API image was created 2026-08-31 and has no `org.opencontainers.image.revision` label.
  Backup age and absent image provenance leave current-source deployment and restore readiness
  unverified.
- `deploy/ovh/backup.sh` now creates subsequent backup roots/snapshots with mode `0700` and
  files with mode `0600` (`umask 077`), writes `SHA256SUMS`, and verifies it. Rollback verifies
  the backup before making changes. This code has not been deployed; the inspected existing
  backup directories remain mode `0775` until a separately reviewed permission change.

## Read-only runtime recheck — 2026-10-20

The API `/health` and `/health/ready` endpoints returned HTTP 200 (`status=ready`, API version `v26`); Web `/health` also returned 200. The public `/game/` and `dotnet.js` returned 200, but a headless Chromium run at a 390×844 mobile viewport remained on `ŁADOWANIE STANOWISKA…`. The deployed client requested `/game/_framework/icudt_no_CJK.lfu7j35m59.dat` and received 404, and the deployed CSP blocked the external Google Fonts stylesheet. No gameplay session or mutating request was initiated.

The current local Release bundle from source SHA `6d3750a316f5186c6e5f4ae9fd77cc6410504cad` contains that fingerprinted ICU asset; local AdminWeb served it with HTTP 200 and its `/game/` CSP includes the required style/font sources. Local Chromium rendered the game heading at 390×844 with no browser errors. This contrast indicates the remote deployment is not the current coherent source bundle. The host does not expose an exact source SHA. A reviewed deployment of the matching AdminWeb + Web bundle and a post-deploy browser smoke are still required; no production mutation was made during this recheck.
