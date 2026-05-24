#!/usr/bin/env bash
# =============================================================================
# 112: Centrum Alarmowe — Smoke Tests
# Uruchamiaj po każdym deployu: bash smoke-test.sh [DOMENA]
# Przykład: bash smoke-test.sh centrumalarmowe.gbcom1.vps.ovh.net
# =============================================================================

set -euo pipefail

DOMAIN="${1:-centrumalarmowe.gbcom1.vps.ovh.net}"
API_PORT="${API_PORT:-7580}"
ADMIN_PORT="${ADMIN_PORT:-7581}"

GREEN='\033[0;32m'
RED='\033[0;31m'
YELLOW='\033[1;33m'
NC='\033[0m'

PASS=0
FAIL=0

check() {
    local desc=$1
    local url=$2
    local expected_code=${3:-200}
    local method=${4:-GET}

    HTTP_CODE=$(curl -s -o /dev/null -w "%{http_code}" \
        -X "$method" \
        --max-time 15 \
        --connect-timeout 5 \
        "$url" 2>/dev/null)

    if [[ "$HTTP_CODE" == "$expected_code" ]]; then
        echo -e "${GREEN}  ✓ PASS${NC}  [${HTTP_CODE}]  ${desc}"
        PASS=$((PASS + 1))
    else
        echo -e "${RED}  ✗ FAIL${NC}  [${HTTP_CODE} ≠ ${expected_code}]  ${desc}  (${url})"
        FAIL=$((FAIL + 1))
    fi
}

check_body() {
    local desc=$1
    local url=$2
    local expected_text=$3

    BODY=$(curl -s --max-time 15 --connect-timeout 5 "$url" 2>/dev/null)
    if echo "$BODY" | grep -q "$expected_text"; then
        echo -e "${GREEN}  ✓ PASS${NC}  [body zawiera '${expected_text}']  ${desc}"
        PASS=$((PASS + 1))
    else
        echo -e "${RED}  ✗ FAIL${NC}  [brak '${expected_text}' w body]  ${desc}  (${url})"
        FAIL=$((FAIL + 1))
    fi
}

echo ""
echo "═══════════════════════════════════════════════════════════"
echo "  112: Centrum Alarmowe — Smoke Tests"
echo "  Domena: ${DOMAIN}"
echo "  API port (lokalnie): ${API_PORT}   Admin port: ${ADMIN_PORT}"
echo "═══════════════════════════════════════════════════════════"

# ── 1. Bezpośrednie testy lokalne (z serwera) ─────────────────────────────────
echo ""
echo -e "${YELLOW}[1/3] Bezpośrednie testy lokalne (localhost)${NC}"

check "API /health (lokalnie)" \
    "http://localhost:${API_PORT}/health"

check_body "API /health — status healthy" \
    "http://localhost:${API_PORT}/health" \
    "Healthy\|healthy\|ok\|OK"

check "API /api/sessions lista" \
    "http://localhost:${API_PORT}/api/sessions" \
    "200"

check "Admin panel (lokalnie)" \
    "http://localhost:${ADMIN_PORT}/" \
    "200"

# ── 2. Testy przez Caddy (HTTPS) ──────────────────────────────────────────────
echo ""
echo -e "${YELLOW}[2/3] Testy przez Caddy (HTTPS / ${DOMAIN})${NC}"

check "Caddy → Admin panel — HTTPS 200" \
    "https://${DOMAIN}/"

check "Caddy → API /health — HTTPS 200" \
    "https://${DOMAIN}/health"

check "Caddy → API /api/sessions — HTTPS 200" \
    "https://${DOMAIN}/api/sessions"

# SignalR negotiate endpoint
check "Caddy → SignalR negotiate — 200" \
    "https://${DOMAIN}/hubs/session/negotiate?negotiateVersion=1" \
    "200" "POST"

# Weryfikacja redirect HTTP → HTTPS
HTTP_REDIR=$(curl -s -o /dev/null -w "%{http_code}" \
    --max-time 10 --connect-timeout 5 \
    "http://${DOMAIN}/" 2>/dev/null)
if [[ "$HTTP_REDIR" == "301" ]] || [[ "$HTTP_REDIR" == "308" ]]; then
    echo -e "${GREEN}  ✓ PASS${NC}  [${HTTP_REDIR}]  HTTP → HTTPS redirect"
    PASS=$((PASS + 1))
else
    echo -e "${YELLOW}  ~ WARN${NC}  [${HTTP_REDIR}]  HTTP → HTTPS redirect (oczekiwano 301/308)"
fi

# ── 3. Weryfikacja certyfikatu SSL ────────────────────────────────────────────
echo ""
echo -e "${YELLOW}[3/3] Certyfikat SSL${NC}"

CERT_INFO=$(echo | openssl s_client -connect "${DOMAIN}:443" -servername "${DOMAIN}" 2>/dev/null \
    | openssl x509 -noout -subject -dates 2>/dev/null || echo "ERROR")

if [[ "$CERT_INFO" == "ERROR" ]]; then
    echo -e "${RED}  ✗ FAIL${NC}  Nie można pobrać informacji o certyfikacie"
    FAIL=$((FAIL + 1))
else
    echo -e "${GREEN}  ✓ PASS${NC}  Certyfikat SSL — OK"
    echo "       ${CERT_INFO}"
    PASS=$((PASS + 1))
fi

# ── Podsumowanie ──────────────────────────────────────────────────────────────
echo ""
echo "═══════════════════════════════════════════════════════════"
TOTAL=$((PASS + FAIL))
if [[ $FAIL -eq 0 ]]; then
    echo -e "${GREEN}  WYNIK: ${PASS}/${TOTAL} testów zdanych — WSZYSTKO OK ✓${NC}"
    EXIT_CODE=0
else
    echo -e "${RED}  WYNIK: ${PASS}/${TOTAL} zdanych, ${FAIL} FAILED ✗${NC}"
    echo ""
    echo "  Debugowanie:"
    echo "    docker compose -p alarm112 logs --tail=50 api"
    echo "    docker compose -p alarm112 logs --tail=50 admin"
    echo "    docker compose -p alarm112 ps"
    EXIT_CODE=1
fi
echo "═══════════════════════════════════════════════════════════"
exit $EXIT_CODE
