#!/usr/bin/env bash
set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
STACK_ENV="${PROJECT_ROOT}/infra/env/stack.prod.env"

if [[ ! -f "$STACK_ENV" ]]; then
  echo "Missing ${STACK_ENV}"
  exit 1
fi

source "$STACK_ENV"

DOMAIN="${PUBLIC_DOMAIN:?PUBLIC_DOMAIN is required in stack.prod.env}"

echo "[smoke] Landing page"
curl -fsS "https://${DOMAIN}/" >/dev/null

echo "[smoke] API health/live through Caddy"
curl -fsS "https://${DOMAIN}/health/live" >/dev/null

echo "[smoke] API health/ready through Caddy"
curl -fsS "https://${DOMAIN}/health/ready" >/dev/null

echo "[smoke] API route through Caddy"
curl -fsS "https://${DOMAIN}/api/v1/reference-data" >/dev/null

echo "[smoke] OK"
