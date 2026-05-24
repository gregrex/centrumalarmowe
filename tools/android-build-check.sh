#!/usr/bin/env bash
# android-build-check.sh — pre-build validation for Android production build
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PASS=0; FAIL=0; WARN=0

ok()   { echo "  [OK]   $1"; ((PASS++)); }
fail() { echo "  [FAIL] $1"; ((FAIL++)); }
warn() { echo "  [WARN] $1"; ((WARN++)); }

echo "=== Android Build Pre-check: 112 Centrum Alarmowe ==="
echo ""

PROD_HOST="centrumalarmowe.51-254-140-87.sslip.io"

# 1. API URL in source
echo "--- API URL ---"
LOBBY="$ROOT/client-unity/Assets/Scripts/Runtime/Lobby/LobbyController.cs"
if [ -f "$LOBBY" ]; then
  if grep -q "$PROD_HOST" "$LOBBY"; then
    ok "LobbyController._apiBaseUrl points to production"
  else
    fail "LobbyController._apiBaseUrl NOT set to production URL ($PROD_HOST)"
  fi
else
  warn "LobbyController.cs not found at expected path"
fi

# 2. ShowcaseController URL
SHOWCASE="$ROOT/client-unity/Assets/Scripts/Runtime/Session/OperatorDispatcherShowcaseController.cs"
if [ -f "$SHOWCASE" ]; then
  if grep -q "$PROD_HOST" "$SHOWCASE"; then
    ok "ShowcaseController uses production URL ($PROD_HOST)"
  else
    fail "ShowcaseController NOT using production URL ($PROD_HOST)"
  fi
fi

# 3. Android Manifest
echo ""
echo "--- Android Manifest ---"
MANIFEST="$ROOT/client-unity/Assets/Plugins/Android/AndroidManifest.xml"
if [ -f "$MANIFEST" ]; then
  grep -q "INTERNET" "$MANIFEST" && ok "INTERNET permission present" || fail "INTERNET permission missing"
  grep -q "usesCleartextTraffic" "$MANIFEST" \
    && grep -q "usesCleartextTraffic=\"false\"" "$MANIFEST" \
    && ok "cleartext traffic disabled" \
    || warn "usesCleartextTraffic not explicitly set to false"
else
  warn "AndroidManifest.xml not found — using Unity defaults"
fi

# 4. Contracts / DTO
echo ""
echo "--- Backend Contracts ---"
[ -f "$ROOT/src/Alarm112.Contracts/DispatchActionDto.cs" ]       && ok "DispatchActionDto.cs"       || fail "DispatchActionDto.cs MISSING"
[ -f "$ROOT/src/Alarm112.Contracts/DispatchActionResultDto.cs" ] && ok "DispatchActionResultDto.cs" || fail "DispatchActionResultDto.cs MISSING"

# 5. HUD controllers
echo ""
echo "--- HUD Controllers ---"
OP="$ROOT/client-unity/Assets/Scripts/Runtime/UI/Huds/OperatorHudController.cs"
DI="$ROOT/client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs"
[ -f "$OP" ] && grep -q "OperatorHudState" "$OP" && ok "OperatorHudController has state machine" || fail "OperatorHudController incomplete"
[ -f "$DI" ] && grep -q "AssignUnit"       "$DI" && ok "DispatcherHudController has dispatch methods" || fail "DispatcherHudController incomplete"

# 6. Production Docker Compose
echo ""
echo "--- Deployment ---"
[ -f "$ROOT/infra/docker-compose.prod.yml" ] && ok "docker-compose.prod.yml present" || fail "docker-compose.prod.yml MISSING"
[ -f "$ROOT/deploy/caddy-alarm112.conf" ]    && ok "caddy-alarm112.conf present"     || warn "caddy-alarm112.conf missing (optional if already deployed)"

# 7. .env file check
echo ""
echo "--- Environment ---"
ENV_PROD="$ROOT/infra/.env.production"
if [ -f "$ENV_PROD" ]; then
  if grep -q "CHANGE_ME" "$ENV_PROD"; then
    fail ".env.production still has CHANGE_ME placeholders!"
  else
    ok ".env.production configured (no CHANGE_ME)"
  fi
else
  warn ".env.production not found (use .env.production.template to create it)"
fi

echo ""
echo "=== Results: $PASS OK, $WARN warnings, $FAIL failures ==="
[ "$FAIL" -eq 0 ] || exit 1
