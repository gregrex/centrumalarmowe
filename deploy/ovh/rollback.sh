#!/usr/bin/env bash
set -euo pipefail

APP_DIR="${APP_DIR:-/opt/apps/centrum-alarmowe}"
COMPOSE_FILE="${COMPOSE_FILE:-${APP_DIR}/deploy/ovh/compose.production.yml}"
ENV_FILE="${ENV_FILE:-${APP_DIR}/.env}"
BACKUP_DIR="${1:?Podaj katalog backupu, np. /home/ubuntu/backups/centrum-alarmowe/20260825T120000Z}"

[[ -d "$BACKUP_DIR" ]] || { echo "Brak katalogu backupu: $BACKUP_DIR" >&2; exit 1; }
[[ -f "$BACKUP_DIR/source.tar.gz" ]] || { echo "Backup nie zawiera source.tar.gz" >&2; exit 1; }
[[ -f "$BACKUP_DIR/.env" ]] || { echo "Backup nie zawiera .env" >&2; exit 1; }
bash "${APP_DIR}/deploy/ovh/verify-backup.sh" "$BACKUP_DIR"

APP_DIR="$APP_DIR" COMPOSE_FILE="$COMPOSE_FILE" ENV_FILE="$ENV_FILE" \
  bash "${APP_DIR}/deploy/ovh/backup.sh"
TMP_DIR="$(mktemp -d /tmp/centrum-alarmowe-rollback.XXXXXX)"
cleanup() { rm -rf "$TMP_DIR"; }
trap cleanup EXIT
tar -xzf "$BACKUP_DIR/source.tar.gz" -C "$TMP_DIR"
cp -a "$TMP_DIR/." "$APP_DIR/"
cp "$BACKUP_DIR/.env" "$ENV_FILE"
chmod 600 "$ENV_FILE"
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" config --quiet
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" build api web
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" up -d --remove-orphans --wait
printf 'Rollback źródeł zakończony z backupu: %s\n' "$BACKUP_DIR"
