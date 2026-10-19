#!/usr/bin/env bash
set -euo pipefail

APP_DIR="${APP_DIR:-/opt/apps/centrum-alarmowe}"
COMPOSE_FILE="${COMPOSE_FILE:-${APP_DIR}/deploy/ovh/compose.production.yml}"
ENV_FILE="${ENV_FILE:-${APP_DIR}/.env}"
PACKAGE="${1:-/home/ubuntu/centrum-alarmowe-current.tar.gz}"

[[ -f "$PACKAGE" ]] || { echo "Brak paczki wdrożeniowej: $PACKAGE" >&2; exit 1; }
[[ -f "$ENV_FILE" ]] || { echo "Brak sekretnego pliku .env: $ENV_FILE" >&2; exit 1; }
[[ -f "$COMPOSE_FILE" ]] || { echo "Brak Compose: $COMPOSE_FILE" >&2; exit 1; }

APP_DIR="$APP_DIR" COMPOSE_FILE="$COMPOSE_FILE" ENV_FILE="$ENV_FILE" \
  bash "${APP_DIR}/deploy/ovh/backup.sh"

TMP_DIR="$(mktemp -d /tmp/centrum-alarmowe-update.XXXXXX)"
cleanup() { rm -rf "$TMP_DIR"; }
trap cleanup EXIT
tar -xzf "$PACKAGE" -C "$TMP_DIR"
[[ -f "$TMP_DIR/deploy/ovh/compose.production.yml" ]] || {
  echo "Paczka nie zawiera właściwego Compose produkcyjnego." >&2
  exit 1
}
if [[ -e "$TMP_DIR/.env" ]]; then
  echo "Paczka zawiera .env. Sekretny plik produkcyjny nie może być nadpisywany z paczki." >&2
  exit 1
fi

cp -a "$TMP_DIR/." "$APP_DIR/"
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" config --quiet
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" build api web
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" up -d --remove-orphans

for service in db api web; do
  docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" \
    up -d --wait "$service"
done

printf 'Deploy zakończony z paczki: %s\n' "$PACKAGE"
