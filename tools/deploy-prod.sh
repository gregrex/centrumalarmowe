#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
INFRA_DIR="${PROJECT_ROOT}/infra"

STACK_ENV="${INFRA_DIR}/env/stack.prod.env"
API_ENV="${INFRA_DIR}/env/backend.prod.env"
WEB_ENV="${INFRA_DIR}/env/web.prod.env"
COMPOSE_FILE="${INFRA_DIR}/docker-compose.server.yml"

if [[ ! -f "$STACK_ENV" || ! -f "$API_ENV" || ! -f "$WEB_ENV" ]]; then
  echo "Missing env files. Copy examples first:"
  echo "  cp ${INFRA_DIR}/env/stack.prod.env.example ${STACK_ENV}"
  echo "  cp ${INFRA_DIR}/env/backend.prod.env.example ${API_ENV}"
  echo "  cp ${INFRA_DIR}/env/web.prod.env.example ${WEB_ENV}"
  exit 1
fi

source "$STACK_ENV"

echo "[deploy] Fetching latest code..."
git -C "$PROJECT_ROOT" fetch --all --prune
git -C "$PROJECT_ROOT" pull --ff-only

echo "[deploy] Building and starting stack: ${COMPOSE_PROJECT_NAME:-centrumalarmowe}"
docker compose \
  --env-file "$STACK_ENV" \
  -f "$COMPOSE_FILE" \
  -p "${COMPOSE_PROJECT_NAME:-centrumalarmowe}" \
  up -d --build --remove-orphans

echo "[deploy] Running smoke checks..."
"${PROJECT_ROOT}/tools/smoke-prod.sh"

echo "[deploy] Done."
