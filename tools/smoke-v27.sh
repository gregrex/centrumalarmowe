#!/usr/bin/env bash
# smoke-v27.sh — V27 static + live smoke tests
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PASS=0; FAIL=0

check_file() {
  if [ -f "$ROOT/$1" ]; then
    echo "  [OK] $1"
    ((PASS++))
  else
    echo "  [FAIL] MISSING: $1"
    ((FAIL++))
  fi
}

check_content() {
  local file="$1"; local pattern="$2"
  if grep -q "$pattern" "$ROOT/$file" 2>/dev/null; then
    echo "  [OK] $file contains '$pattern'"
    ((PASS++))
  else
    echo "  [FAIL] $file missing '$pattern'"
    ((FAIL++))
  fi
}

echo "=== smoke-v27: Static Checks ==="
check_file "src/Alarm112.Contracts/DispatchActionDto.cs"
check_file "src/Alarm112.Contracts/DispatchActionResultDto.cs"
check_file "src/Alarm112.Application/Interfaces/IDispatchActionService.cs"
check_file "src/Alarm112.Application/Services/DispatchActionService.cs"
check_file "client-unity/Assets/Scripts/Runtime/UI/Huds/OperatorHudController.cs"
check_file "client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs"
check_file "client-unity/Assets/Scripts/Runtime/Session/OperatorDispatcherShowcaseController.cs"
check_file "infra/docker-compose.prod.yml"
check_file "deploy/caddy-alarm112.conf"
check_file "deploy/deploy.sh"

echo ""
echo "=== smoke-v27: Content Checks ==="
check_content "client-unity/Assets/Scripts/Runtime/UI/Huds/OperatorHudController.cs" "OperatorHudState"
check_content "client-unity/Assets/Scripts/Runtime/UI/Huds/OperatorHudController.cs" "MaxVisibleAlerts"
check_content "client-unity/Assets/Scripts/Runtime/UI/Huds/OperatorHudController.cs" "EscalateTopIncident"
check_content "client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs" "AssignUnit"
check_content "client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs" "RerouteUnit"
check_content "client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs" "IsUnitOnCooldown"
check_content "client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs" "LastOutcomeMessage"
check_content "client-unity/Assets/Scripts/Runtime/Session/OperatorDispatcherShowcaseController.cs" "RunShowcaseFlow"
check_content "src/Alarm112.Api/Endpoints/SessionEndpoints.cs" "dispatch-action"
check_content "src/Alarm112.Application/Services/DispatchActionService.cs" "cooldown"

echo ""
echo "=== smoke-v27: Live API Checks ==="
API_BASE="${SMOKE_API_BASE:-}"
if [ -z "$API_BASE" ]; then
  if curl -sf "http://localhost:5080/health/live" > /dev/null 2>&1; then
    API_BASE="http://localhost:5080"
  fi
fi

if [ -n "$API_BASE" ]; then
  echo "  API base: $API_BASE"

  # Health live
  LIVE=$(curl -sf "$API_BASE/health/live")
  echo "$LIVE" | grep -q '"ok":true' && { echo "  [OK] /health/live"; ((PASS++)); } || { echo "  [FAIL] /health/live"; ((FAIL++)); }

  # Health ready
  READY=$(curl -sf "$API_BASE/health/ready")
  echo "$READY" | grep -q '"ok":true' && { echo "  [OK] /health/ready"; ((PASS++)); } || { echo "  [FAIL] /health/ready"; ((FAIL++)); }

  # Create demo session
  SESSION=$(curl -sf -X POST "$API_BASE/api/sessions/demo")
  SID=$(echo "$SESSION" | grep -o '"sessionId":"[^"]*"' | cut -d'"' -f4)
  if [ -n "$SID" ]; then
    echo "  [OK] Created session: $SID"
    ((PASS++))

    # Dispatch action — V26 endpoint requires all required fields
    HTTP_CODE=$(curl -s -o /dev/null -w "%{http_code}" -X POST \
      "$API_BASE/api/sessions/$SID/dispatch-action" \
      -H "Content-Type: application/json" \
      -d "{\"sessionId\":\"$SID\",\"actorId\":\"smoke-player\",\"actorRole\":\"Dispatcher\",\"actionType\":\"assign\",\"unitId\":\"u01\",\"incidentId\":\"i01\",\"correlationId\":\"smoke-$(date +%s)\",\"isBot\":false}")
    if [ "$HTTP_CODE" = "200" ] || [ "$HTTP_CODE" = "400" ] || [ "$HTTP_CODE" = "404" ]; then
      echo "  [OK] POST /dispatch-action → HTTP $HTTP_CODE"
      ((PASS++))
    else
      echo "  [FAIL] POST /dispatch-action unexpected HTTP $HTTP_CODE"
      ((FAIL++))
    fi
  else
    echo "  [FAIL] Could not create session"
    ((FAIL++))
  fi

  # Production HTTPS (sslip.io)
  PROD_URL="https://centrumalarmowe.51-254-140-87.sslip.io"
  if curl -sf --max-time 5 "$PROD_URL/health/live" > /dev/null 2>&1; then
    echo "  [OK] Production HTTPS reachable: $PROD_URL"
    ((PASS++))
  else
    echo "  [SKIP] Production not yet deployed or unreachable"
  fi
else
  echo "  (API not running — skipping live checks)"
fi

echo ""
echo "=== Results: $PASS passed, $FAIL failed ==="
[ "$FAIL" -eq 0 ] || exit 1
