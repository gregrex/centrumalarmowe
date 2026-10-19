# Google Play — 112: Centrum Alarmowe

Pakiet przygotowania publikacji dla aplikacji Android `pl.centrumalarmowe.alarm112`.

Stan na **2026-09-01**: techniczny release candidate, **nie publikować jeszcze produkcyjnie**. Kod buduje AAB i ma target API 36, ale przed wysłaniem trzeba zamknąć podpis produkcyjny, materiały sklepu, dokumenty prawne, deklaracje Play Console oraz test zamknięty.

## Szybkie dane

| Pole | Wartość |
|---|---|
| Nazwa aplikacji | `112: Centrum Alarmowe` |
| Package / Application ID | `pl.centrumalarmowe.alarm112` |
| Wersja widoczna | `0.1.0` |
| versionCode | `1` — zwiększ przy każdym kolejnym uploadzie |
| Min SDK | Android 8.0 / API 26 |
| Target SDK | Android 16 / API 36 (`net10.0-android36.1`) |
| Format Play | Android App Bundle (`.aab`) |
| Backend | `https://api.centrumalarmowe.gbcom.pl` |
| SignalR | `https://api.centrumalarmowe.gbcom.pl/hubs/session` |
| Polityka prywatności | `https://centrumalarmowe.gbcom.pl/polityka-prywatnosci` — wymaga finalnej treści i potwierdzenia administratora |
| Support | `https://centrumalarmowe.gbcom.pl/#contact` oraz publiczny e-mail wsparcia — uzupełnić przed wysłaniem |

## Zawartość katalogu

- [STORE_LISTING_PL.md](STORE_LISTING_PL.md) — polska karta sklepu, gotowa do wklejenia.
- [STORE_LISTING_EN.md](STORE_LISTING_EN.md) — angielska lokalizacja karty sklepu.
- [APP_CONTENT.md](APP_CONTENT.md) — robocze odpowiedzi do App content i Data safety.
- [RELEASE_CHECKLIST.md](RELEASE_CHECKLIST.md) — bramki konta, release, polityk i QA.
- [BUILD_AND_SIGN.md](BUILD_AND_SIGN.md) — budowanie AAB, podpis i Play App Signing.
- [ASSET_MANIFEST.md](ASSET_MANIFEST.md) — wymagane ikony, feature graphic, screenshoty i wideo.
- [REVIEWER_ACCESS.md](REVIEWER_ACCESS.md) — instrukcja dla recenzenta Google.
- [TESTING_PLAN.md](TESTING_PLAN.md) — internal/closed testing i wymaganie 12×14 dni.
- [RELEASE_NOTES_0.1.0.md](RELEASE_NOTES_0.1.0.md) — notatki pierwszego wydania.
- [release-metadata.json](release-metadata.json) — maszynowy manifest release.
- [BUILD_EVIDENCE_2026-09-01.md](BUILD_EVIDENCE_2026-09-01.md) — hash AAB i wyniki testów emulatora.
- [LEGAL_AND_CONTACT_INPUTS.md](LEGAL_AND_CONTACT_INPUTS.md) — znane dane operatora i pola wymagające zatwierdzenia.
- [assets/README.md](assets/README.md) — katalog na finalne materiały graficzne.

## Bramki publikacji

### Zielone

- package ID, min SDK i target API są ustawione;
- `Alarm112.sln` oraz `Alarm112.Stride.sln` budują się bez błędów;
- własny manifest klienta deklaruje tylko Internet, stan sieci i wibracje;
- nie ma uprawnień SMS, rejestru połączeń, lokalizacji, aparatu ani mikrofonu;
- lokalny AVD Google Play API 36.1 jest zainstalowany.

### Żółte

- obecny launcher icon jest tymczasowym wektorowym stubem — potrzebna finalna ikona Play 512×512;
- wersja `0.1.0` / `versionCode 1` jest wersją techniczną;
- AAB musi zostać zbudowany i podpisany upload key na bezpiecznym stanowisku;
- trzeba potwierdzić produkcyjny URL polityki prywatności, e-mail supportu i dane wydawcy.
- zależności natywne raportują brak potwierdzonej zgodności z rozmiarem strony 16 KB; przed 2027-02-01 trzeba zaktualizować/przebudować biblioteki i wykonać test na obrazie 16 KB.

### Czerwone — blokują wysłanie

- brak produkcyjnego keystore/upload key poza repozytorium;
- brak kompletu finalnych screenshotów i feature graphic;
- polityka prywatności nadal oznacza treść jako demo i wymaga zatwierdzenia prawnego;
- nieuzupełnione Data safety, Ads, Target audience i IARC w Play Console;
- dla osobistego konta dewelopera utworzonego po 2023-11-13: zamknięty test z minimum 12 testerami przez 14 kolejnych dni i wniosek o production access;
- brak testu na fizycznym urządzeniu Android oraz brak potwierdzenia produkcyjnego backendu.
- obecny build nie jest jeszcze dowodem zgodności z 16 KB; traktuj to jako blokadę release'u produkcyjnego, jeśli termin lub urządzenia docelowe wymagają tej kompatybilności.

## Oficjalne źródła Google

- [Create and set up your app](https://support.google.com/googleplay/android-developer/answer/9859152)
- [Target API level policy](https://support.google.com/googleplay/android-developer/answer/11926878)
- [Add preview assets](https://support.google.com/googleplay/android-developer/answer/9866151)
- [Prepare your app for review](https://support.google.com/googleplay/android-developer/answer/9859455)
- [Data safety](https://support.google.com/googleplay/android-developer/answer/10787469)
- [Content ratings](https://support.google.com/googleplay/android-developer/answer/9859655)
- [Declare whether your app contains ads](https://support.google.com/googleplay/android-developer/answer/9857753)
- [Target audience and content](https://support.google.com/googleplay/android-developer/answer/9867159)
- [Data deletion / account deletion](https://support.google.com/googleplay/android-developer/answer/13327111)
- [Developer verification](https://support.google.com/googleplay/android-developer/answer/15633622)
- [SDK requirements](https://support.google.com/googleplay/android-developer/answer/13326895)
- [App testing requirements for new personal developer accounts](https://support.google.com/googleplay/android-developer/answer/14151465)
- [Android App Bundles](https://support.google.com/googleplay/android-developer/answer/9844279)
- [Support 16 KB page sizes](https://developer.android.com/guide/practices/page-sizes)

Przed wysłaniem sprawdź te strony ponownie, ponieważ Google może zmienić terminy i formularze.
