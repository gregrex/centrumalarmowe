#!/usr/bin/env bash
set -euo pipefail

APP_DIR="/opt/apps/centrum-alarmowe"
INFRA_CADDY_SITES="/opt/infra/caddy/sites"
CADDY_FRAGMENT="$INFRA_CADDY_SITES/centrum-alarmowe.caddy"
BACKUP_DIR="/home/ubuntu/backups/centrum-alarmowe/pre-caddy-$(date -u +%Y%m%dT%H%M%SZ)"

echo "=== FIRST DEPLOYMENT: 112 CENTRUM ALARMOWE ==="

mkdir -p "$APP_DIR"
cd "$APP_DIR"
bash "$APP_DIR/deploy/ovh/server-preflight.sh"

if [ ! -f .env ]; then
  echo "Generating secrets for initial deployment..."
  PG_PASS=$(openssl rand -hex 24)
  JWT_KEY=$(openssl rand -hex 32)
  ADMIN_PASS=$(openssl rand -hex 16)
  
  cat << EOF > .env
COMPOSE_PROJECT_NAME=centrum-alarmowe
POSTGRES_DB=alarm112_db
POSTGRES_USER=alarm112_user
POSTGRES_PASSWORD=${PG_PASS}
JWT_SIGNING_KEY=${JWT_KEY}
ADMIN_USERNAME=admin
ADMIN_PASSWORD=${ADMIN_PASS}
EOF
  chmod 600 .env
  echo "✓ .env file created with secure generated secrets."
fi

echo "Building and launching containers..."
docker compose --env-file .env -p centrum-alarmowe -f deploy/ovh/compose.production.yml up -d --build

echo "Configuring Caddy proxy fragment..."
mkdir -p "$BACKUP_DIR"
if [ -f "$CADDY_FRAGMENT" ]; then
  cp "$CADDY_FRAGMENT" "$BACKUP_DIR/centrum-alarmowe.caddy"
fi
cp deploy/ovh/Caddyfile.project.caddy "$CADDY_FRAGMENT"

if ! docker exec shared-caddy caddy validate --config /etc/caddy/Caddyfile; then
  if [ -f "$BACKUP_DIR/centrum-alarmowe.caddy" ]; then
    cp "$BACKUP_DIR/centrum-alarmowe.caddy" "$CADDY_FRAGMENT"
  else
    rm -f "$CADDY_FRAGMENT"
  fi
  echo "ERROR: Caddy validation failed; project fragment was restored."
  exit 1
fi

echo "Reloading shared Caddy..."
docker exec shared-caddy caddy reload --config /etc/caddy/Caddyfile

echo "=== DEPLOYMENT COMPLETED SUCCESSFULLY ==="
