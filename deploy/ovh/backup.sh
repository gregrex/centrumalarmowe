#!/usr/bin/env bash
set -euo pipefail
umask 077

# Package-based production backup for SERVER_2. This script is read-only with
# respect to the running application and never deletes another project.
APP_DIR="${APP_DIR:-/opt/apps/centrum-alarmowe}"
COMPOSE_FILE="${COMPOSE_FILE:-${APP_DIR}/deploy/ovh/compose.production.yml}"
ENV_FILE="${ENV_FILE:-${APP_DIR}/.env}"
BACKUP_ROOT="${BACKUP_ROOT:-/home/ubuntu/backups/centrum-alarmowe}"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
OUT_DIR="${BACKUP_ROOT}/${STAMP}"

[[ -d "$APP_DIR" ]] || { echo "Brak APP_DIR: $APP_DIR" >&2; exit 1; }
[[ -f "$COMPOSE_FILE" ]] || { echo "Brak Compose: $COMPOSE_FILE" >&2; exit 1; }
[[ -f "$ENV_FILE" ]] || { echo "Brak sekretnego pliku .env: $ENV_FILE" >&2; exit 1; }

mkdir -p "$OUT_DIR"
chmod 700 "$BACKUP_ROOT" "$OUT_DIR"
tar --exclude='./.env' --exclude='./backups' -czf "$OUT_DIR/source.tar.gz" -C "$APP_DIR" .
cp "$ENV_FILE" "$OUT_DIR/.env"
docker compose --env-file "$ENV_FILE" -p centrum-alarmowe -f "$COMPOSE_FILE" ps > "$OUT_DIR/compose-ps.txt"
docker exec -u postgres centrum-alarmowe-db pg_dumpall -U alarm112_user --clean --if-exists \
  > "$OUT_DIR/database.sql"

CADDY_FRAGMENT="/opt/infra/caddy/sites/centrum-alarmowe.caddy"
if [[ -f "$CADDY_FRAGMENT" ]]; then
  cp "$CADDY_FRAGMENT" "$OUT_DIR/centrum-alarmowe.caddy"
fi

CHECKSUM_FILES=(source.tar.gz .env compose-ps.txt database.sql)
[[ -f "$OUT_DIR/centrum-alarmowe.caddy" ]] && CHECKSUM_FILES+=(centrum-alarmowe.caddy)
(cd "$OUT_DIR" && sha256sum "${CHECKSUM_FILES[@]}" > SHA256SUMS)
bash "${APP_DIR}/deploy/ovh/verify-backup.sh" "$OUT_DIR"
find "$OUT_DIR" -maxdepth 1 -type f -exec chmod 600 {} +
printf 'Backup zapisany: %s\n' "$OUT_DIR"
