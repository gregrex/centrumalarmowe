#!/usr/bin/env bash
set -euo pipefail

APP_DIR="${APP_DIR:-/opt/apps/centrum-alarmowe}"
COMPOSE_FILE="${COMPOSE_FILE:-${APP_DIR}/deploy/ovh/compose.production.yml}"
ENV_FILE="${ENV_FILE:-${APP_DIR}/.env}"
BACKUP_DIR="${1:?Podaj katalog backupu, np. /home/ubuntu/backups/centrum-alarmowe/20260825T120000Z}"

[[ -d "$APP_DIR" && ! -L "$APP_DIR" ]] || {
  echo "APP_DIR musi być istniejącym, rzeczywistym katalogiem: $APP_DIR" >&2
  exit 1
}
APP_DIR="$(realpath -e -- "$APP_DIR")"
[[ "$APP_DIR" != "/" && "$(basename -- "$APP_DIR")" == "centrum-alarmowe" ]] || {
  echo "Odmowa rollbacku do nieoczekiwanej ścieżki APP_DIR: $APP_DIR" >&2
  exit 1
}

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
# The verified safety backup above makes this replacement recoverable. Remove
# the old tree first so files introduced by newer releases cannot survive the restore.
find "$APP_DIR" -mindepth 1 -maxdepth 1 -exec rm -rf -- {} +
cp -a "$TMP_DIR/." "$APP_DIR/"
cp "$BACKUP_DIR/.env" "$ENV_FILE"
chmod 600 "$ENV_FILE"
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" config --quiet
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" build api web
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" up -d --remove-orphans --wait
printf 'Rollback źródeł zakończony z backupu: %s\n' "$BACKUP_DIR"
