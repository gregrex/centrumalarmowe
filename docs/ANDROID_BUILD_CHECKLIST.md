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
