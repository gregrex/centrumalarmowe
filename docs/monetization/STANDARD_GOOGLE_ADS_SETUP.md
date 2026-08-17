# Standardowe rozwiązanie Google Ads — Android i Web

## Zaimplementowane fundamenty

- Android ma w `AndroidManifest.xml` identyfikator aplikacji AdMob `ca-app-pub-8606963515245446~5759778469`.
- Projekt Android odwołuje się do oficjalnych bindingów .NET dla Google Mobile Ads SDK (`Xamarin.GooglePlayServices.Ads` 23.6.0) i UMP (`Xamarin.Google.UserMessagingPlatform` 3.1.0).
- `MainActivity` odświeża UMP przy każdym uruchomieniu, wyświetla wymagany formularz i udostępnia bramkę `CanRequestAds`; nie inicjalizuje ani nie ładuje reklamy.
- Jest przygotowany punkt integracji `ShowPrivacyOptions()` dla widocznej pozycji „Prywatność” w ustawieniach gry.
- Produkcyjny identyfikator Rewarded Ad Unit Android jest przechowywany wyłącznie w `data/config/ads.settings.json`.
- Konfiguracja jest **fail-closed**: `AdsEnabled`, `RewardedAdsEnabled`, `RewardedSsvEnabled` i `CmpConfiguredForProduction` są domyślnie `false`. `IAdsConfigurationService` dopuści żądanie reklamy nagradzanej wyłącznie, gdy wszystkie te warunki oraz kompletne Android ID są prawdziwe.

## Czynności w Google — wymagane przed włączeniem reklam

1. W AdMob dodaj aplikację Android o package name `pl.centrumalarmowe.alarm112` i sprawdź App ID.
2. W AdMob → **Privacy & messaging** utwórz oraz opublikuj wiadomości UMP, w tym wiadomość europejską i opcje prywatności.
3. W wybranej jednostce Rewarded włącz **server-side verification** i ustaw callback: `https://centrumalarmowe.gbcom.pl/api/rewarded-ads/ssv`.
4. W konfiguracji aplikacji ustaw produkcyjne flagi dopiero po teście na Google test ad unit `ca-app-pub-3940256099942544/5224354917`.
5. Dla webu skonfiguruj Google-certified CMP w AdSense → Privacy & messaging dla domeny `centrumalarmowe.gbcom.pl`; skrypt AdSense nie może być dodany przed rozstrzygnięciem CMP.

## Reguły bezpieczeństwa

- UMP ma odświeżać zgodę przy każdym uruchomieniu; dopiero `canRequestAds` może otworzyć bramkę reklamową.
- Przycisk reklamy nagradzanej jest oddzielnym działaniem użytkownika; zgoda CMP go nie zastępuje.
- Callback klienta nie przyznaje dostępu. Serwer dopuszcza nagrodę wyłącznie po weryfikacji podpisu ECDSA callbacku SSV, poprawnym `transaction_id`, identyfikatorze jednostki i powiązanej próbie.
- Wersje Debug używają wyłącznie testowych reklam; nie klikaj reklam produkcyjnych podczas testów.

## Stan i ograniczenia

Nie włączono reklam produkcyjnych, ponieważ wiadomości UMP/CMP oraz publiczny callback SSV wymagają ustawienia w panelach Google i wdrożonym VPS. Nie dodano iOS — brak jego App ID oraz Rewarded Ad Unit ID.

Testy konfiguracji backendu przechodzą, a pełny build Androida na .NET 10 przechodzi po usunięciu nieistniejących referencji `Stride.Graphics.*` i aktualizacji TFM. Przed publikacją nadal trzeba usunąć ostrzeżenia zależności Stride opisane w `docs/implementation/NET10_UPGRADE.md`.
