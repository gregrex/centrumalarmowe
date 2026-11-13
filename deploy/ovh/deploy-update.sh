#!/usr/bin/env bash
set -euo pipefail

APP_DIR="${APP_DIR:-/opt/apps/centrum-alarmowe}"
COMPOSE_FILE="${COMPOSE_FILE:-${APP_DIR}/deploy/ovh/compose.production.yml}"
ENV_FILE="${ENV_FILE:-${APP_DIR}/.env}"
PACKAGE="${1:-/home/ubuntu/centrum-alarmowe-current.tar.gz}"

[[ -f "$PACKAGE" && ! -L "$PACKAGE" && -s "$PACKAGE" ]] || {
  echo "Brak poprawnej paczki wdrożeniowej: $PACKAGE" >&2
  exit 1
}
[[ -f "$ENV_FILE" ]] || { echo "Brak sekretnego pliku .env: $ENV_FILE" >&2; exit 1; }
[[ -f "$COMPOSE_FILE" ]] || { echo "Brak Compose: $COMPOSE_FILE" >&2; exit 1; }

PACKAGE_DIR="$(cd -- "$(dirname -- "$PACKAGE")" && pwd)"
PACKAGE_NAME="$(basename -- "$PACKAGE")"
CHECKSUM_FILE="${PACKAGE_NAME}.sha256"
[[ -f "${PACKAGE_DIR}/${CHECKSUM_FILE}" && ! -L "${PACKAGE_DIR}/${CHECKSUM_FILE}" ]] || {
  echo "Brak checksum sidecar: ${PACKAGE_DIR}/${CHECKSUM_FILE}" >&2
  exit 1
}
mapfile -t CHECKSUM_LINES < "${PACKAGE_DIR}/${CHECKSUM_FILE}"
[[ "${#CHECKSUM_LINES[@]}" -eq 1 ]] || {
  echo "Checksum sidecar musi zawierać dokładnie jeden wpis." >&2
  exit 1
}
if [[ "${CHECKSUM_LINES[0]}" =~ ^([[:xdigit:]]{64})[[:space:]]+(\*?)(.*)$ ]]; then
  CHECKSUM_NAME="${BASH_REMATCH[3]}"
else
  echo "Niepoprawny wpis checksum sidecara." >&2
  exit 1
fi
[[ "$CHECKSUM_NAME" == "$PACKAGE_NAME" ]] || {
  echo "Checksum sidecar nie wskazuje paczki: $PACKAGE_NAME" >&2
  exit 1
}
(cd -- "$PACKAGE_DIR" && sha256sum --check --strict "$CHECKSUM_FILE")
EXPECTED_SHA="$(cut -d' ' -f1 <<< "${CHECKSUM_LINES[0]}")"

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

APP_DIR="$APP_DIR" COMPOSE_FILE="$COMPOSE_FILE" ENV_FILE="$ENV_FILE" \
  bash "${APP_DIR}/deploy/ovh/backup.sh"
cp -a "$TMP_DIR/." "$APP_DIR/"
printf 'package=%s\nsha256=%s\ndeployed_utc=%s\nhost=%s\n' \
  "$PACKAGE_NAME" "$EXPECTED_SHA" "$(date -u '+%Y-%m-%dT%H:%M:%SZ')" "$(hostname)" \
  > "${APP_DIR}/BUILD_INFO"
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" config --quiet
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" build api web
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" up -d --remove-orphans

for service in db api web; do
  docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" \
    up -d --wait "$service"
done

printf 'Deploy zakończony z paczki: %s\n' "$PACKAGE"
