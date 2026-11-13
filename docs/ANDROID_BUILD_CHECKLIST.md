# Android Build Checklist — 112: Centrum Alarmowe

## Wersja aktualna — .NET 10 / Stride 4.3

### Przed buildem — konfiguracja produkcyjna

- [x] **API Base URL** w domyślnym kliencie ustawiony na `https://api.centrumalarmowe.gbcom.pl`
- [x] **SignalR Hub URL** ustawiony na `https://api.centrumalarmowe.gbcom.pl/hubs/session`
- [x] `ApplicationId` = `pl.centrumalarmowe.alarm112`
- [x] `TargetFramework` = `net10.0-android36.1`
- [x] `Product Name` = `112: Centrum Alarmowe`
- [x] INTERNET permission w manifeście
- [ ] Keystore produkcyjny dostarczony poza repozytorium
- [ ] Test na fizycznym urządzeniu

### Ustawienia sieciowe (Android)

- [x] `client-stride/Alarm112.Android/Properties/AndroidManifest.xml` zawiera `INTERNET`
- [x] Produkcyjny adres używa HTTPS/WSS; brak wyjątków cleartext
- [x] SignalR używa `/hubs/session`

### Klucze i podpisywanie

- [ ] Keystore plik dostępny w bezpiecznej lokalizacji (NIE w repo)
- [ ] `keyAlias`, `keyPassword`, `storePassword` — w zmiennych środowiskowych CI lub lokalnym `.env`
- [ ] Build → Android → Publishing Settings → wybrano keystore

### Budowanie

```bash
# APK
dotnet publish client-stride/Alarm112.Android/Alarm112.Android.csproj \
  -c Release -p:AndroidPackageFormat=apk -p:AndroidKeyStore=false

# AAB (bez klucza produkcyjnego; podpisz w CI/na bezpiecznym stanowisku)
dotnet publish client-stride/Alarm112.Android/Alarm112.Android.csproj \
  -c Release -p:AndroidPackageFormat=aab -p:AndroidKeyStore=false
```

### Po buildzie — weryfikacja APK/AAB

```bash
# Sprawdź rozmiar
ls -lh *.apk *.aab

# Sprawdź zawartość AAB/APK
tar -tf client-stride/Alarm112.Android/bin/Release/net10.0-android36.1/publish/*.aab \
  | grep -E 'base/(manifest/AndroidManifest.xml|dex/classes.dex)|BundleConfig.pb'

# Zainstaluj i uruchom na urządzeniu
adb install -r *.apk
adb logcat -s Stride | head -50
```

### Testy dymne na urządzeniu

1. Otwórz aplikację → ekran ładowania bez błędów
2. Ekran lobby → pole serwera pokazuje `api.centrumalarmowe.gbcom.pl`
3. Dotknij "Szybka gra" → połączenie z API (lub komunikat o braku połączenia)
4. Logi Stride: brak `System.Net.WebException` ani `SSL handshake` errors
5. Logcat: brak `FATAL EXCEPTION` ani `Stride: EXCEPTION`

### Typowe błędy i rozwiązania

| Błąd | Przyczyna | Rozwiązanie |
|------|-----------|-------------|
| `SSL handshake failed` | Certyfikat Let's Encrypt niezaufany (rzadko) | Sprawdź `network_security_config.xml` |
| `WebSocket: handshake failed` | HTTP zamiast HTTPS | Zmień URL na `wss://` i `https://` |
| `DllNotFoundException: libil2cpp.so` | Zły target CPU | Dodaj ARMv7 do `Target Architectures` |
| `Connection refused` | Backend nie działa | Sprawdź `docker compose -p centrum-alarmowe ps` |
| `CORS error` (w logach backendu) | AllowedOrigins | `appsettings.Production.json` → dodaj bundle ID |

### Automatyczne sprawdzenie konfiguracji

```bash
"$PWD/tools/android-build-check.sh"
```
## Wyniki smoke na emulatorze (v105, sesja 95)

- Srodowisko testowe: emulator-5584 = AVD alarm112-qa-4k-api361, 1080x2400, x86_64, API 36.1 (playstore image). adb z C:\Android\Sdk\platform-tools\adb.exe. emulator-5580 (cudzy projekt) nie byl uzywany.
- Wejscie na emulator: dev Web WASM serwowany z 0.0.0.0:5099, a emulator trafia na host przez 10.0.2.2:5099; API dev na 127.0.0.1:5080 jest widoczne z emulatora jako 10.0.2.2:5080.
- Wymagana zmiana konfiguracji: AllowedHosts w src/Alarm112.Api/appsettings.Development.json:12 musial dostac 10.0.2.2, inaczej Kestrel zwraca 400 z cialem 334 B text/html, a w Chrome wacnie TypeError: Failed to fetch. CORS z src/Alarm112.Api/Program.cs:141-151 nie wymagal zmian.
- Zaliczone na emulatorze: POST /api/sessions/demo = 200 (sessionCode DEMO112); SignalR negotiate = 200 i GET /hubs/session z logiem o zwolnieniu bota po reconnect playera; swipe plus tap w wystanie AMB-01 = OPTIONS dispatch-action 204 i POST dispatch-action 200 (unit=AMB-01, incident=INC-001, result=ok); UI aktualizuje status INC-001 na dispatched, a AMB-01 na on-route. Dowody: artifacts/shot-emu-5.png, artifacts/shot-emu-6.png, artifacts/shot-emu-7.png.
- NIE zaliczone (blockery klienta natywnego): cold start APK konczy sie SDL: Finished main function po okolo 0,58 s bez renderu; warm start = FATAL Cannot allocate SDL Window: Android only supports one window (obowiazkowy am force-stop przed startem); APK nie ma pakietu assetow Stride (zero .sdgs w tar -tf, client-stride/Alarm112.Game/Assets pusty), a client-stride/Alarm112.Game/Scripts/Bootstrap/GameBootstrapper.cs:20 i :45 require Scenes/LobbyScene.
- Gate 16 KB (artifacts/check-apk-16k.mjs): zgodne=277, niezgodne=7. Winne biblioteki: libstrideaudio.so, libfreetype.so, libstridevr.so, libmain.so, libSDL2.so. Dopki to nie jest domkniete, publikacja w Google Play jest zablokowana.
- Build APK w tej turze: dotnet publish z -p:AndroidKeyStore=false przy JAVA_HOME z Android Studio jbr; efekt client-stride/Alarm112.Android/bin/Release/net10.0-android36.1/pl.centrumalarmowe.alarm112-Signed.apk 33 409 284 B, sha256 eaf5c2d427f7. Keystore produkcyjny wciaz brak, wiec pole ponizej pozostaje odhaczone.
- Puapki praktyczne: launchSettings.json nadpisuje ASPNETCORE_URLS, wiec dotnet run wymaga --no-launch-profile; uiautomator dump po swipe zwija drzewo dostepnosci Chrome do samego WebView, wowczas wspolrzedne elementu liczy sie ze zrzutu ekranu; zrzuty wykonuj tylko adb shell screencap plus adb pull (przekierowanie PowerShell uszkadza plik).
