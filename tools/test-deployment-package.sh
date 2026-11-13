#!/usr/bin/env bash
set -euo pipefail

SOURCE_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
TMP_ROOT="$(mktemp -d "${TMPDIR:-/tmp}/ca112-package-test.XXXXXX")"
cleanup() {
  case "$TMP_ROOT" in
    "${TMPDIR:-/tmp}"/*|/tmp/*) rm -rf -- "$TMP_ROOT" ;;
    *) echo "Refusing to remove unexpected temp path: $TMP_ROOT" >&2; exit 1 ;;
  esac
}
trap cleanup EXIT

REPO="$TMP_ROOT/repo"
OUTPUT="$TMP_ROOT/output"
mkdir -p "$REPO/tools" "$REPO/docs/deployment" "$REPO/deploy/ovh" \
  "$REPO/src/Alarm112.Api" "$REPO/src/Alarm112.AdminWeb" \
  "$REPO/server" "$REPO/admin-panel" "$REPO/game" "$REPO/artifacts/deploy"
cp "$SOURCE_ROOT/tools/create-deployment-package.sh" "$REPO/tools/"
cat > "$REPO/.gitignore" <<'EOF'
artifacts/
.env
EOF
cat > "$REPO/docs/deployment/release-inputs.json" <<'EOF'
{"legacyExcluded":["server/","admin-panel/","game/","artifacts/deploy/"]}
EOF
printf 'services: {}\n' > "$REPO/deploy/ovh/compose.production.yml"
printf 'FROM scratch\n' > "$REPO/src/Alarm112.Api/Dockerfile"
printf 'FROM scratch\n' > "$REPO/src/Alarm112.AdminWeb/Dockerfile"
printf 'safe sample\n' > "$REPO/config.env.example"
printf 'legacy\n' > "$REPO/server/index.js"
printf 'legacy\n' > "$REPO/admin-panel/README.md"
printf 'legacy\n' > "$REPO/game/README.md"
printf 'legacy\n' > "$REPO/artifacts/deploy/old.tar.gz"
printf 'fixture source\n' > "$REPO/README.md"

git -C "$REPO" init -q
git -C "$REPO" config core.autocrlf false
git -C "$REPO" config user.name "Package Fixture"
git -C "$REPO" config user.email "package-fixture@example.invalid"
git -C "$REPO" add .
git -C "$REPO" add -f artifacts/deploy/old.tar.gz
git -C "$REPO" commit -qm "Create source package fixture"

write_manifest() {
  local revision
  revision="$(git -C "$REPO" rev-parse HEAD)"
  mkdir -p "$REPO/artifacts/ci"
  python3 - "$REPO/artifacts/ci/release-manifest.json" "$revision" <<'PY'
import json
import sys

with open(sys.argv[1], "w", encoding="utf-8") as stream:
    json.dump({"sourceRevision": sys.argv[2], "worktreeClean": True}, stream)
PY
}

write_manifest
bash "$REPO/tools/create-deployment-package.sh" "$OUTPUT" >/dev/null
ARCHIVE_NAME="centrum-alarmowe-$(git -C "$REPO" rev-parse --short=12 HEAD).tar.gz"
ARCHIVE="$OUTPUT/$ARCHIVE_NAME"
tar -tzf "$ARCHIVE" > "$TMP_ROOT/entries.txt"
for excluded in server admin-panel game artifacts/deploy; do
  if grep -Eq "^${excluded//\//\/}(/|$)" "$TMP_ROOT/entries.txt"; then
    echo "Legacy path leaked into package: $excluded" >&2
    exit 1
  fi
done
for required in deploy/ovh/compose.production.yml src/Alarm112.Api/Dockerfile src/Alarm112.AdminWeb/Dockerfile; do
  grep -Fxq "$required" "$TMP_ROOT/entries.txt" || { echo "Missing required file: $required" >&2; exit 1; }
done
(cd "$OUTPUT" && sha256sum --check --strict "$ARCHIVE_NAME.sha256") >/dev/null

printf 'dirty probe\n' >> "$REPO/README.md"
if output="$(bash "$REPO/tools/create-deployment-package.sh" "$OUTPUT" 2>&1)"; then
  echo "Dirty worktree unexpectedly produced a package" >&2
  exit 1
fi
grep -q "requires a clean worktree" <<< "$output" || { echo "$output" >&2; exit 1; }
git -C "$REPO" checkout -- README.md

printf 'fixture-only secret\n' > "$REPO/.env"
git -C "$REPO" add -f .env
git -C "$REPO" commit -qm "Add forbidden env fixture"
write_manifest
if output="$(bash "$REPO/tools/create-deployment-package.sh" "$OUTPUT" 2>&1)"; then
  echo "Archive containing .env unexpectedly passed" >&2
  exit 1
fi
grep -q "Secret-like path in source package: .env" <<< "$output" || { echo "$output" >&2; exit 1; }

git -C "$REPO" rm -f --cached .env >/dev/null
rm -f "$REPO/.env"
git -C "$REPO" commit -qm "Remove forbidden env fixture"

mkdir -p "$REPO/config"
printf 'TOKEN=fixture-only-secret\n' > "$REPO/config/prod.env"
git -C "$REPO" add -f config/prod.env
git -C "$REPO" commit -qm "Add forbidden dotted env fixture"
write_manifest
if output="$(bash "$REPO/tools/create-deployment-package.sh" "$OUTPUT" 2>&1)"; then
  echo "Archive containing config/prod.env unexpectedly passed" >&2
  exit 1
fi
grep -q "Secret-like path in source package: config/prod.env" <<< "$output" || { echo "$output" >&2; exit 1; }
git -C "$REPO" rm -rf --cached config >/dev/null
rm -rf "$REPO/config"
git -C "$REPO" commit -qm "Remove forbidden dotted env fixture"
write_manifest
printf 'echo crlf probe\r\n' > "$REPO/tools/probe.sh"
git -C "$REPO" add tools/probe.sh
git -C "$REPO" commit -qm "Add CRLF shell script fixture"
write_manifest
if output="$(bash "$REPO/tools/create-deployment-package.sh" "$OUTPUT" 2>&1)"; then
  echo "Archive containing a CRLF shell script unexpectedly passed" >&2
  exit 1
fi
grep -q "CRLF line endings detected" <<< "$output" || { echo "$output" >&2; exit 1; }

echo "Deployment package builder tests passed: clean manifest, legacy exclusions, checksum, dirty worktree rejection, .env and *.env rejection, and CRLF shell script rejection."
