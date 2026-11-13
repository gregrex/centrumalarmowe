#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUTPUT_DIR="${1:-$ROOT/artifacts/ci/deploy}"
MANIFEST="$ROOT/artifacts/ci/release-manifest.json"
INPUTS="$ROOT/docs/deployment/release-inputs.json"

command -v python3 >/dev/null 2>&1 || { echo "python3 is required" >&2; exit 1; }
command -v sha256sum >/dev/null 2>&1 || { echo "sha256sum is required" >&2; exit 1; }
command -v tar >/dev/null 2>&1 || { echo "tar is required" >&2; exit 1; }
[[ -f "$MANIFEST" ]] || { echo "Release manifest missing: $MANIFEST" >&2; exit 1; }
[[ -f "$INPUTS" ]] || { echo "Release inputs missing: $INPUTS" >&2; exit 1; }

REVISION="$(git -C "$ROOT" rev-parse --verify HEAD)"
python3 - "$MANIFEST" "$REVISION" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as stream:
    manifest = json.load(stream)
if manifest.get("sourceRevision") != sys.argv[2] or manifest.get("worktreeClean") is not True:
    raise SystemExit("Release manifest must match clean HEAD")
PY

if [[ -n "$(git -C "$ROOT" status --porcelain --untracked-files=all)" ]]; then
  echo "Deployment source package requires a clean worktree" >&2
  exit 1
fi

mapfile -t EXCLUDED_PATHS < <(python3 - "$INPUTS" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as stream:
    inputs = json.load(stream)
for path in inputs.get("legacyExcluded", []):
    print(path.rstrip("/"))
PY
)
for index in "${!EXCLUDED_PATHS[@]}"; do
  EXCLUDED_PATHS[$index]="${EXCLUDED_PATHS[$index]%$'\r'}"
done

(( ${#EXCLUDED_PATHS[@]} > 0 )) || { echo "No legacy exclusions are configured" >&2; exit 1; }
PATHSPECS=()
for path in "${EXCLUDED_PATHS[@]}"; do
  [[ -n "$path" ]] || { echo "Empty legacy exclusion" >&2; exit 1; }
  PATHSPECS+=(":(exclude)$path")
done

mkdir -p "$OUTPUT_DIR"
SHORT_REVISION="${REVISION:0:12}"
ARCHIVE_NAME="centrum-alarmowe-${SHORT_REVISION}.tar.gz"
ARCHIVE="$OUTPUT_DIR/$ARCHIVE_NAME"
CHECKSUMS="$ARCHIVE.sha256"
MANIFEST_COPY="$OUTPUT_DIR/release-manifest.json"

git -C "$ROOT" archive --format=tar.gz --output="$ARCHIVE" HEAD -- "${PATHSPECS[@]}"
tar -tzf "$ARCHIVE" > "$OUTPUT_DIR/archive-entries.txt"

while IFS= read -r entry; do
  entry="${entry%$'\r'}"
  case "$entry" in
    .env|*/.env|.env/*|*/.env/*|*.env|*.pfx|*.p12|*.pem|*.key|*.keystore|*.jks|*/id_rsa|*/id_ed25519|id_rsa|id_ed25519)
      echo "Secret-like path in source package: $entry" >&2
      exit 1
      ;;
  esac
  for excluded in "${EXCLUDED_PATHS[@]}"; do
    if [[ "$entry" == "$excluded" || "$entry" == "$excluded/"* ]]; then
      echo "Excluded legacy path in source package: $entry" >&2
      exit 1
    fi
  done
done < "$OUTPUT_DIR/archive-entries.txt"

for required in deploy/ovh/compose.production.yml src/Alarm112.Api/Dockerfile src/Alarm112.AdminWeb/Dockerfile; do
  grep -Fxq "$required" "$OUTPUT_DIR/archive-entries.txt" || {
    echo "Required deployment file missing from source package: $required" >&2
    exit 1
  }
done

# Guard: shell scripts inside the package must use LF (CRLF breaks bash on the server).
# CR bytes are counted (grep -q plus pipefail would report a false negative on SIGPIPE).
CRLF_SH_COUNT="$(LC_ALL=C tar -xzOf "$ARCHIVE" --wildcards '*.sh' | LC_ALL=C tr -d -c '\r' | wc -c)"
if [[ "${CRLF_SH_COUNT// /}" != "0" ]]; then
  echo "CRLF line endings detected in shell scripts of the source package (CR bytes: $CRLF_SH_COUNT). Fix .gitattributes (eol=lf) and rebuild." >&2
  exit 1
fi

cp "$MANIFEST" "$MANIFEST_COPY"
(cd "$OUTPUT_DIR" && sha256sum "$ARCHIVE_NAME" > "$(basename "$CHECKSUMS")")
(cd "$OUTPUT_DIR" && sha256sum --check --strict "$(basename "$CHECKSUMS")")

printf 'sourceRevision=%s\narchive=%s\n' "$REVISION" "$ARCHIVE"
