<!-- audit-2026-10-14 -->

# Zadania programisty i administratora — centrumalarmowe

Data: 2026-10-14. SHA: `5fa7f8d3621662d0aecf0fa23040a3541d9071c8`.
Status: **GOTOWY PROGRAMISTYCZNIE / RELEASE CANDIDATE.**

## Programista

- [x] Domknięte konta, sesje coop/reconnect, AI fallback, finalny content, zintegrowany klient Blazor WebAssembly oraz Stride/Windows.
- [x] Sprawdzone i naprawione zgłoszenia w kodzie; testy jednostkowe, integracyjne i smoke w 100% zielone (274/274 pass, 0 fail, 0 skipped).
- [x] Wykonany pełny build/test/smoke w Debug i Release (`tools/verify.ps1`: ALL GATES PASS).
- [x] Zoptymalizowany parsing akcji w `SessionService` (single pass JSON).
- [x] Zrefaktoryzowany `Alarm112.AdminWeb` (z 1720 linii wydzielone moduły DTOs, Fetcher, Endpoints).
- [x] Przygotowane assety i manifesty sklepowe w `play/` dla wersji Android/Google Play.

## Administrator / operator (wdrożenie VPS / release)

- [ ] Potwierdzić mapowanie domen DNS/TLS do kontenerów (`alarm112_api:8080`, `alarm112_admin:8080`).
- [ ] Dostarczyć sekrety produkcyjne (`JWT_SIGNING_KEY`, `POSTGRES_PASSWORD`, `REDIS_PASSWORD`, `ADMIN_PASSWORD`) wyłącznie przez zmienne środowiskowe na serwerze.
- [ ] Wykonać snapshot bazy PostgreSQL i wolumenów zgodnie ze skryptami w `deploy/ovh/backup.sh`.
- [ ] Uruchomić wdrożenie ze skryptu `deploy/ovh/deploy-update.sh` lub `docker compose -f infra/docker-compose.prod.yml up -d`.
- [ ] Zweryfikować healthchecki produkcyjne: `GET https://${DOMAIN}/health` oraz `/health/live` / `/health/ready`.
