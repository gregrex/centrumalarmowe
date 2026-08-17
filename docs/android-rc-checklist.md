# Android Release Candidate — Checklist wdrożeniowy
> Projekt: 112 Centrum Alarmowe  
> Backend: `https://centrumalarmowe.51-254-140-87.sslip.io`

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
- [ ] **Package Name** → `pl.gbcom.alarm112` (musi być unikalna)
- [ ] **Version** → zaktualizowana do bieżącej (np. `0.26.0`)
- [ ] **Bundle Version Code** → inkrementowany (int, wymagany przez Google Play)
- [ ] **Minimum API Level** → 24 (Android 7.0)
- [ ] **Target API Level** → 34 (wymagane przez Google Play 2024+)
- [ ] **Scripting Backend** → IL2CPP
- [ ] **Target Architectures** → ARM64 ✅, ARMv7 ✅ (arm64-v8a + armeabi-v7a)
- [ ] **Internet Access** → `Require`
- [ ] **Write Permission** → `External (SDCard)` (jeśli logowanie na disk)

### Quality / Graphics

- [ ] URP asset przypisany do QualitySettings (Mobile profile)
- [ ] Batching dynamiczny włączony
- [ ] VSync ustawiony na `Don't Sync` (gra steruje FPS)

---

## 3. API i sieć

- [ ] `Alarm112ApiClient.ProductionBaseUrl` = `https://centrumalarmowe.51-254-140-87.sslip.io`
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
curl -sf https://centrumalarmowe.51-254-140-87.sslip.io/health/live | jq .

# Health ready (sprawdza DB + Redis)
curl -sf https://centrumalarmowe.51-254-140-87.sslip.io/health/ready | jq .

# Utwórz sesję demo
curl -sf -X POST https://centrumalarmowe.51-254-140-87.sslip.io/api/sessions/demo | jq .

# Pełny smoke test
.\tools\smoke-v27.ps1
# lub:
SMOKE_API_BASE=https://centrumalarmowe.51-254-140-87.sslip.io bash tools/smoke-v27.sh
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
- [ ] Commit + tag: `git tag v0.26.0 && git push origin v0.26.0`

---

## 8. Wdrożenie na serwer (jeśli kod backendu się zmienił)

```bash
ssh ubuntu@51.254.140.87
cd /opt/alarm112
git pull origin master
docker compose -p alarm112 -f infra/docker-compose.prod.yml up -d --build api
docker compose -p alarm112 -f infra/docker-compose.prod.yml ps
```

- [ ] Kontener `alarm112_api` → `healthy`
- [ ] `curl https://centrumalarmowe.51-254-140-87.sslip.io/health/live` → HTTP 200

---

*Ostatnia aktualizacja: v26 — sslip.io deploy*
