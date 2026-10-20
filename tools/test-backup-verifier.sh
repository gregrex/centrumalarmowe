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
