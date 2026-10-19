# Android Build Checklist — 112: Centrum Alarmowe (.NET 10 / Stride 4.3)

## 1. Signing / Keystore

- [ ] Plik keystore zapisany poza repo (`/secrets/ca112.keystore`)
- [ ] Zmienne środowiskowe ustawione w CI: `KEYSTORE_PASSWORD`, `KEY_ALIAS`, `KEY_PASSWORD`
- [ ] Konfiguracja `AndroidKeyStore` i haseł dostarczona poza repozytorium
- [ ] Weryfikacja podpisu: `apksigner verify --verbose <signed.aab>`

## 2. Build Profiles

| Profil | Target | Opis |
|--------|--------|------|
| `preview` | APK (arm64-v8a) | Wewnętrzny test na urządzeniu fizycznym |
| `internal` | AAB (arm64-v8a + x86_64) | Google Play Internal Testing |
| `debug` | APK | Szybki build do logów crash |

Komenda preview:
```bash
# APK
dotnet publish client-stride/Alarm112.Android/Alarm112.Android.csproj \
  -c Release -p:AndroidPackageFormat=apk -p:AndroidKeyStore=false

# AAB
dotnet publish client-stride/Alarm112.Android/Alarm112.Android.csproj \
  -c Release -p:AndroidPackageFormat=aab -p:AndroidKeyStore=false
```

## 3. Minimum SDK i Target SDK

- **SupportedOSPlatformVersion**: 26.0
- **TargetFramework**: `net10.0-android36.1`
- **ApplicationId**: `pl.centrumalarmowe.alarm112`

## 4. IL2CPP i Scripting Backend

- [x] Release publish używa natywnego pipeline .NET Android
- [ ] Fizyczna instalacja i test na urządzeniu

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

- [ ] Zweryfikuj minifikację i keep rules na buildzie podpisanym sklepowo

## 9. Backend URL w Build

- [x] Preview build → `https://api.centrumalarmowe.gbcom.pl`
- [x] SignalR hub → `https://api.centrumalarmowe.gbcom.pl/hubs/session`

## 10. Pre-build Checklist (QA Gate)

- [x] `dotnet build client-stride/Alarm112.Stride.sln` → 0 błędów (ostrzeżenia bibliotek 16 KB opisane w raporcie)
- [x] `dotnet test Alarm112.sln` → 257/257 testów
- [x] Natywny adapter Rewarded Ads tworzy próbę serwerową i ustawia parametry AdMob SSV
- [x] `tools/android-build-check.sh` → 16 OK, 0 ostrzeżeń, 0 błędów
- [x] `tools/smoke-v26.ps1` → OK lokalnie z działającym API
- [ ] Showcase mission flow: Home → Briefing → Runtime → Report bez ślepych ekranów
- [ ] Operator HUD czytelny na 720p portret
- [ ] Dispatcher HUD czytelny na 1080p portret
- [ ] Brak crash loga w Stride Console (żaden `[Exception]`)
