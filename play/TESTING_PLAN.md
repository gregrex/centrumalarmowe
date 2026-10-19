# Plan testów Google Play

## Internal testing

Cel: szybka walidacja instalacji, startu i regresji bez publicznej widoczności.

- Track: `Internal testing`.
- Artefakt: signed AAB z `BUILD_AND_SIGN.md`.
- Grupa: zespół developerski i QA.
- Sprawdź: instalacja, cold start, zgoda UMP/telemetryka, start dyżuru, dispatch, reconnect, bot fallback, logcat i crashy.

## Closed testing

Jeśli konto jest osobiste i zostało utworzone po 2023-11-13, Google wymaga przed production access zamkniętego testu z minimum 12 testerami opted-in przez co najmniej 14 kolejnych dni. Opt-out i ponowne wejście przerywa ciągłość.

Przygotuj:

- listę minimum 12 testerów i adresów Google;
- instrukcję instalacji oraz krótkie zadania testowe;
- formularz feedbacku bez zbierania zbędnych danych osobowych;
- dziennik buildów, crashy, regresji i poprawek;
- dowody aktywnego używania testu przez wymagany okres.

## Scenariusz testowy

1. Fresh install i update z poprzedniego versionCode.
2. Start bez sieci, powrót sieci i reconnect SignalR.
3. Sesja demo z czterema rolami i botem przejmującym brakującego gracza.
4. Wybór incydentu i wysłanie jednostki bez podwójnej akcji po retry.
5. Przejście aplikacji w tło i powrót.
6. Telemetria odrzucona: gameplay nadal działa.
7. Telefon API 26 oraz telefon/AVD API 36.
8. Sprawdzenie, że nie są żądane lokalizacja, mikrofon, aparat, SMS ani Call Log.

## Kryterium go/no-go

Go dopiero po: 0 crashów blokujących, pozytywnym cold start, poprawnym AAB/Play App Signing, potwierdzonym backendzie HTTPS/WSS, zamkniętych deklaracjach Play Console i zaakceptowanym feedbacku z closed test.
