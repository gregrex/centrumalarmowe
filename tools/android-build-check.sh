#!/usr/bin/env bash
# android-build-check.sh — pre-build validation for the .NET/Stride Android client.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ANDROID="$ROOT/client-stride/Alarm112.Android"
GAME="$ROOT/client-stride/Alarm112.Game"
PROD_API="https://api.centrumalarmowe.gbcom.pl"
PASS=0
FAIL=0
WARN=0

ok()   { echo "  [OK]   $1"; PASS=$((PASS + 1)); }
fail() { echo "  [FAIL] $1"; FAIL=$((FAIL + 1)); }
warn() { echo "  [WARN] $1"; WARN=$((WARN + 1)); }

echo "=== Android Build Pre-check: 112 Centrum Alarmowe ==="
echo "--- project and contract wiring ---"

[[ -f "$ANDROID/Alarm112.Android.csproj" ]] && ok "Android project exists" || fail "Android project missing"
[[ -f "$ANDROID/MainActivity.cs" ]] && ok "MainActivity exists" || fail "MainActivity missing"
[[ -f "$ANDROID/Ads/RewardedAdCoordinator.cs" ]] && ok "Rewarded Ads coordinator exists" || fail "Rewarded Ads coordinator missing"
[[ -f "$ANDROID/Properties/AndroidManifest.xml" ]] && ok "Android manifest exists" || fail "Android manifest missing"
[[ -f "$GAME/Alarm112.Game.csproj" ]] && ok "Stride game project exists" || fail "Stride game project missing"
[[ -f "$GAME/Scripts/Telemetry/ClientTelemetryClient.cs" ]] && ok "consent-gated client telemetry exists" || fail "client telemetry missing"

if grep -q 'Alarm112.Contracts.csproj' "$GAME/Alarm112.Game.csproj"; then
  ok "Game client references shared backend contracts"
else
  fail "Game client does not reference Alarm112.Contracts"
fi

if grep -q 'Xamarin.Google.UserMessagingPlatform' "$ANDROID/Alarm112.Android.csproj"; then
  ok "Android UMP package is declared"
else
  fail "Android UMP package is missing"
fi

if grep -q 'Xamarin.GooglePlayServices.Ads' "$ANDROID/Alarm112.Android.csproj"; then
  ok "Google Mobile Ads package is declared"
else
  fail "Google Mobile Ads package is missing"
fi

if grep -q 'CanRequestAds' "$ANDROID/Ads/RewardedAdCoordinator.cs" 2>/dev/null ||
   grep -q 'CanRequestAds' "$ANDROID/MainActivity.cs"; then
  ok "Rewarded flow is consent-gated"
else
  fail "Rewarded flow has no consent gate"
fi

if grep -q 'TelemetryUrl\|SetTelemetryConsent' "$GAME/Scripts/Network/SessionNetworkClient.cs"; then
  ok "client telemetry is wired to the SignalR session client"
else
  fail "client telemetry is not wired to the session client"
fi

if grep -q 'android.permission.INTERNET' "$ANDROID/Properties/AndroidManifest.xml"; then
  ok "INTERNET permission present"
else
  fail "INTERNET permission missing"
fi

echo "--- production networking defaults ---"
if grep -q "$PROD_API/hubs/session" "$GAME/Scripts/Network/SessionNetworkClient.cs"; then
  ok "SignalR default points to production API"
else
  fail "SignalR default does not point to $PROD_API"
fi

if grep -R -q --exclude-dir=bin --exclude-dir=obj '51-254-140-87\|localhost:5080' "$ANDROID" "$GAME"; then
  warn "development/legacy API host remains in Android/Game sources; verify it is an inspector override"
else
  ok "no legacy API host in Android/Game sources"
fi

echo "--- release artifacts ---"
APK_DIR="$ANDROID/bin/Release"
if find "$APK_DIR" -type f -name '*.apk' -print -quit 2>/dev/null | grep -q .; then
  ok "APK artifact exists"
else
  warn "APK not found; run dotnet publish first"
fi
if find "$APK_DIR" -type f -name '*.aab' -print -quit 2>/dev/null | grep -q .; then
  ok "AAB artifact exists"
else
  warn "AAB not found; run dotnet publish -p:AndroidPackageFormat=aab"
fi

echo "--- deployment prerequisites ---"
[[ -f "$ROOT/deploy/ovh/compose.production.yml" ]] && ok "production Compose exists" || fail "production Compose missing"
[[ -f "$ROOT/deploy/ovh/Caddyfile.project.caddy" ]] && ok "project Caddy fragment exists" || fail "project Caddy fragment missing"

echo ""
echo "=== Results: $PASS OK, $WARN warnings, $FAIL failures ==="
[[ "$FAIL" -eq 0 ]]
