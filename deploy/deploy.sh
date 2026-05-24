#!/usr/bin/env bash
# =============================================================================
# 112: Centrum Alarmowe — Production Deploy Script
# Uruchamiaj na serwerze produkcyjnym jako: bash deploy.sh
#
# Wymagania wstępne:
#   - Docker Engine >= 24
#   - Docker Compose plugin (docker compose)
#   - Git
#   - Plik infra/.env z produkcyjnymi sekretami
# =============================================================================

set -euo pipefail

# ── Konfiguracja ──────────────────────────────────────────────────────────────
REPO_DIR="${REPO_DIR:-/opt/alarm112}"
DEPLOY_USER="${DEPLOY_USER:-ubuntu}"
COMPOSE_PROJECT="alarm112"
COMPOSE_DIR="${REPO_DIR}/infra"
LOG_FILE="/var/log/alarm112_deploy.log"
BRANCH="${DEPLOY_BRANCH:-main}"

# Kolory
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
NC='\033[0m'

log()  { echo -e "${GREEN}[$(date '+%H:%M:%S')] ✓ $*${NC}" | tee -a "$LOG_FILE"; }
warn() { echo -e "${YELLOW}[$(date '+%H:%M:%S')] ⚠ $*${NC}" | tee -a "$LOG_FILE"; }
err()  { echo -e "${RED}[$(date '+%H:%M:%S')] ✗ $*${NC}" | tee -a "$LOG_FILE"; exit 1; }

echo "============================================================" | tee -a "$LOG_FILE"
log "Alarm112 Deploy — $(date)"
echo "============================================================" | tee -a "$LOG_FILE"

# ── Sprawdź wymagania ─────────────────────────────────────────────────────────
command -v docker  >/dev/null 2>&1 || err "Docker nie jest zainstalowany."
docker compose version >/dev/null 2>&1 || err "Docker Compose plugin nie jest zainstalowany."
command -v git     >/dev/null 2>&1 || err "Git nie jest zainstalowany."

# ── Sprawdź .env ──────────────────────────────────────────────────────────────
ENV_FILE="${COMPOSE_DIR}/.env"
if [[ ! -f "$ENV_FILE" ]]; then
    err "Brak pliku ${ENV_FILE}. Skopiuj infra/.env.production.template do infra/.env i uzupełnij sekrety."
fi

# Sprawdź czy nie ma CHANGE_ME w .env
if grep -q "CHANGE_ME" "$ENV_FILE"; then
    err "Plik .env zawiera niezainicjowane zmienne (CHANGE_ME). Uzupełnij sekrety przed deploym."
fi

log "Plik .env — OK"

# ── Pull najnowszego kodu ─────────────────────────────────────────────────────
log "Pobieranie najnowszej wersji kodu (branch: ${BRANCH})..."
cd "$REPO_DIR"

# Zapisz aktualny commit przed aktualizacją
PREV_COMMIT=$(git rev-parse --short HEAD 2>/dev/null || echo "nieznany")

git fetch origin "$BRANCH"
git reset --hard "origin/${BRANCH}"
git clean -fd

NEW_COMMIT=$(git rev-parse --short HEAD)
log "Commit: ${PREV_COMMIT} → ${NEW_COMMIT}"

# ── Sprawdź porty ─────────────────────────────────────────────────────────────
source "$ENV_FILE"
API_PORT="${API_PORT:-7580}"
ADMIN_PORT="${ADMIN_PORT:-7581}"

check_port() {
    local port=$1
    local name=$2
    if ss -tlnp 2>/dev/null | grep -q ":${port} "; then
        OWNER=$(ss -tlnp 2>/dev/null | grep ":${port} " | awk '{print $NF}' | head -1)
        # Sprawdź czy to nasz własny kontener
        if docker ps --format '{{.Ports}}' | grep -q "0.0.0.0:${port}->"; then
            warn "Port ${port} (${name}) zajęty przez kontener Docker — będzie zastąpiony."
        else
            err "Port ${port} (${name}) jest zajęty przez: ${OWNER}. Zmień ${name//_PORT/}_PORT w .env."
        fi
    fi
}

check_port "$API_PORT"   "API_PORT"
check_port "$ADMIN_PORT" "ADMIN_PORT"
log "Porty ${API_PORT} (API) i ${ADMIN_PORT} (Admin) — OK"

# ── Build obrazów ─────────────────────────────────────────────────────────────
log "Budowanie obrazów Docker (może potrwać kilka minut)..."
cd "$COMPOSE_DIR"

docker compose \
    -p "$COMPOSE_PROJECT" \
    -f docker-compose.prod.yml \
    build \
    --pull \
    --no-cache \
    api admin \
    2>&1 | tee -a "$LOG_FILE"

log "Build — OK"

# ── Zatrzymaj stare kontenery ─────────────────────────────────────────────────
log "Zatrzymywanie starych kontenerów (jeśli działają)..."
docker compose \
    -p "$COMPOSE_PROJECT" \
    -f docker-compose.prod.yml \
    stop api admin 2>/dev/null || true

# ── Uruchom stack ─────────────────────────────────────────────────────────────
log "Uruchamianie stack'u (DB → Redis → API → Admin)..."
docker compose \
    -p "$COMPOSE_PROJECT" \
    -f docker-compose.prod.yml \
    up -d \
    --remove-orphans

# ── Czekaj na health checks ───────────────────────────────────────────────────
log "Oczekiwanie na gotowość serwisów..."
MAX_WAIT=120
ELAPSED=0

wait_healthy() {
    local name=$1
    local container="${COMPOSE_PROJECT}_${name}_1"
    # Spróbuj też z separatorem _ (stara konwencja)
    if ! docker ps --format '{{.Names}}' | grep -q "alarm112.${name}\|alarm112_${name}"; then
        container=$(docker ps --format '{{.Names}}' | grep "$name" | head -1)
    fi

    while [[ $ELAPSED -lt $MAX_WAIT ]]; do
        STATUS=$(docker inspect --format='{{.State.Health.Status}}' "$container" 2>/dev/null || echo "unknown")
        if [[ "$STATUS" == "healthy" ]]; then
            log "Kontener ${name} — healthy"
            return 0
        fi
        sleep 5
        ELAPSED=$((ELAPSED + 5))
        echo -n "." 
    done
    err "Kontener ${name} nie osiągnął stanu 'healthy' w ciągu ${MAX_WAIT}s. Sprawdź logi: docker logs ${container}"
}

wait_healthy "alarm112_db"
wait_healthy "alarm112_api"
wait_healthy "alarm112_admin"

# ── Smoke test ────────────────────────────────────────────────────────────────
log "Podstawowy smoke test..."

API_URL="http://localhost:${API_PORT}"
ADMIN_URL="http://localhost:${ADMIN_PORT}"

# Health check API
HTTP_CODE=$(curl -s -o /dev/null -w "%{http_code}" "${API_URL}/health" --max-time 10)
if [[ "$HTTP_CODE" == "200" ]]; then
    log "API health check — ${HTTP_CODE} OK"
else
    err "API health check zwrócił ${HTTP_CODE}. Sprawdź logi: docker logs alarm112_api"
fi

# Health check Admin
HTTP_CODE=$(curl -s -o /dev/null -w "%{http_code}" "${ADMIN_URL}/health" --max-time 10)
if [[ "$HTTP_CODE" == "200" ]]; then
    log "Admin health check — ${HTTP_CODE} OK"
else
    warn "Admin health check zwrócił ${HTTP_CODE} (endpoint może nie istnieć — sprawdź ręcznie)."
fi

# ── Podsumowanie ──────────────────────────────────────────────────────────────
echo ""
echo "============================================================"
log "Deploy zakończony pomyślnie!"
echo "  API:         http://localhost:${API_PORT}"
echo "  Admin panel: http://localhost:${ADMIN_PORT}"
echo "  Domena:      https://${DOMAIN:-centrumalarmowe.gbcom1.vps.ovh.net}"
echo ""
echo "  Logi:  docker compose -p alarm112 logs -f --tail=50"
echo "  Stop:  docker compose -p alarm112 -f infra/docker-compose.prod.yml down"
echo "============================================================"
