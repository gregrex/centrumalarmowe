# Android Release Candidate — Checklist wdrożeniowy
> Projekt: 112 Centrum Alarmowe  
> Backend: `https://api.centrumalarmowe.gbcom.pl`

---

## 1. Środowisko budowania

- [ ] Stride Editor ≥ 2022 LTS (zalecane 2022.3 LTS lub 6 LTS)
- [ ] Android Build Support zainstalowany (via Stride Hub)
- [ ] Android SDK / NDK w ścieżkach Stride Preferences → External Tools
- [ ] JDK 11+ dostępny (`java -version`)
- [ ] `tools/android-build-check.sh` przechodzi bez FAIL (uruchom przed buildem)

---

## 2. Konfiguracja projektu Stride

### Player Settings → Android

- [ ] **Company Name** → `GBCom` (lub faktyczna nazwa firmy)
- [ ] **Product Name** → `112 Centrum Alarmowe`
- [x] **Package Name** → `pl.centrumalarmowe.alarm112`
- [ ] **Version** → zaktualizowana do bieżącej (obecny baseline: `0.1.0`)
- [ ] **Bundle Version Code** → inkrementowany (int, wymagany przez Google Play)
- [x] **Minimum API Level** → 26 (Android 8.0)
- [x] **Target API Level** → 36 (Android 16; wymagane dla nowych aplikacji i aktualizacji od 2026-08-31)
- [ ] **Scripting Backend** → IL2CPP
- [ ] **Target Architectures** → zweryfikować w finalnym AAB; minimalnie ARM64 (`arm64-v8a`)
- [ ] **Internet Access** → `Require`
- [ ] **Write Permission** → `External (SDCard)` (jeśli logowanie na disk)

### Quality / Graphics

- [ ] URP asset przypisany do QualitySettings (Mobile profile)
- [ ] Batching dynamiczny włączony
- [ ] VSync ustawiony na `Don't Sync` (gra steruje FPS)

---

## 3. API i sieć

- [x] klient używa `https://api.centrumalarmowe.gbcom.pl` oraz `/hubs/session`
- [ ] `OperatorDispatcherShowcaseController._apiBaseUrl` = sslip.io URL (domyślnie z const)
- [ ] Brak hardcoded `localhost` w kodzie produkcyjnym (sprawdź `grep -r "localhost" client-stride/Assets/Scripts/Runtime`)
- [ ] `AndroidManifest.xml` ma `usesCleartextTraffic="false"` (HTTPS only)
- [ ] `AndroidManifest.xml` ma permission `android.permission.INTERNET`

---

## 4. Podpisywanie APK / AAB

- [ ] Keystore istnieje (np. `alarm112.keystore`)
- [ ] **NIE commituj keystore do Git** — przechowuj poza repo lub w sejfie
- [ ] Player Settings → Publishing Settings → Keystore skonfigurowany
- [ ] Build type = **Release** (nie Development)
- [ ] `Build App Bundle (.aab)` — dla Google Play Store
- [ ] `Build APK` — opcjonalnie dla testów manualnych

---

## 5. Backend — weryfikacja przed buildem

```bash
# Health live
curl -sf https://api.centrumalarmowe.gbcom.pl/health/live | jq .

# Health ready (sprawdza DB + Redis)
curl -sf https://api.centrumalarmowe.gbcom.pl/health/ready | jq .

# Utwórz sesję demo
curl -sf -X POST https://api.centrumalarmowe.gbcom.pl/api/sessions/demo | jq .

# Pełny smoke test
.\tools\smoke-v27.ps1
# lub:
SMOKE_API_BASE=https://api.centrumalarmowe.gbcom.pl bash tools/smoke-v27.sh
```

- [ ] `/health/live` → `{"ok":true}`
- [ ] `/health/ready` → `{"ok":true}` (DB + Redis zdrowe)
- [ ] `/api/sessions/demo` → zwraca `sessionId`
- [ ] `POST /api/sessions/{id}/dispatch-action` → 200 lub 400 (nie 500)

---

## 6. Testy na urządzeniu przed wydaniem

- [ ] Uruchom na fizycznym telefonie (nie tylko emulator)
- [ ] Flow Operator → Dispatcher → Wynik przechodzi na urządzeniu
- [ ] Brak błędów `Certificate` lub `SSL` w Stride Console
- [ ] SignalR łączy się (`ws://` → `wss://`, sprawdź Stride Console)
- [ ] Reconnect po utracie sieci Wi-Fi → App wraca do sesji
- [ ] Tryb fallback AI bota aktywuje się gdy gracz odejdzie z sesji

---

## 7. Dopuszczenie do wydania

- [ ] `tools/smoke-v27.ps1` → `smoke-v27 ok (live HTTP checks)` ✅
- [ ] `tools/android-build-check.sh` → `0 failures` ✅
- [ ] `dotnet build Alarm112.sln` → `0 Error(s)` ✅
- [ ] AAB podpisany kluczem produkcyjnym
- [ ] Commit + tag odpowiadający zatwierdzonej wersji, np. `v0.1.0`

---

## 8. Wdrożenie na serwer (jeśli kod backendu się zmienił)

```bash
ssh ubuntu@vps-49d453fc.vps.ovh.net
cd /opt/apps/centrum-alarmowe
bash deploy/ovh/deploy-update.sh /home/ubuntu/centrum-alarmowe-current.tar.gz
docker compose -p centrum-alarmowe -f deploy/ovh/compose.production.yml ps
```

- [ ] Kontener `centrum-alarmowe-api` → `healthy`
- [ ] `curl https://api.centrumalarmowe.gbcom.pl/health/live` → HTTP 200

---

*Ostatnia aktualizacja: v26 — sslip.io deploy*
