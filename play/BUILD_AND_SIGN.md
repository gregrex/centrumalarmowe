# Build, podpis i upload AAB

## Konfiguracja aplikacji

Źródło: `client-stride/Alarm112.Android/Alarm112.Android.csproj`.

- `ApplicationId`: `pl.centrumalarmowe.alarm112`
- `ApplicationVersion`: `1`
- `ApplicationDisplayVersion`: `0.1.0`
- `TargetFramework`: `net10.0-android36.1`
- `SupportedOSPlatformVersion`: `26.0`

`ApplicationVersion` jest `versionCode` i musi rosnąć przy każdym uploadzie. Nie używaj ponownie numeru już przesłanego do Play Console.

## Lokalny build diagnostyczny — bez klucza produkcyjnego

```powershell
dotnet restore client-stride/Alarm112.Android/Alarm112.Android.csproj
dotnet publish client-stride/Alarm112.Android/Alarm112.Android.csproj `
  -c Release `
  -p:AndroidPackageFormat=aab `
  -p:AndroidKeyStore=false `
  -p:ApplicationVersion=1 `
  -p:ApplicationDisplayVersion=0.1.0
```

Taki plik służy do lokalnej inspekcji i nie jest gotowy do publikacji w Google Play.

## Produkcyjny build z upload key

Keystore i hasła przechowuj poza repozytorium, najlepiej jako sekrety CI. Użyj upload key przeznaczonego dla Play App Signing; nie udostępniaj Google prywatnego klucza podpisu aplikacji, jeśli klucz ma być zarządzany przez Google.

```powershell
$env:PLAY_KEYSTORE = 'D:\secure\alarm112-upload.keystore'
$env:PLAY_KEY_ALIAS = 'alarm112-upload'
$env:PLAY_KEYSTORE_PASSWORD = '<z-sekretu>'
$env:PLAY_KEY_PASSWORD = '<z-sekretu>'

dotnet publish client-stride/Alarm112.Android/Alarm112.Android.csproj `
  -c Release `
  -p:AndroidPackageFormat=aab `
  -p:AndroidKeyStore=true `
  -p:AndroidSigningKeyStore=$env:PLAY_KEYSTORE `
  -p:AndroidSigningKeyAlias=$env:PLAY_KEY_ALIAS `
  -p:AndroidSigningStorePass=$env:PLAY_KEYSTORE_PASSWORD `
  -p:AndroidSigningKeyPass=$env:PLAY_KEY_PASSWORD `
  -p:ApplicationVersion=<nowy-version-code> `
  -p:ApplicationDisplayVersion=<nowa-wersja>
```

W CI zamień wartości `<...>` na sekrety/parametry pipeline. Nie zapisuj ich w `.ps1`, `.env`, logach builda ani w commitach.

## Weryfikacja artefaktu

```powershell
$aab = Get-ChildItem client-stride/Alarm112.Android/bin/Release -Recurse -Filter *.aab | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Get-FileHash $aab.FullName -Algorithm SHA256

# Opcjonalnie, jeśli bundletool jest zainstalowany:
java -jar bundletool.jar validate --bundle=$aab.FullName
```

Po uploadzie sprawdź w Play Console wygenerowane APK, manifest, supported devices, rozmiar instalacji i ostrzeżenia dotyczące SDK.

## Kontrola bibliotek natywnych i 16 KB

Build z aktualnym Stride/Silk.NET raportuje `XA0141` dla `libstrideaudio.so`, `libfreetype.so`, `libbulletc.so`, `libstridevr.so`, `libmain.so` i `libSDL2.so`. Nie traktuj ostrzeżeń jako zaliczonej zgodności. Przed release'em:

1. zaktualizuj lub przebuduj zależności NDK do wariantu zgodnego z 16 KB;
2. sprawdź ELF i wyrównanie bibliotek w artefakcie AAB;
3. zainstaluj bundle na obrazie Google Play 16 KB i sprawdź `adb shell getconf PAGE_SIZE` = `16384`;
4. wykonaj cold start, wejście do dyżuru i test połączenia online.

Na tej maszynie obraz `system-images;android-36.1;google_apis_playstore_ps16k;x86_64` został pobrany, ale AVD pozostał `offline`, więc test 16 KB nie jest oznaczony jako zaliczony.

## Play Console

1. Utwórz aplikację jako `Game`, język domyślny `pl-PL`.
2. Uzupełnij Store listing z plików `STORE_LISTING_PL.md` i [ASSET_MANIFEST.md](ASSET_MANIFEST.md).
3. Uzupełnij App content z [APP_CONTENT.md](APP_CONTENT.md).
4. Skonfiguruj Play App Signing przy pierwszym release.
5. Utwórz najpierw Internal testing, potem Closed testing.
6. Dla osobistego konta spełnij 12 testerów / 14 kolejnych dni przed production access.
7. Rollout produkcyjny wykonaj stopniowo po akceptacji.
