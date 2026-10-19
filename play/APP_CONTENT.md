# Play Console — App content i Data safety

To jest roboczy arkusz do wypełnienia w Play Console. Ostateczne odpowiedzi muszą odpowiadać dokładnie binarce przesłanej do danego tracku oraz zatwierdzonej polityce prywatności.

## App access

- Czy wymagane jest logowanie: **nie**.
- Instrukcja dla recenzenta: zainstaluj aplikację, uruchom ją i wybierz `ROZPOCZNIJ DYŻUR` / `START DUTY`. Sesja demo tworzy się bez konta. Wymagane jest połączenie z Internetem.
- Jeśli produkcyjny backend jest niedostępny, release nie jest gotowy do wysłania — nie podawaj recenzentowi fikcyjnych danych logowania.
- Kontakt do recenzenta: uzupełnić publiczny e-mail supportu w [REVIEWER_ACCESS.md](REVIEWER_ACCESS.md).

## Ads

Dla bieżącej konfiguracji release (`adsEnabled=false`, `rewardedAdsEnabled=false`, `testAdsEnabled=false`):

- `Contains ads`: **No**, jeśli finalny AAB nie wykonuje żadnych requestów reklamowych.
- Nie publikuj tej odpowiedzi, jeśli przed wysłaniem włączysz AdMob/Rewarded Ads. Wtedy ustaw `Yes`, przeprowadź audyt SDK i zaktualizuj Data safety oraz politykę prywatności.
- W projekcie są biblioteki Google Mobile Ads i UMP oraz adapter rewarded ads. Samo ich istnienie nie zastępuje sprawdzenia zachowania binarki; release gate musi potwierdzić brak requestów przy flagach wyłączonych.

## Data safety — robocza kwalifikacja

| Obszar | Co robi aplikacja/system | Robocza odpowiedź |
|---|---|---|
| Aktywność w aplikacji | Opcjonalna telemetryka zdarzeń sesji, roli i akcji po świadomej zgodzie użytkownika | collected: yes; shared: no; purpose: analytics/functionality; optional: yes |
| Dane diagnostyczne | Serwerowe logi bezpieczeństwa i diagnostyki: czas, endpoint, IP i correlation ID | collected: yes; shared: no; purpose: security/functionality |
| Identyfikator urządzenia | Ścieżka rewarded ads przyjmuje anonimowy identyfikator instalacji, ale jest wyłączona w bieżącym release | nie deklarować bez potwierdzenia artefaktu; po włączeniu reklam przeprowadzić ponowny audyt |
| Dane osobowe/konto | Brak rejestracji, profilu publicznego i logowania użytkownika | no account creation |
| Zakres udostępniania | Brak sprzedaży danych i brak marketingowego profilowania w bieżącym release | no sharing, do potwierdzenia z dostawcami infrastruktury |
| Szyfrowanie | API i SignalR używają HTTPS/WSS w środowisku produkcyjnym | data encrypted in transit: yes |
| Usuwanie danych | Brak kont użytkownika; sesje i telemetryka mają retencję serwerową | odpowiedzieć zgodnie z faktyczną retencją i linkiem kontaktowym |

W Play Console trzeba przejść pełny formularz Data safety, także gdy odpowiedź brzmi „nie zbieramy danych”. Trzeba uwzględnić zachowanie wszystkich zewnętrznych SDK. Nie zaznaczaj „not collected”, jeśli finalna konfiguracja włączy telemetrykę, reklamy albo logi serwerowe.

## Target audience and content

- Roboczy wybór: aplikacja nie jest przeznaczona dla dzieci.
- Gra pokazuje fikcyjne sytuacje alarmowe i presję decyzyjną, ale nie należy zakładać wyniku IARC.
- Przed wysłaniem wypełnij kwestionariusz IARC na podstawie finalnego buildu: przemoc, strach, interakcje online, reklamy i zakupy muszą odpowiadać rzeczywistej wersji.
- Jeśli produkt zostanie oznaczony jako kierowany również do dzieci, trzeba ponownie sprawdzić Families Policy i kwalifikację SDK reklam.

## Content rating

- Formularz IARC jest wymagany dla nowej aplikacji.
- Odpowiedzi: na podstawie realnego buildu, bez ręcznego „wybierania” oczekiwanej kategorii wiekowej.
- Po każdej zmianie treści mogącej zmienić rating wypełnij kwestionariusz ponownie.

## Permissions

Własny manifest deklaruje:

- `android.permission.INTERNET` — sesja online, API i SignalR;
- `android.permission.ACCESS_NETWORK_STATE` — diagnostyka dostępności sieci;
- `android.permission.VIBRATE` — informacja haptyczna, jeśli używana przez gameplay.

Audyt zmergowanego manifestu APK wykazał również uprawnienia dodawane przez zależności Stride/Google Mobile Ads:

- `WAKE_LOCK`, `RECEIVE_BOOT_COMPLETED`, `FOREGROUND_SERVICE`, `BLUETOOTH`;
- `READ_EXTERNAL_STORAGE`, `WRITE_EXTERNAL_STORAGE`;
- `com.google.android.gms.permission.AD_ID` oraz uprawnienia Android Ad Services;
- prywatne uprawnienie `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` aplikacji.

Te wpisy muszą zostać potwierdzone w finalnym AAB w Play Console. Nie oznaczaj automatycznie funkcji jako używanych tylko dlatego, że uprawnienie pochodzi z SDK; sprawdź requesty runtime, zachowanie SDK i deklaracje dostawców. Szczególnie przed włączeniem reklam wykonaj ponowny audyt `AD_ID`, UMP, Data safety i polityki prywatności. Nie dodawaj ręcznie SMS, Call Log, kontaktów, lokalizacji, mikrofonu ani aparatu.

## Kompatybilność 16 KB — otwarty punkt techniczny

Build Release z 2026-09-01 raportuje ostrzeżenia `XA0141` dla natywnych bibliotek `libmain.so`, `libSDL2.so` i `libfreetype.so` dostarczanych pośrednio przez Stride/Silk.NET. APK uruchamia się na standardowym emulatorze 4 KB, ale nie ma jeszcze dowodu zgodności z emulatorem 16 KB. Przed publikacją produkcyjną należy zaktualizować albo przebudować zależności natywne, zweryfikować wyrównanie ELF w AAB i uruchomić test na obrazie 16 KB. To jest również obowiązkowy punkt utrzymaniowy dla aplikacji targetujących Android 15+ przed terminem Google Play 2027-02-01.

Brak zgody na dodawanie SMS, Call Log, kontaktów, lokalizacji, mikrofonu lub aparatu bez osobnej decyzji produktowej i analizy polityki.

## Account deletion

Aplikacja obecnie nie pozwala tworzyć kont. W Play Console zaznacz brak tworzenia kont, jeśli finalny build to potwierdza. Jeżeli później pojawi się konto, trzeba dodać ścieżkę usunięcia w aplikacji i publiczny webowy link do żądania usunięcia danych.

## Privacy policy

Docelowy URL: `https://centrumalarmowe.gbcom.pl/polityka-prywatnosci`.

URL odpowiada HTTP 200, ale na dzień 2026-09-01 serwuje treść oznaczoną jako demo. Nie traktuj samej dostępności strony jako spełnienia wymogu; finalna treść i dane kontaktowe muszą zostać zatwierdzone przed przesłaniem aplikacji.

Przed publikacją właściciel musi:

1. zastąpić treść demo finalną polityką;
2. podać administratora danych, kontakt, cele, dostawców, transfery i retencję;
3. opisać telemetrykę, logi, SDK Google oraz ewentualne reklamy;
4. sprawdzić dostępność URL bez logowania i z urządzenia mobilnego;
5. umieścić link również w aplikacji, jeśli finalny build wymaga tego przez dane wrażliwe, grupę docelową lub używane funkcje.
