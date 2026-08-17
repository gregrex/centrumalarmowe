#!/usr/bin/env bash
set -euo pipefail

is_free() {
  local port="$1"
  ! ss -lnt "( sport = :${port} )" | grep -q ":${port}"
}

pick_port() {
  local fallback_start="$1"
  shift
  for p in "$@"; do
    if is_free "$p"; then
      echo "$p"
      return 0
    fi
  done

  local p="$fallback_start"
  while [[ "$p" -le 19999 ]]; do
    if is_free "$p"; then
      echo "$p"
      return 0
    fi
    p=$((p + 1))
  done

  echo "No free port found in range" >&2
  exit 1
}

API_PORT="$(pick_port 17680 17680 17682 18680 19680)"
WEB_PORT="$(pick_port 17681 17681 17683 18681 19681)"

if [[ "$API_PORT" == "$WEB_PORT" ]]; then
  WEB_PORT="$(pick_port 17690 17690 17691 18690 19690)"
fi

echo "Suggested API_HOST_PORT=${API_PORT}"
echo "Suggested WEB_HOST_PORT=${WEB_PORT}"
