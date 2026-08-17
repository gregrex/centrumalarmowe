# Checklista production-ready — 112: Centrum Alarmowe

## Wymagania obowiązkowe (MUST)

### Bezpieczeństwo

- [ ] `JWT_SIGNING_KEY` — min. 32 znaki, unikalne na środowisko, nigdy nie commitowane
- [ ] `ADMIN_PASSWORD` — min. 12 znaków, złożone, inne niż w dev/staging
- [ ] `POSTGRES_PASSWORD` / `REDIS_PASSWORD` — silne, rotowane
- [ ] `ASPNETCORE_ENVIRONMENT=Production` — wyłącza Swagger, dev-token endpoint, włącza auth
- [ ] `REQUIRE_AUTH=true` — wymusza JWT na wszystkich endpointach API i SignalR
- [ ] HTTPS aktywne — TLS termination przez Caddy (`infra/docker-compose.proxy.yml`) lub load balancer
- [ ] CORS — `Cors:AllowedOrigins` ustawione tylko na produkcyjne domeny
- [ ] Rate limiting — skonfigurowany i testowany pod obciążeniem
- [ ] Security headers — HSTS, CSP, X-Frame-Options, X-Content-Type-Options aktywne
- [ ] Brak hardcoded secrets w kodzie i konfiguracji

### Infrastruktura

- [ ] PostgreSQL — wolumen trwały (nie `tmpfs`), backup skonfigurowany
- [ ] Redis — AOF lub RDB persistence włączone, backup
- [ ] Health checks — `GET /health/live` i `GET /health/ready` dostępne z load balancera
- [ ] Restart policies — `restart: unless-stopped` lub `always` na wszystkich serwisach
- [x] Migracje DB — API automatycznie aplikuje migracje schematu i seedowanie przy starcie (DbUp)
- [ ] Zasoby — CPU i memory limits skonfigurowane w docker-compose

### Monitoring i logowanie

- [ ] Serilog → compact JSON → agregacja logów (ELK, Loki, CloudWatch lub podobne)
- [ ] `X-Correlation-Id` propagowany do logów
- [ ] Alert na `GET /health/ready` zwracające 503
- [ ] Alert na rate limit przekroczony (HTTP 429)
- [ ] Alert na 5xx errors > threshold

### Konfiguracja

- [ ] `.env` na serwerze — poza repozytorium, odpowiednie uprawnienia (600)
- [ ] `appsettings.Production.json` — brak sensitive data, tylko nie-sekretne defaults
- [ ] `ContentBundles:DataRoot` — wskazuje na właściwy katalog z JSON bundles

---

## Zalecane (SHOULD)

- [ ] Reverse proxy przed API i AdminWeb (Caddy, nginx, traefik)
- [ ] TLS certyfikat — Let's Encrypt przez Caddy (automatyczny renewal)
- [ ] CDN dla statycznych assetów AdminWeb
- [ ] Backup bazy danych — cykliczny, testowany restore
- [ ] Runbook operacyjny — restart procedury, rollback, eskalacja
- [ ] Monitoring dashboard — czas odpowiedzi p50/p95, error rate, active sessions
- [ ] Penetration testing — przed pierwszym publicznym launch
- [ ] Dependency scanning — regularne sprawdzanie CVE w pakietach NuGet

---

## Weryfikacja wdrożenia

### 1. Build i testy

```powershell
dotnet build Alarm112.sln --configuration Release
dotnet test Alarm112.sln --configuration Release
```

Oczekiwane: 0 błędów, 0 ostrzeżeń, 155/155 testów zielonych.

### 2. Docker build

```powershell
docker compose -f infra\docker-compose.yml build
```

### 3. Start stack

```powershell
docker compose -f infra\docker-compose.yml up -d
```

### 4. Health check

```powershell
Invoke-RestMethod http://localhost:5080/health/ready
# Oczekiwane: { "ok": true, ... }
```

### 5. Weryfikacja endpointów

```powershell
.\tools\verify.ps1
```

### 6. Weryfikacja auth (produkcja)

```powershell
# Próba dostępu bez tokena — musi zwrócić 401
Invoke-RestMethod http://localhost:5080/api/sessions -Method GET
# Oczekiwane: 401 Unauthorized
```

### 7. Panel admina

- Otworzyć `https://[domena]/admin`
- Zalogować się credentials z `.env`
- Sprawdzić wszystkie metryki — API status, sesje, content, incydenty, jednostki

---

## Konta i dane demo

### Panel admina

- Login: wartość `ADMIN_USERNAME` z `.env`
- Hasło: wartość `ADMIN_PASSWORD` z `.env`
- Adres: `https://[domena]/admin`

### Gracz — API dev token (tylko dev/staging!)

```powershell
$body = @{ subject = "demo-player"; role = "Dispatcher" } | ConvertTo-Json
Invoke-RestMethod -Method POST http://localhost:5080/auth/dev-token -ContentType "application/json" -Body $body
```

### Sesja demo

```powershell
$token = "<token z dev-token>"
$headers = @{ Authorization = "Bearer $token" }
Invoke-RestMethod -Method POST http://localhost:5080/api/sessions/demo -Headers $headers
```

---

## Ryzyka i otwarte punkty

| Ryzyko | Poziom | Mitygacja |
|---|---|---|
| Brak trwałych kont graczy | HIGH | Zaplanowane w kolejnej wersji; dev-token tylko w dev |
| AdminWeb Basic Auth | MEDIUM | Wystarczające dla beta; produkcja → OAuth2/OIDC |
| Stride client niekompletny | MEDIUM | Backend gotowy; client UI wymaga dodatkowej pracy |
| Bot AI rule-based | LOW | Wystarczające dla demo; ML opcjonalne w przyszłości |
| Brak brute-force protection na /admin | MEDIUM | Rate limiting 240 req/min/IP; HTTPS + firewall |

---

## Definition of Done — production release

- [x] Build: 0 błędów, 0 ostrzeżeń
- [x] Testy: 155/155 zielonych
- [x] Docker: build i uruchomienie bez błędów
- [x] Health endpoints: /health/live i /health/ready odpowiadają
- [x] Landing page: profesjonalne teksty, responsywność, formularze
- [x] User dashboard: dane z API, rich UI
- [x] Admin panel: metryki live, SVG icons, log feed
- [x] Security: JWT, RBAC, rate limiting, security headers, audit logging
- [x] Content pipeline: walidacja JSON bundles
- [x] Dokumentacja: README, checklista, deploy guide, konta demo
- [ ] HTTPS: TLS aktywne (wymaga konfiguracji domeny)
- [ ] Persistent user accounts: kolejna faza rozwoju
- [ ] Stride client: pełna produkcyjna implementacja
