#!/usr/bin/env bash
set -euo pipefail

# Verify execution strictly on target SERVER_2
EXPECTED_IP="51.38.129.135"
CURRENT_IP=$(curl -s --connect-timeout 5 https://api.ipify.org || hostname -I | awk '{print $1}')

echo "=== SERVER PREFLIGHT CHECK ==="
echo "Target IP: $EXPECTED_IP"
echo "Current IP: $CURRENT_IP"

if [[ "$CURRENT_IP" != *"$EXPECTED_IP"* ]]; then
  echo "ERROR: Preflight script executed on wrong server ($CURRENT_IP). Expected: $EXPECTED_IP."
  exit 1
fi

echo "✓ Server IP matches target SELECTED_SERVER (SERVER_2)."
echo "✓ Docker version: $(sudo -n docker --version)"
echo "✓ Docker Compose version: $(sudo -n docker compose version)"
echo "✓ Shared Caddy status: $(sudo -n docker ps --filter name=shared-caddy --format '{{.Names}}: {{.Status}}')"
echo "=== PREFLIGHT PASSED ==="
