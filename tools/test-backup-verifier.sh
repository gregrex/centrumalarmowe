#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
VERIFY_SCRIPT="${SCRIPT_DIR}/../deploy/ovh/verify-backup.sh"
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

BACKUP_DIR="${TMP_DIR}/backup"
mkdir "$BACKUP_DIR"
printf 'source fixture\n' | gzip > "$BACKUP_DIR/source.tar.gz"
printf 'private fixture\n' > "$BACKUP_DIR/.env"
printf 'container status fixture\n' > "$BACKUP_DIR/compose-ps.txt"
printf 'database fixture\n' > "$BACKUP_DIR/database.sql"

write_checksums() {
  (cd "$BACKUP_DIR" && sha256sum source.tar.gz .env compose-ps.txt database.sql > SHA256SUMS)
}

expect_failure() {
  local label="$1"
  if bash "$VERIFY_SCRIPT" "$BACKUP_DIR" >/dev/null 2>&1; then
    echo "FAIL: verifier accepted ${label}." >&2
    exit 1
  fi
  echo "PASS: verifier rejected ${label}."
}

write_checksums
bash "$VERIFY_SCRIPT" "$BACKUP_DIR" >/dev/null
echo "PASS: complete backup manifest."

printf 'tampered database fixture\n' > "$BACKUP_DIR/database.sql"
expect_failure "a modified database dump"
printf 'database fixture\n' > "$BACKUP_DIR/database.sql"

(cd "$BACKUP_DIR" && sha256sum source.tar.gz .env compose-ps.txt > SHA256SUMS)
expect_failure "a manifest missing database.sql"

write_checksums
cp "$BACKUP_DIR/SHA256SUMS" "$TMP_DIR/SHA256SUMS.copy"
cat "$TMP_DIR/SHA256SUMS.copy" >> "$BACKUP_DIR/SHA256SUMS"
expect_failure "a manifest with a duplicate filename"

printf '%064d  ../outside-file\n' 0 > "$BACKUP_DIR/SHA256SUMS"
expect_failure "a manifest path outside the backup directory"

rm "$BACKUP_DIR/SHA256SUMS"
bash "$VERIFY_SCRIPT" "$BACKUP_DIR" >/dev/null 2>&1
echo "PASS: legacy gzip-only backup compatibility."

# Exercise backup.sh end-to-end with an isolated app tree and a mocked Docker
# CLI. This verifies its output, secret exclusion, checksum manifest and modes
# without contacting a real host, container or database.
MOCK_ROOT="${TMP_DIR}/backup-script-fixture"
APP_FIXTURE="${MOCK_ROOT}/app"
BACKUP_FIXTURE="${MOCK_ROOT}/backups"
MOCK_BIN="${MOCK_ROOT}/bin"
MODE_PROBE="${TMP_DIR}/mode-probe"
mkdir "$MODE_PROBE"
chmod 700 "$MODE_PROBE"
CHECK_POSIX_MODES=false
if [[ "$(stat -c '%a' "$MODE_PROBE")" == 700 ]]; then
  CHECK_POSIX_MODES=true
else
  echo "SKIP: this filesystem does not expose POSIX permission bits; Linux CI will verify modes."
fi
mkdir -p "$APP_FIXTURE/deploy/ovh" "$MOCK_BIN"
cp "${SCRIPT_DIR}/../deploy/ovh/backup.sh" "$APP_FIXTURE/deploy/ovh/backup.sh"
cp "$VERIFY_SCRIPT" "$APP_FIXTURE/deploy/ovh/verify-backup.sh"
printf 'services: {}\n' > "$APP_FIXTURE/deploy/ovh/compose.production.yml"
printf 'fixture-secret=not-for-source-archive\n' > "$MOCK_ROOT/env"
cat > "$MOCK_BIN/docker" <<'DOCKER'
#!/usr/bin/env bash
set -euo pipefail
case "${1:-}" in
  compose) printf 'NAME STATUS\nfixture-db running\n' ;;
  exec) printf 'CREATE ROLE fixture;\nCREATE DATABASE fixture;\n' ;;
  *) echo "Unexpected docker invocation: $*" >&2; exit 2 ;;
esac
DOCKER
chmod 700 "$MOCK_BIN/docker"
PATH="${MOCK_BIN}:${PATH}" \
APP_DIR="$APP_FIXTURE" \
COMPOSE_FILE="$APP_FIXTURE/deploy/ovh/compose.production.yml" \
ENV_FILE="$MOCK_ROOT/env" \
BACKUP_ROOT="$BACKUP_FIXTURE" \
  bash "$APP_FIXTURE/deploy/ovh/backup.sh" >/dev/null

OUT_DIR="$(find "$BACKUP_FIXTURE" -mindepth 1 -maxdepth 1 -type d -print -quit)"
[[ -n "$OUT_DIR" ]] || { echo "FAIL: backup.sh did not create a snapshot." >&2; exit 1; }
if [[ "$CHECK_POSIX_MODES" == true ]]; then
  [[ "$(stat -c '%a' "$BACKUP_FIXTURE")" == 700 ]] || { echo "FAIL: backup root is not mode 700." >&2; exit 1; }
  [[ "$(stat -c '%a' "$OUT_DIR")" == 700 ]] || { echo "FAIL: snapshot directory is not mode 700." >&2; exit 1; }
fi
for file in source.tar.gz .env compose-ps.txt database.sql SHA256SUMS; do
  [[ -f "$OUT_DIR/$file" ]] || { echo "FAIL: backup is missing $file." >&2; exit 1; }
  if [[ "$CHECK_POSIX_MODES" == true ]]; then
    [[ "$(stat -c '%a' "$OUT_DIR/$file")" == 600 ]] || { echo "FAIL: $file is not mode 600." >&2; exit 1; }
  fi
done
if tar -tzf "$OUT_DIR/source.tar.gz" | grep -Eq '(^|/)\.env$'; then
  echo "FAIL: source archive contains .env." >&2
  exit 1
fi
bash "$VERIFY_SCRIPT" "$OUT_DIR" >/dev/null
grep -Fq 'fixture-secret=not-for-source-archive' "$OUT_DIR/.env"
grep -Fq 'CREATE DATABASE fixture;' "$OUT_DIR/database.sql"
echo "PASS: backup.sh output, secret exclusion, checksums and file modes."
