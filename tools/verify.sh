#!/usr/bin/env bash
set -euo pipefail

# verify.sh — cross-platform local build, test and content verification gate.
# It intentionally does not start or stop Docker; use docker-verify.ps1 for that.
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

echo "==> dotnet restore"
dotnet restore "$ROOT/Alarm112.sln" --nologo

echo "==> dotnet build"
dotnet build "$ROOT/Alarm112.sln" --no-restore -c Release --nologo

echo "==> dotnet test"
dotnet test "$ROOT/tests/Alarm112.Api.Tests/Alarm112.Api.Tests.csproj" \
  -c Release --no-build --no-restore --nologo --logger "console;verbosity=minimal"

echo "==> content verification"
if command -v python3 >/dev/null 2>&1; then
  "$ROOT/tools/content-verify.sh"
elif command -v pwsh >/dev/null 2>&1; then
  pwsh -NoProfile -File "$ROOT/tools/content-verify.ps1"
else
  echo "Neither python3 nor pwsh is available for content verification" >&2
  exit 1
fi

echo "==> static smoke"
"$ROOT/tools/smoke-v26.sh"

echo "RESULT: ALL LOCAL GATES PASS"
