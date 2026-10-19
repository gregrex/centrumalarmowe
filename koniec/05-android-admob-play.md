<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 5 — Android, AdMob i Google Play

## Prompt wykonawczy

1. Zweryfikuj unikalny application/package ID, versionCode/versionName, min/target SDK i wymaganie Play obowiązujące w dniu wysyłki. Dla wysyłek od 31.08.2026 przyjmij API 36 jako minimum dla zwykłych nowych aplikacji i aktualizacji, chyba że oficjalna polityka wskazuje nowsze wymaganie lub wyjątek.
2. Usuń testowe/placeholder package IDs. Zbuduj Release AAB i oddzielny symbol package; klucz upload przechowuj poza repozytorium i zapisz procedurę rotacji/Play App Signing.
3. Audytuj permissions, foreground services, 16 KB page-size/native libs, eksportowane komponenty, deep links, backup rules i zachowanie offline/background.
4. Wypełnij Play Console: App content, Data safety obejmujące SDK, privacy URL, target audience, content rating, ads declaration, tester access, developer verification, listing PL/EN, ikona, feature graphic i realne screenshoty.
5. Jeżeli aplikacja umożliwia tworzenie kont, zapewnij łatwe usunięcie w aplikacji i publiczną stronę WWW; usuń dane powiązane albo jasno opisz prawnie wymaganą retencję.
6. AdMob: osobne produkcyjne App ID i ad unit IDs z panelu. Publisher ID nie jest ad unit ID. Testowe ID tylko w Debug/test; Release fail-closed przy placeholderze.
7. UMP uruchamiaj natywnie przed inicjalizacją/żądaniem reklam; udostępnij privacy options. Błąd lub canRequestAds=false blokuje reklamy.
8. Interstitial wyłącznie w naturalnych przerwach z frequency cap; rewarded wymaga świadomego kliknięcia. Dostęp chroniony przyznaje dopiero zweryfikowany backendowy SSV z ECDSA, timestamp, transaction_id, ad_unit, reward i idempotencją.
9. Opublikuj i zweryfikuj app-ads.txt na domenie dewelopera wskazanej w listingach.
10. Zainstaluj Release na co najmniej jednym fizycznym urządzeniu; dla BLE/kamery/push/gry użyj macierzy co najmniej dwóch urządzeń. Testuj fresh install, upgrade, offline, background/resume, odmowę zgody, reklamę testową, konto i deletion.

## Dowód zakończenia

- podpisany AAB + SHA-256 + raport metadanych;
- zielony closed/internal track pre-review;
- eksport checklisty Data safety/App content bez danych logowania;
- test UMP/AdMob i test fizycznego urządzenia;
- publiczne privacy/account deletion/app-ads.txt zwracają HTTP 200.
