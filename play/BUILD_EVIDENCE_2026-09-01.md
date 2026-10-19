# Dowód weryfikacji Android RC — 2026-09-01

## Artefakt

- AAB: `client-stride/Alarm112.Android/bin/Release/net10.0-android36.1/publish/pl.centrumalarmowe.alarm112-Signed.aab`
- Rozmiar: `36,359,188` bajtów
- SHA-256: `B2C9F4C2BE11B0E43697520270746C4A55AFD455E3FB0C8678A43828BE266D98`
- Package: `pl.centrumalarmowe.alarm112`
- `versionCode`: `1`
- `versionName`: `0.1.0`
- `minSdk`: `26`
- `targetSdk`: `36`
- ABI: `arm64-v8a`, `x86_64`
- Format: AAB z modułem `base`, manifestem i 2 plikami DEX.

Nazwa `Signed` oznacza tutaj lokalny artefakt diagnostyczny. Nie jest to podpis produkcyjny: build wykonano z `AndroidKeyStore=false`, a lokalny APK diagnostyczny ma certyfikat Android Debug. Tego pliku nie wysyłaj do produkcyjnego tracku.

## Wyniki

- Build Release APK: **PASS**, 0 błędów; ostrzeżenia `XA0141`/`XA4301` dotyczą natywnych bibliotek i duplikatów assetów.
- Build Release AAB po poprawce manifestu: **PASS**, 0 błędów.
- Manifest: **PASS** — jeden launcher `crc64f17a84dc995da867.MainActivity`.
- Instalacja na standardowym AVD Google Play: **PASS**.
- Start przez `adb shell monkey -p pl.centrumalarmowe.alarm112 1`: **PASS**.
- Proces po starcie: **PASS**; brak `FATAL EXCEPTION`, `AndroidRuntime` i `SIGSEGV` w sprawdzonym logcat.
- Testy API/integracyjne `Alarm112.Api.Tests`: **PASS — 274/274**.
- `adb shell getconf PAGE_SIZE` na standardowym AVD: `4096`.
- Obraz 16 KB API 36.1: pobrany i AVD utworzony, ale urządzenie pozostało `offline`; test aplikacji w `PAGE_SIZE=16384`: **NOT RUN / NOT PASSED**.

## Powtórzenie builda

```powershell
dotnet publish client-stride/Alarm112.Android/Alarm112.Android.csproj `
  --no-restore -c Release -p:AndroidPackageFormat=aab `
  -p:AndroidKeyStore=false -p:ApplicationVersion=1 `
  -p:ApplicationDisplayVersion=0.1.0
```

Przed publikacją trzeba wykonać produkcyjny build z upload key, sprawdzić wynik w bundletool/Play Console, zamknąć ostrzeżenia 16 KB oraz przejść checklistę z [RELEASE_CHECKLIST.md](RELEASE_CHECKLIST.md).
