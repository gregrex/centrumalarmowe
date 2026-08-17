# Deploy produkcyjny (OVH VPS + współdzielony Caddy + sslip.io)

Ten runbook zakłada:
- VPS: Ubuntu 22.04
- jeden wspólny Caddy na hoście,
- uruchomienie aplikacji w Docker Compose,
- brak konfliktu z innymi projektami (unikalne nazwy + porty + localhost bind).

## 1. Domena i endpointy

- Publiczny host: `centrumalarmowe.51-254-140-87.sslip.io`
- Web/Landing/Admin: `https://centrumalarmowe.51-254-140-87.sslip.io/`
- API: `https://centrumalarmowe.51-254-140-87.sslip.io/api/...`
- Health: `https://centrumalarmowe.51-254-140-87.sslip.io/health/live`

## 2. Instalacja zależności na serwerze

```bash
sudo apt-get update
sudo apt-get install -y ca-certificates curl gnupg git

# Docker Engine + Compose plugin (jeśli brak)
if ! command -v docker >/dev/null 2>&1; then
  curl -fsSL https://get.docker.com | sh
  sudo usermod -aG docker "$USER"
fi
docker --version
docker compose version
```

## 3. Klon repo i przygotowanie env

```bash
sudo mkdir -p /opt/centrumalarmowe
sudo chown -R "$USER":"$USER" /opt/centrumalarmowe
git clone <URL_REPO> /opt/centrumalarmowe
cd /opt/centrumalarmowe

cp infra/env/stack.prod.env.example infra/env/stack.prod.env
cp infra/env/backend.prod.env.example infra/env/backend.prod.env
cp infra/env/web.prod.env.example infra/env/web.prod.env
```

Uzupełnij sekrety:
- `infra/env/stack.prod.env`: `POSTGRES_PASSWORD`, `REDIS_PASSWORD`
- `infra/env/backend.prod.env`: `Security__Jwt__SigningKey`
- `infra/env/web.prod.env`: `AdminAuth__Password`, `ApiAuth__Jwt__SigningKey` (musi być identyczny jak backend)

## 4. Alokacja wolnych portów (bez konfliktu z innymi projektami)

Jeśli masz plik `dane_serwera.txt`, zweryfikuj go. Niezależnie uruchom runtime check:

```bash
./tools/allocate-ports.sh
```

Wpisz wynik do `infra/env/stack.prod.env`:
- `API_HOST_PORT=<wolny_port>`
- `WEB_HOST_PORT=<wolny_port>`

Domyślna, bezpieczna propozycja: `17680` (API), `17681` (WEB), bindowane do `127.0.0.1`.

## 5. Caddy (shared reverse proxy)

1. Otwórz systemowy `Caddyfile` hosta.
2. Wklej blok z `infra/Caddyfile.centrumalarmowe.snippet`.
3. Przeładuj Caddy:

```bash
sudo caddy validate --config /etc/caddy/Caddyfile
sudo systemctl reload caddy
```

## 6. Deploy

```bash
chmod +x tools/deploy-prod.sh tools/smoke-prod.sh tools/allocate-ports.sh
./tools/deploy-prod.sh
```

## 7. Smoke testy

```bash
./tools/smoke-prod.sh
```

Ręcznie:

```bash
curl -I https://centrumalarmowe.51-254-140-87.sslip.io/
curl -fsS https://centrumalarmowe.51-254-140-87.sslip.io/health/live
curl -fsS https://centrumalarmowe.51-254-140-87.sslip.io/health/ready
curl -fsS https://centrumalarmowe.51-254-140-87.sslip.io/api/reference-data
```

## 8. Aktualizacje wersji

Każda aktualizacja:

```bash
cd /opt/centrumalarmowe
./tools/deploy-prod.sh
```

Skrypt robi:
1. `git pull --ff-only`
2. `docker compose up -d --build --remove-orphans`
3. smoke tests

## 9. Bezpieczeństwo i izolacja

- Baza i Redis nie mają ekspozycji portów na hosta.
- API/Web są bindowane wyłącznie do `127.0.0.1`.
- Wymuszony tryb `Production` i `Security__RequireAuth=true`.
- Unikalne nazewnictwo stacku: `centrumalarmowe_*`.
- Sekrety tylko w plikach `.env` na serwerze (nie commitować).
