# 🚀 Instrukcja wdrożenia — 112: Centrum Alarmowe
# Serwer: 51.254.140.87 | Ubuntu 22.04 | OVH VPS
# Subdomena: centrumalarmowe.gbcom1.vps.ovh.net

---

## Krok 0 — Połącz się z serwerem

```bash
ssh ubuntu@51.254.140.87
```

---

## Krok 1 — Zainstaluj Docker (jeśli nie ma)

```bash
# Sprawdź czy Docker jest zainstalowany
docker --version && docker compose version

# Jeśli NIE MA — zainstaluj:
sudo apt-get update
sudo apt-get install -y ca-certificates curl gnupg lsb-release

sudo install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg \
    | sudo gpg --dearmor -o /etc/apt/keyrings/docker.gpg
sudo chmod a+r /etc/apt/keyrings/docker.gpg

echo \
  "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] \
  https://download.docker.com/linux/ubuntu $(lsb_release -cs) stable" \
  | sudo tee /etc/apt/sources.list.d/docker.list > /dev/null

sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io \
    docker-buildx-plugin docker-compose-plugin

# Dodaj usera ubuntu do grupy docker
sudo usermod -aG docker ubuntu
newgrp docker

# Weryfikacja
docker --version
docker compose version
```

---

## Krok 2 — Sprawdź zajęte porty

```bash
# Sprawdź czy porty 7580 i 7581 są wolne
ss -tlnp | grep -E ':(7580|7581) '
# Jeśli brak output → porty wolne → OK

# Sprawdź ogólnie co jest zajęte:
ss -tlnp | grep -E ':(80|443|3000|5080|5081|5090|7580|7581) '
```

Jeśli porty 7580/7581 są zajęte → zmień `API_PORT` i `ADMIN_PORT` w `.env` (patrz Krok 4).

---

## Krok 3 — Sklonuj repozytorium

```bash
sudo mkdir -p /opt/alarm112
sudo chown ubuntu:ubuntu /opt/alarm112
cd /opt/alarm112

git clone https://github.com/gregrex/centrumalarmowe.git .
# LUB jeśli repo jest prywatne, użyj deploy key lub HTTPS z tokenem:
# git clone https://TWOJ_TOKEN@github.com/gregrex/centrumalarmowe.git .
```

---

## Krok 4 — Utwórz produkcyjny plik .env

```bash
cd /opt/alarm112/infra

# Kopiuj template
cp .env.production.template .env

# Wygeneruj silne sekrety i uzupełnij .env
POSTGRES_PASS=$(openssl rand -base64 32)
REDIS_PASS=$(openssl rand -base64 32)
JWT_KEY=$(openssl rand -base64 48)
ADMIN_PASS=$(openssl rand -base64 16)

echo "POSTGRES_PASSWORD = $POSTGRES_PASS"
echo "REDIS_PASSWORD    = $REDIS_PASS"
echo "JWT_SIGNING_KEY   = $JWT_KEY"
echo "ADMIN_PASSWORD    = $ADMIN_PASS"

# ZAPISZ TE WARTOŚCI W BEZPIECZNYM MIEJSCU (np. menadżer haseł)!

# Otwórz .env i wklej wygenerowane wartości:
nano .env
```

Plik `.env` powinien zawierać (wszystkie CHANGE_ME zastąpione):
```
DOMAIN=centrumalarmowe.gbcom1.vps.ovh.net
ADMIN_EMAIL=admin@gbcom1.vps.ovh.net
POSTGRES_DB=alarm112
POSTGRES_USER=alarm112app
POSTGRES_PASSWORD=<wygenerowane>
REDIS_PASSWORD=<wygenerowane>
JWT_SIGNING_KEY=<wygenerowane>
ADMIN_USERNAME=admin
ADMIN_PASSWORD=<wygenerowane>
REQUIRE_AUTH=true
ASPNETCORE_ENVIRONMENT=Production
API_PORT=7580
ADMIN_PORT=7581
```

Zabezpiecz plik:
```bash
chmod 600 /opt/alarm112/infra/.env
```

---

## Krok 5 — Sprawdź DNS

Zaloguj się do panelu OVH i dodaj rekord DNS:
```
Typ: A
Nazwa: centrumalarmowe
Wartość: 51.254.140.87
TTL: 300
```

Weryfikacja (poczekaj na propagację DNS, ok. 5-15 min):
```bash
dig centrumalarmowe.gbcom1.vps.ovh.net A +short
# Powinno zwrócić: 51.254.140.87
```

---

## Krok 6 — Skonfiguruj Caddy

Znajdź plik konfiguracyjny istniejącego Caddy na serwerze:
```bash
# Sprawdź gdzie jest Caddyfile
find / -name "Caddyfile" 2>/dev/null
# Typowe lokalizacje: /etc/caddy/Caddyfile lub ~/caddy/Caddyfile lub w wolumenie Docker

# Jeśli Caddy działa jako kontener:
docker ps | grep caddy
docker inspect <caddy_container_name> | grep -A5 '"Mounts"'
```

Dodaj blok z pliku `deploy/caddy-alarm112.conf` do istniejącego Caddyfile:
```bash
# Przykład (dostosuj ścieżkę do Caddyfile):
cat /opt/alarm112/deploy/caddy-alarm112.conf | sudo tee -a /etc/caddy/Caddyfile

# Przeładuj Caddy (NIE restartuj — przeładuj aby nie tracić połączeń):
sudo caddy reload --config /etc/caddy/Caddyfile
# LUB jeśli Caddy w kontenerze:
docker exec <caddy_container> caddy reload --config /etc/caddy/Caddyfile
```

Upewnij się że port 80 i 443 jest dostępny z zewnątrz (firewall OVH):
```bash
# Sprawdź ufw
sudo ufw status
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
```

---

## Krok 7 — Uruchom deploy

```bash
cd /opt/alarm112

# Nadaj uprawnienia do wykonania skryptu
chmod +x deploy/deploy.sh

# Uruchom deploy
REPO_DIR=/opt/alarm112 bash deploy/deploy.sh
```

Skrypt automatycznie:
1. Pobierze najnowszy kod z gałęzi `main`
2. Zbuduje obrazy Docker (API + AdminWeb)
3. Uruchomi stack: PostgreSQL → Redis → API → Admin
4. Poczeka na health checks
5. Wykona podstawowy smoke test

---

## Krok 8 — Weryfikacja

```bash
# Pełny smoke test (przez HTTPS)
bash /opt/alarm112/deploy/smoke-test.sh centrumalarmowe.gbcom1.vps.ovh.net

# Sprawdź status kontenerów
docker compose -p alarm112 ps

# Oglądaj logi na żywo
docker compose -p alarm112 \
    -f /opt/alarm112/infra/docker-compose.yml \
    -f /opt/alarm112/infra/docker-compose.prod.yml \
    logs -f --tail=50
```

Oczekiwane wyniki:
- `https://centrumalarmowe.gbcom1.vps.ovh.net/` → Panel Admin (200 OK)
- `https://centrumalarmowe.gbcom1.vps.ovh.net/health` → `{"status":"Healthy"}` (200 OK)
- `https://centrumalarmowe.gbcom1.vps.ovh.net/api/sessions` → lista sesji (200 OK)

---

## Krok 9 — Klient mobilny Stride

W pliku `client-stride/Assets/Scripts/Runtime/Lobby/LobbyController.cs`
domyślny adres API został zaktualizowany na:
```
https://centrumalarmowe.gbcom1.vps.ovh.net
```

W Stride Editor:
1. Otwórz scenę z obiektem zawierającym `LobbyController`
2. W Inspectorze ustaw `Api Base Url` = `https://centrumalarmowe.gbcom1.vps.ovh.net`
3. Zbuduj aplikację mobilną (Build Settings → Android/iOS)

---

## Krok 10 — Aktualizacja (kolejne deploje)

```bash
cd /opt/alarm112
REPO_DIR=/opt/alarm112 bash deploy/deploy.sh
```

---

## Operacje rutynowe

```bash
# Status
docker compose -p alarm112 ps

# Logi API
docker compose -p alarm112 logs -f --tail=100 alarm112_api

# Logi Admin
docker compose -p alarm112 logs -f --tail=100 alarm112_admin

# Restart tylko API
docker compose -p alarm112 \
    -f /opt/alarm112/infra/docker-compose.yml \
    -f /opt/alarm112/infra/docker-compose.prod.yml \
    restart api

# Zatrzymaj cały stack
docker compose -p alarm112 \
    -f /opt/alarm112/infra/docker-compose.yml \
    -f /opt/alarm112/infra/docker-compose.prod.yml \
    down

# Backup bazy danych
docker exec alarm112_db pg_dump -U alarm112app alarm112 \
    | gzip > /opt/backups/alarm112_$(date +%Y%m%d_%H%M%S).sql.gz
```
