# DEPLOY.md — wdrożenie produkcyjne

## Założenia

Aktualny rekomendowany model wdrożenia:

- API i AdminWeb w Docker Compose,
- PostgreSQL i Redis w tym samym stacku albo jako usługi zarządzane,
- reverse proxy / HTTPS realizowane przez infrastrukturę zewnętrzną (np. Nginx, Caddy, Traefik, ingress).

Repo zawiera teraz **opcjonalny** sample reverse proxy dla Caddy w:

- `infra/Caddyfile`
- `infra/docker-compose.proxy.yml`

Możesz go użyć na local/stage albo zastąpić własnym proxy/infrastructure ingress.

---

## 1. Wymagane zmienne środowiskowe

Skopiuj:

```bash
cp infra/.env.example infra/.env
```

W produkcji ustaw co najmniej:

```dotenv
ASPNETCORE_ENVIRONMENT=Production

POSTGRES_DB=alarm112
POSTGRES_USER=alarm112app
POSTGRES_PASSWORD=<silne_haslo>

REDIS_PASSWORD=<silne_haslo>

JWT_SIGNING_KEY=<minimum_32_znaki>
REQUIRE_AUTH=true

ADMIN_USERNAME=<admin_login>
ADMIN_PASSWORD=<silne_haslo_admina>
```

---

## 2. Security posture dla prod

- `appsettings.Production.json` już wymusza:
  - `RequireAuth=true`
  - `EnableDevTokenEndpoint=false`
  - `Swagger:Enabled=false`
- sekret JWT musi być dostarczony z env i mieć minimum 32 znaki
- AdminWeb nie powinien być wystawiany publicznie bez dodatkowych ograniczeń sieciowych / reverse proxy / allowlisty
- `/admin`, `/opis` i `/instrukcja` są chronione tym samym Basic Auth; hasło przechowuj wyłącznie w sekretach środowiska lub lokalnym, ignorowanym `haslo.md`

---

## 3. Start

```bash
docker compose -f infra/docker-compose.yml up -d --build
docker compose -f infra/docker-compose.yml ps
```

Kontrole po starcie:

```bash
curl http://localhost:5080/health/live
curl http://localhost:5080/health/ready
```

`/health/ready` powinno zwrócić `ok=true`. Jeśli zwraca `503`, najpierw napraw brakujące bundla, konfigurację lub połączenie do store.

---

## 4. Migracje i persistence

- schematy SQL są w `db/schema/`, a dane początkowe w `db/seeds/`
- API automatycznie aplikuje migracje schematu i seedowanie danych przy każdym starcie aplikacji przy użyciu biblioteki **DbUp**.
- Nie jest wymagany osobny serwis `migrate` w Dockerze.
- `PostgresSessionStore` nadal sam dba o tabelę `sessions`, jeśli jej nie ma.

Ręczne uruchomienie migracji nadal jest dostępne:

```powershell
.\tools\run-migrations.ps1
```

---

## 5. Reverse proxy i HTTPS

Wystawiaj publicznie tylko proxy:

- `/` -> AdminWeb
- `/api/*` i `/hubs/session` -> API

Proxy powinno:
- terminować TLS,
- przekazywać nagłówki reverse-proxy,
- ograniczać dostęp do `/admin` i `/api/admin/*`,
- logować requesty i wspierać health probes.

Przykład lokalnego uruchomienia z Caddy:

```bash
docker compose -f infra/docker-compose.yml -f infra/docker-compose.proxy.yml up -d --build
```

Domyślne wejście:

- `http://localhost:5090/`
- `http://localhost:5090/app`
- `http://localhost:5090/admin`
- `http://localhost:5090/api/...`

---

## 6. Runbook po wdrożeniu

1. `curl /health/live`
2. `curl /health/ready`
3. otwórz `/` i `/app`, aby potwierdzić publiczny surface
4. otwórz `/admin` i zaloguj się kontem admina
5. sprawdź `GET /api/admin/dashboard`
6. uruchom próbne `POST /api/sessions/demo`

---

## 7. Weryfikacja security

```bash
# 1. Sprawdź security headers
curl -I https://[domena]/
# Oczekiwane nagłówki: Strict-Transport-Security, Content-Security-Policy,
# X-Frame-Options: DENY, X-Content-Type-Options: nosniff

# 2. Sprawdź że dev-token jest wyłączony w produkcji
curl -X POST https://[domena]/api/auth/dev-token
# Oczekiwane: 404 Not Found

# 3. Sprawdź że Swagger jest wyłączony w produkcji
curl https://[domena]/swagger
# Oczekiwane: 404 Not Found

# 4. Sprawdź CORS
curl -H "Origin: https://evil.example.com" https://[domena]/api/reference-data
# Oczekiwane: brak nagłówka Access-Control-Allow-Origin dla niezaufanego origin
```

---

## 8. Checklista przed launch

Szczegółowa checklista: `docs/PRODUCTION_CHECKLIST.md`

Dla wdrożenia na współdzielonym VPS (OVH + shared Caddy + `sslip.io`) użyj gotowego runbooka:
- `docs/DEPLOY_OVH_SSLIP.md`
- `infra/docker-compose.server.yml`
- `infra/Caddyfile.centrumalarmowe.snippet`

Minimum:
- [ ] Wszystkie zmienne środowiskowe ustawione
- [ ] `ASPNETCORE_ENVIRONMENT=Production`
- [ ] `REQUIRE_AUTH=true`
- [ ] HTTPS aktywne
- [ ] `curl /health/ready` zwraca `ok=true`
- [ ] Panel admina dostępny i wymaga hasła
- [ ] 155/155 testów zielonych

---

## 9. Główne braki przed pełnym launch

- Trwałe konta użytkowników (rejestracja, logowanie, profil gracza),
- Klient Stride — pełna produkcyjna implementacja HUD i networking,
- Monitoring zewnętrzny (Grafana, Datadog lub podobne),
- Szersze scenariusze produkcyjne zamiast demo/showcase flows.
