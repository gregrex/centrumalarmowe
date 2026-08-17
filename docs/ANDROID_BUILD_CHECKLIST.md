# Android Build Checklist — 112: Centrum Alarmowe

## Wersja V26 / V27

### Przed buildem — konfiguracja produkcyjna

- [ ] **API Base URL** w `LobbyController.cs` ustawiony na `https://centrumalarmowe.gbcom1.vps.ovh.net`
- [ ] **SignalR Hub URL** ustawiony na `https://centrumalarmowe.gbcom1.vps.ovh.net/hubs/session`
- [ ] Stride Inspector: `_apiBaseUrl` w `LobbyController` zaktualizowany ręcznie (SerializeField)
- [ ] `Application.Identifier` = `pl.gbcom1.centrumalarmowe`
- [ ] `Bundle Version Code` = aktualna wersja (wg konwencji YYMMDD)
- [ ] `Product Name` = `112: Centrum Alarmowe`
- [ ] **Scripting Backend** = IL2CPP
- [ ] **Target Architectures** = ARM64 + ARMv7
- [ ] **Minify** (Release) = Proguard / R8 włączony
- [ ] **Internet Access** = Required
- [ ] **Write Permission** = Internal (bez SD Card)

### Ustawienia sieciowe (Android)

- [ ] `Assets/Plugins/Android/AndroidManifest.xml` zawiera `INTERNET` permission
- [ ] `usesCleartextTraffic="false"` (produkcja używa HTTPS)
- [ ] `network_security_config.xml` — jeśli wymagany dla WebSocket/SignalR
- [ ] `TrustManagerFactory` — certyfikat Let's Encrypt akceptowany bez pin-ningów

### Klucze i podpisywanie

- [ ] Keystore plik dostępny w bezpiecznej lokalizacji (NIE w repo)
- [ ] `keyAlias`, `keyPassword`, `storePassword` — w zmiennych środowiskowych CI lub lokalnym `.env`
- [ ] Build → Android → Publishing Settings → wybrano keystore

### Budowanie

```bash
# Opcja A: przez Stride CLI
Stride -quit -batchmode -projectPath client-stride \
  -buildTarget Android \
  -executeMethod BuildScript.BuildRelease \
  -logFile build-android.log

# Opcja B: przez Stride Hub → File → Build Settings → Android → Build
```

### Po buildzie — weryfikacja APK/AAB

```bash
# Sprawdź rozmiar
ls -lh *.apk *.aab

# Sprawdź minimum SDK
aapt dump badging *.apk | grep sdkVersion

# Zainstaluj i uruchom na urządzeniu
adb install -r *.apk
adb logcat -s Stride | head -50
```

### Testy dymne na urządzeniu

1. Otwórz aplikację → ekran ładowania bez błędów
2. Ekran lobby → pole serwera pokazuje `centrumalarmowe.gbcom1.vps.ovh.net`
3. Dotknij "Szybka gra" → połączenie z API (lub komunikat o braku połączenia)
4. Logi Stride: brak `System.Net.WebException` ani `SSL handshake` errors
5. Logcat: brak `FATAL EXCEPTION` ani `Stride: EXCEPTION`

### Typowe błędy i rozwiązania

| Błąd | Przyczyna | Rozwiązanie |
|------|-----------|-------------|
| `SSL handshake failed` | Certyfikat Let's Encrypt niezaufany (rzadko) | Sprawdź `network_security_config.xml` |
| `WebSocket: handshake failed` | HTTP zamiast HTTPS | Zmień URL na `wss://` i `https://` |
| `DllNotFoundException: libil2cpp.so` | Zły target CPU | Dodaj ARMv7 do `Target Architectures` |
| `Connection refused` | Backend nie działa | Sprawdź `docker compose -p alarm112 ps` |
| `CORS error` (w logach backendu) | AllowedOrigins | `appsettings.Production.json` → dodaj bundle ID |

### Automatyczne sprawdzenie konfiguracji

```bash
./tools/android-build-check.sh
```
