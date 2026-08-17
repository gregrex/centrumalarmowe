# Android Build Checklist — 112: Centrum Alarmowe V26 Preview

## 1. Signing / Keystore

- [ ] Plik keystore zapisany poza repo (`/secrets/ca112.keystore`)
- [ ] Zmienne środowiskowe ustawione w CI: `KEYSTORE_PASSWORD`, `KEY_ALIAS`, `KEY_PASSWORD`
- [ ] Stride: **Edit → Project Settings → Player → Publishing Settings** → wskaż keystore
- [ ] Weryfikacja podpisu: `apksigner verify --verbose build/output.aab`

## 2. Build Profiles

| Profil | Target | Opis |
|--------|--------|------|
| `preview` | APK (arm64-v8a) | Wewnętrzny test na urządzeniu fizycznym |
| `internal` | AAB (arm64-v8a + x86_64) | Google Play Internal Testing |
| `debug` | APK | Szybki build do logów crash |

Komenda preview:
```bash
# Stride CLI (headless)
Stride -batchmode -quit \
  -projectPath . \
  -buildTarget Android \
  -executeMethod BuildScripts.BuildAndroidPreview \
  -logFile build/stride.log
```

## 3. Minimum SDK i Target SDK

- **minSdkVersion**: 24 (Android 7.0 Nougat)
- **targetSdkVersion**: 34 (Android 14)
- Stride: **Player Settings → Other Settings → Identification → Minimum API Level = 24**

## 4. IL2CPP i Scripting Backend

- [ ] Scripting Backend: **IL2CPP** (nie Mono)
- [ ] Target Architectures: `ARM64` obligatoryjnie + `ARMv7` opcjonalnie
- [ ] C++ Compiler Configuration: **Release** dla preview/internal, **Debug** tylko dla dev

## 5. Asset Sizing i Texture Compression

- [ ] Domyślna kompresja: **ASTC** (Android 5+ / wszystkie docelowe urządzenia)
- [ ] Fallback: **ETC2** dla urządzeń bez ASTC (raport Stride profiler)
- [ ] Max size tekstur: 1024px dla UI, 2048px dla mapy miasta, 512px dla ikon roli
- [ ] Sprite atlasy: osobny atlas per HUD role (operator, dispatcher, coordinator, crisis)
- [ ] Sprawdź: **Window → Analysis → Texture Overrides** — nie ma tekstur > 4MB w runtime

## 6. Audio Compression

- [ ] Format: **Vorbis OGG** (compress to 96kbps dla ambientu, 128kbps dla SFX)
- [ ] LoadType: `Decompress on Load` dla krótkich SFX, `Streaming` dla muzyki
- [ ] Stride: **Audio Settings → DSP Buffer Size = Best performance**
- [ ] Weryfikacja: build log nie zawiera nieskompresowanych `.wav` powyżej 1MB

## 7. Manifest Permissions

Wymagane uprawnienia (minimalny zestaw):
```xml
<uses-permission android:name="android.permission.INTERNET" />
<uses-permission android:name="android.permission.ACCESS_NETWORK_STATE" />
<!-- Opcjonalne — tylko jeśli wymagane przez feature: -->
<!-- <uses-permission android:name="android.permission.VIBRATE" /> -->
```

Brak wymaganych uprawnień lokalizacji, mikrofonu, aparatu — nie dodawać bez potrzeby.

## 8. ProGuard / R8 (AAB)

- [ ] Włącz minifikację dla release/internal: `minifyEnabled true` (Gradle)
- [ ] Keep rules dla SignalR client library: sprawdź `proguard-rules.pro`

## 9. Backend URL w Build

- [ ] Preview build → `https://centrumalarmowe.51-254-140-87.sslip.io`
- [ ] Weryfikacja: `Alarm112ApiClient.ProductionBaseUrl` zgadza się z docelowym środowiskiem

## 10. Pre-build Checklist (QA Gate)

- [ ] `dotnet build Alarm112.sln` → 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test Alarm112.sln` → 200/200 testów
- [ ] `.\tools\smoke-v26.ps1` → OK (static + live jeśli API dostępne)
- [ ] Showcase mission flow: Home → Briefing → Runtime → Report bez ślepych ekranów
- [ ] Operator HUD czytelny na 720p portret
- [ ] Dispatcher HUD czytelny na 1080p portret
- [ ] Brak crash loga w Stride Console (żaden `[Exception]`)
