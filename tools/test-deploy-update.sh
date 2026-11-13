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

APP_DIR="${TMP_DIR}/app"
PACKAGE_DIR="${TMP_DIR}/packages"
SOURCE_DIR="${TMP_DIR}/source"
MOCK_BIN="${TMP_DIR}/bin"
BACKUP_MARKER="${TMP_DIR}/backup-called"
DOCKER_LOG="${TMP_DIR}/docker.log"
mkdir -p "$APP_DIR/deploy/ovh" "$PACKAGE_DIR" "$SOURCE_DIR/deploy/ovh" "$MOCK_BIN"
cp "${SCRIPT_DIR}/../deploy/ovh/deploy-update.sh" "$APP_DIR/deploy/ovh/deploy-update.sh"
printf 'services: {}\n' > "$APP_DIR/deploy/ovh/compose.production.yml"
printf 'original application\n' > "$APP_DIR/app-marker.txt"
printf 'production-secret=keep\n' > "$APP_DIR/.env"
printf 'services: {}\n' > "$SOURCE_DIR/deploy/ovh/compose.production.yml"
printf 'updated application\n' > "$SOURCE_DIR/app-marker.txt"
tar -czf "$PACKAGE_DIR/release.tar.gz" -C "$SOURCE_DIR" .
(cd "$PACKAGE_DIR" && sha256sum release.tar.gz > release.tar.gz.sha256)

cat > "$APP_DIR/deploy/ovh/backup.sh" <<'BACKUP'
#!/usr/bin/env bash
set -euo pipefail
printf 'called\n' > "$BACKUP_MARKER"
BACKUP

cat > "$MOCK_BIN/docker" <<'DOCKER'
#!/usr/bin/env bash
set -euo pipefail
printf '%s\n' "$*" >> "$DOCKER_LOG"
DOCKER
chmod 700 "$MOCK_BIN/docker"

run_update() {
  PATH="${MOCK_BIN}:${PATH}" APP_DIR="$APP_DIR" \
    COMPOSE_FILE="$APP_DIR/deploy/ovh/compose.production.yml" \
    ENV_FILE="$APP_DIR/.env" BACKUP_MARKER="$BACKUP_MARKER" \
    DOCKER_LOG="$DOCKER_LOG" bash "$APP_DIR/deploy/ovh/deploy-update.sh" "$PACKAGE_DIR/release.tar.gz"
}

rm "$PACKAGE_DIR/release.tar.gz.sha256"
if run_update >/dev/null 2>&1; then
  echo "FAIL: deploy accepted a package without its checksum sidecar." >&2
  exit 1
fi
[[ ! -e "$BACKUP_MARKER" && ! -e "$DOCKER_LOG" ]] || {
  echo "FAIL: missing checksum reached backup or Docker operations." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/app-marker.txt")" == 'original application' ]] || {
  echo "FAIL: missing checksum modified the application tree." >&2; exit 1;
}
echo "PASS: missing checksum is rejected before backup, Docker or file changes."

(cd "$PACKAGE_DIR" && sha256sum release.tar.gz > release.tar.gz.sha256)
printf 'tampered\n' >> "$PACKAGE_DIR/release.tar.gz"
if run_update >/dev/null 2>&1; then
  echo "FAIL: deploy accepted a package with a mismatched checksum." >&2
  exit 1
fi
[[ ! -e "$BACKUP_MARKER" && ! -e "$DOCKER_LOG" ]] || {
  echo "FAIL: checksum mismatch reached backup or Docker operations." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/app-marker.txt")" == 'original application' ]] || {
  echo "FAIL: checksum mismatch modified the application tree." >&2; exit 1;
}
echo "PASS: checksum mismatch is rejected before backup, Docker or file changes."

printf 'unrelated fixture\n' > "$PACKAGE_DIR/other-file.txt"
(cd "$PACKAGE_DIR" && sha256sum other-file.txt > release.tar.gz.sha256)
if run_update >/dev/null 2>&1; then
  echo "FAIL: deploy accepted a checksum sidecar for a different file." >&2
  exit 1
fi
[[ ! -e "$BACKUP_MARKER" && ! -e "$DOCKER_LOG" ]] || {
  echo "FAIL: unrelated checksum entry reached backup or Docker operations." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/app-marker.txt")" == 'original application' ]] || {
  echo "FAIL: unrelated checksum entry modified the application tree." >&2; exit 1;
}
echo "PASS: checksum for a different file is rejected before backup or deployment."

printf 'not a tar archive\n' > "$PACKAGE_DIR/release.tar.gz"
(cd "$PACKAGE_DIR" && sha256sum release.tar.gz > release.tar.gz.sha256)
if run_update >/dev/null 2>&1; then
  echo "FAIL: deploy accepted a checksum-valid non-tar archive." >&2
  exit 1
fi
[[ ! -e "$BACKUP_MARKER" && ! -e "$DOCKER_LOG" ]] || {
  echo "FAIL: invalid archive reached backup or Docker operations." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/app-marker.txt")" == 'original application' ]] || {
  echo "FAIL: invalid archive modified the application tree." >&2; exit 1;
}
echo "PASS: invalid archive is rejected before backup or deployment."

printf 'package-secret=must-not-deploy\n' > "$SOURCE_DIR/.env"
tar -czf "$PACKAGE_DIR/release.tar.gz" -C "$SOURCE_DIR" .
(cd "$PACKAGE_DIR" && sha256sum release.tar.gz > release.tar.gz.sha256)
if run_update >/dev/null 2>&1; then
  echo "FAIL: deploy accepted an archive containing .env." >&2
  exit 1
fi
[[ ! -e "$BACKUP_MARKER" && ! -e "$DOCKER_LOG" ]] || {
  echo "FAIL: archive with .env reached backup or Docker operations." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/app-marker.txt")" == 'original application' ]] || {
  echo "FAIL: archive with .env modified the application tree." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/.env")" == 'production-secret=keep' ]] || {
  echo "FAIL: archive with .env replaced the production environment file." >&2; exit 1;
}
echo "PASS: archive containing .env is rejected before backup or deployment."

rm "$SOURCE_DIR/.env"
tar -czf "$PACKAGE_DIR/release.tar.gz" -C "$SOURCE_DIR" .
(cd "$PACKAGE_DIR" && sha256sum release.tar.gz > release.tar.gz.sha256)
run_update >/dev/null
[[ "$(cat "$APP_DIR/app-marker.txt")" == 'updated application' ]] || {
  echo "FAIL: valid package did not update the application tree." >&2; exit 1;
}
[[ "$(cat "$APP_DIR/.env")" == 'production-secret=keep' ]] || {
  echo "FAIL: deploy changed the production environment file." >&2; exit 1;
}
[[ -f "$BACKUP_MARKER" ]] || { echo "FAIL: deploy did not create its safety backup." >&2; exit 1; }
[[ -f "$APP_DIR/BUILD_INFO" ]] || { echo "FAIL: deploy did not write the BUILD_INFO identity marker." >&2; exit 1; }
EXPECTED_SHA="$(sha256sum "$PACKAGE_DIR/release.tar.gz" | cut -d' ' -f1)"
grep -Fq 'package=release.tar.gz' "$APP_DIR/BUILD_INFO" || { echo "FAIL: BUILD_INFO has the wrong package name." >&2; exit 1; }
grep -Fq "sha256=$EXPECTED_SHA" "$APP_DIR/BUILD_INFO" || { echo "FAIL: BUILD_INFO has a sha256 that does not match the deployed package." >&2; exit 1; }
grep -Eq 'deployed_utc=[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z' "$APP_DIR/BUILD_INFO" || { echo "FAIL: BUILD_INFO has no UTC deployment timestamp." >&2; exit 1; }
grep -Fq 'compose ' "$DOCKER_LOG"
grep -Fq 'build api web' "$DOCKER_LOG"
grep -Fq 'up -d --remove-orphans' "$DOCKER_LOG"
grep -Fq 'up -d --wait db' "$DOCKER_LOG"
grep -Fq 'up -d --wait api' "$DOCKER_LOG"
grep -Fq 'up -d --wait web' "$DOCKER_LOG"
echo "PASS: valid checksum is backed up, deployed and health-waited via mock Docker."
