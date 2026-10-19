# Standardowe rozwiązanie Google Ads — Android i Web

## Zaimplementowane fundamenty

- Android ma wpisane App ID AdMob przekazane w `reklamakey.txt`;
  `pub-8606963515245446` pozostaje osobnym identyfikatorem wydawcy i nie jest przekształcany w App ID.
- Projekt Android odwołuje się do oficjalnych bindingów .NET dla Google Mobile Ads SDK (`Xamarin.GooglePlayServices.Ads` 23.6.0) i UMP (`Xamarin.Google.UserMessagingPlatform` 3.1.0).
- `MainActivity` odświeża UMP przy każdym uruchomieniu, wyświetla wymagany formularz i udostępnia bramkę `CanRequestAds`; natywny `RewardedAdCoordinator` inicjalizuje i ładuje reklamę dopiero po tej bramce oraz po akceptacji próby przez serwer.
- Jest przygotowany punkt integracji `ShowPrivacyOptions()` dla widocznej pozycji „Prywatność” w ustawieniach gry.
- Produkcyjny App ID i Rewarded Ad Unit Android są przechowywane w kontrolowanej konfiguracji
  `data/config/ads.settings.json`; pochodzą z przekazanych wartości, a nie z dopisywania prefiksu/sufiksu.
- Konfiguracja jest **fail-closed**: `AdsEnabled`, `RewardedAdsEnabled`, `RewardedSsvEnabled` i `CmpConfiguredForProduction` są domyślnie `false`. `IAdsConfigurationService` dopuści żądanie reklamy nagradzanej wyłącznie, gdy wszystkie te warunki oraz kompletne Android ID są prawdziwe.

## Czynności w Google — wymagane przed włączeniem reklam

1. W AdMob dodaj aplikację Android o package name `pl.centrumalarmowe.alarm112` i sprawdź App ID.
2. W AdMob → **Privacy & messaging** utwórz oraz opublikuj wiadomości UMP, w tym wiadomość europejską i opcje prywatności.
3. W wybranej jednostce Rewarded włącz **server-side verification** i ustaw callback: `https://centrumalarmowe.gbcom.pl/api/admob/ssv/reward`.
4. W konfiguracji aplikacji ustaw produkcyjne flagi dopiero po teście na Google test ad unit `ca-app-pub-3940256099942544/5224354917`.
5. Dla webu skonfiguruj Google-certified CMP w AdSense → Privacy & messaging dla domeny `centrumalarmowe.gbcom.pl`; skrypt AdSense nie może być dodany przed rozstrzygnięciem CMP.

## Reguły bezpieczeństwa

- UMP ma odświeżać zgodę przy każdym uruchomieniu; dopiero `canRequestAds` może otworzyć bramkę reklamową.
- Przycisk reklamy nagradzanej jest oddzielnym działaniem użytkownika; zgoda CMP go nie zastępuje.
- Callback klienta nie przyznaje dostępu. Serwer dopuszcza nagrodę wyłącznie po weryfikacji podpisu ECDSA callbacku SSV, poprawnym `transaction_id`, identyfikatorze jednostki i powiązanej próbie.
- Próby i granty są przechowywane w PostgreSQL; ponowione `transaction_id` jest obsługiwane idempotentnie, a grant jednorazowy lub czasowy jest zużywany atomowo.
- Wersje Debug używają wyłącznie testowych reklam; nie klikaj reklam produkcyjnych podczas testów.

## Stan i ograniczenia

Nie włączono reklam produkcyjnych, ponieważ wiadomości UMP/CMP oraz publiczny callback SSV wymagają ustawienia w panelach Google i wdrożonym VPS. Nie dodano iOS — brak jego App ID oraz Rewarded Ad Unit ID.

Testy konfiguracji backendu przechodzą, a pełny build Androida na .NET 10 przechodzi po usunięciu nieistniejących referencji `Stride.Graphics.*` i aktualizacji TFM. Przed publikacją nadal trzeba usunąć ostrzeżenia zależności Stride opisane w `docs/implementation/NET10_UPGRADE.md`.
