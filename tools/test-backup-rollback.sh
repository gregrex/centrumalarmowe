#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
TMP_DIR="$(mktemp -d)"
cleanup() {
  case "$TMP_DIR" in
    "${TMPDIR:-/tmp}"/*|/tmp/*) rm -rf -- "$TMP_DIR" ;;
    *) echo "Refusing to remove unexpected temp path: $TMP_DIR" >&2; exit 1 ;;
  esac
}
trap cleanup EXIT

APP_DIR="${TMP_DIR}/centrum-alarmowe"
SOURCE_DIR="${TMP_DIR}/source"
BACKUP_DIR="${TMP_DIR}/backup"
MOCK_BIN="${TMP_DIR}/bin"
SNAPSHOT_MARKER="${TMP_DIR}/safety-snapshot-called"
DOCKER_LOG="${TMP_DIR}/docker.log"
mkdir -p "$APP_DIR/deploy/ovh" "$SOURCE_DIR/deploy/ovh" "$BACKUP_DIR" "$MOCK_BIN"
cp "${SCRIPT_DIR}/../deploy/ovh/rollback.sh" "$APP_DIR/deploy/ovh/rollback.sh"
cp "${SCRIPT_DIR}/../deploy/ovh/verify-backup.sh" "$APP_DIR/deploy/ovh/verify-backup.sh"
printf 'services: {}\n' > "$APP_DIR/deploy/ovh/compose.production.yml"
printf 'original application\n' > "$APP_DIR/restore-marker.txt"
printf 'file from newer release\n' > "$APP_DIR/stale-release-file.txt"
printf 'original-env=keep\n' > "$APP_DIR/.env"
printf 'restored application\n' > "$SOURCE_DIR/restore-marker.txt"
printf 'services: {}\n' > "$SOURCE_DIR/deploy/ovh/compose.production.yml"
printf 'restored-env=fixture\n' > "$BACKUP_DIR/.env"
printf 'container status fixture\n' > "$BACKUP_DIR/compose-ps.txt"
printf 'database fixture\n' > "$BACKUP_DIR/database.sql"
tar -czf "$BACKUP_DIR/source.tar.gz" -C "$SOURCE_DIR" .

cat > "$APP_DIR/deploy/ovh/backup.sh" <<'BACKUP'
#!/usr/bin/env bash
set -euo pipefail
printf 'called\n' > "$SNAPSHOT_MARKER"
BACKUP

cat > "$MOCK_BIN/docker" <<'DOCKER'
#!/usr/bin/env bash
set -euo pipefail
printf '%s\n' "$*" >> "$DOCKER_LOG"
DOCKER
chmod 700 "$MOCK_BIN/docker"

write_checksums() {
  (cd "$BACKUP_DIR" && sha256sum source.tar.gz .env compose-ps.txt database.sql > SHA256SUMS)
}

write_checksums
printf 'tampered database fixture\n' > "$BACKUP_DIR/database.sql"
if PATH="${MOCK_BIN}:${PATH}" APP_DIR="$APP_DIR" \
    COMPOSE_FILE="$APP_DIR/deploy/ovh/compose.production.yml" \
    ENV_FILE="$APP_DIR/.env" DOCKER_LOG="$DOCKER_LOG" \
    SNAPSHOT_MARKER="$SNAPSHOT_MARKER" \
    bash "$APP_DIR/deploy/ovh/rollback.sh" "$BACKUP_DIR" >/dev/null 2>&1; then
  echo "FAIL: rollback accepted a backup with a corrupt database checksum." >&2
  exit 1
fi
[[ "$(cat "$APP_DIR/restore-marker.txt")" == 'original application' ]] || {
  echo "FAIL: invalid backup modified the application tree." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/.env")" == 'original-env=keep' ]] || {
  echo "FAIL: invalid backup replaced the application environment file." >&2; exit 1;
}
[[ ! -e "$SNAPSHOT_MARKER" && ! -e "$DOCKER_LOG" ]] || {
  echo "FAIL: invalid backup reached snapshot or Docker operations." >&2; exit 1;
}
echo "PASS: corrupt backup stops before snapshot, Docker or file changes."

UNSAFE_APP_DIR="${TMP_DIR}/unsafe-target"
mkdir -p "$UNSAFE_APP_DIR/deploy/ovh"
printf 'must remain untouched\n' > "$UNSAFE_APP_DIR/marker.txt"
if PATH="${MOCK_BIN}:${PATH}" APP_DIR="$UNSAFE_APP_DIR" \
    COMPOSE_FILE="$UNSAFE_APP_DIR/deploy/ovh/compose.production.yml" \
    ENV_FILE="$UNSAFE_APP_DIR/.env" DOCKER_LOG="$DOCKER_LOG" \
    SNAPSHOT_MARKER="$SNAPSHOT_MARKER" \
    bash "$APP_DIR/deploy/ovh/rollback.sh" "$BACKUP_DIR" >/dev/null 2>&1; then
  echo "FAIL: rollback accepted an APP_DIR outside the expected application target." >&2
  exit 1
fi
[[ "$(cat "$UNSAFE_APP_DIR/marker.txt")" == 'must remain untouched' && ! -e "$SNAPSHOT_MARKER" && ! -e "$DOCKER_LOG" ]] || {
  echo "FAIL: unsafe APP_DIR reached mutation or Docker operations." >&2; exit 1;
}
echo "PASS: unexpected APP_DIR is rejected before mutation."

printf 'database fixture\n' > "$BACKUP_DIR/database.sql"
write_checksums
PATH="${MOCK_BIN}:${PATH}" APP_DIR="$APP_DIR" \
  COMPOSE_FILE="$APP_DIR/deploy/ovh/compose.production.yml" \
  ENV_FILE="$APP_DIR/.env" DOCKER_LOG="$DOCKER_LOG" \
  SNAPSHOT_MARKER="$SNAPSHOT_MARKER" \
  bash "$APP_DIR/deploy/ovh/rollback.sh" "$BACKUP_DIR" >/dev/null

[[ "$(cat "$APP_DIR/restore-marker.txt")" == 'restored application' ]] || {
  echo "FAIL: valid backup did not restore the application source." >&2; exit 1;
}
[[ ! -e "$APP_DIR/stale-release-file.txt" ]] || {
  echo "FAIL: rollback retained a file from the newer release." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/.env")" == 'restored-env=fixture' ]] || {
  echo "FAIL: valid backup did not restore the environment file." >&2; exit 1;
}
[[ -f "$SNAPSHOT_MARKER" ]] || { echo "FAIL: rollback did not create its safety snapshot." >&2; exit 1; }
grep -Fq 'compose ' "$DOCKER_LOG"
grep -Fq 'build api web' "$DOCKER_LOG"
grep -Fq 'up -d --remove-orphans --wait' "$DOCKER_LOG"
echo "PASS: valid rollback restores files and rebuilds/restarts services via the mock Docker CLI."
