# Plan reklam i zgód — stan wyjściowy

## Ustalenia

- Web to server-rendered ASP.NET Core Minimal Web, nie SPA. `AdminWeb` ma Basic Auth dla `/admin` i istniejący system feature flags po stronie API.
- Android i iOS są klientami Stride .NET 10, nie MAUI/Blazor. Nie ma AdSense, płatności, subskrypcji ani kont end-user. Konfiguracja Google Mobile Ads/UMP jest obecna, ale reklamy pozostają wyłączone do czasu ukończenia CMP i SSV.
- Nie ma produkcyjnych App ID ani Ad Unit ID AdMob. Jedyny dopuszczalny Android/iOS test unit zostanie traktowany wyłącznie jako konfiguracja Debug; wydanie Release bez prawidłowych wartości zostanie zablokowane.
- Nie ma skonfigurowanego, certyfikowanego przez Google CMP/UMP. Do czasu konfiguracji w panelach Google każda reklama i próba reklamy nagradzanej pozostaje zablokowana fail-closed.

## Plan implementacji

1. Dodać neutralne modele konfiguracji reklam, CMP i prawnej gotowości, wraz z walidacją środowiska produkcyjnego.
2. Dodać jedną serwerową politykę widoczności reklam; domyślnie reklamy wyłączone, bez skryptu i bez requestów.
3. Dodać kontrolowaną konfigurację administratora oraz panel diagnostyczny, bez możliwości wklejenia skryptu/CMP/HTML.
4. Dodać server-side access/reward: próbę reklamy, grant dostępu, idempotencję transakcji i weryfikację AdMob SSV. Nie przyznawać dostępu po callbacku klienta. **Wykonane backendowo; aktywacja nadal zablokowana.**
5. Dodać konfigurację natywną Stride i adapter Android Rewarded Ads tylko po zweryfikowaniu aktualnego SDK; nie udawać integracji AdMob na Windowsie ani WebView. **Adapter Android wykonany, produkcyjnie zablokowany flagami.**
6. Dodać dokumentację, testy polityk i listę blokujących ustawień panelu Google.

## Weryfikacja implementacji Android UMP (2026-10-19)

- Payload zgody odzwierciedla udostępniany przez UMP status: `Unknown`, `NotRequired`, `Required`, `Obtained` lub lokalny `Error`. Nie wywodzi wyboru reklam spersonalizowanych z `Obtained`, bo API UMP nie rozróżnia tego w `ConsentStatus`.
- Nieprzetworzone żądanie reklam nie przechodzi przy błędzie aktualizacji informacji ani błędzie formularza UMP. Klient nadal wymaga `CanRequestAds`; backend nadal ma flagi reklam i SSV wyłączone domyślnie.
- Żądanie AdMob jawnie ustawia `npa=1` jako parametr AdMob; nie polega wyłącznie na deklaracji w payloadzie zgody.
- Status/cancel/client-reward dla próby wymagają właściciela: subject JWT dla użytkownika albo `X-Anonymous-Installation-Id` dla anonimowego urządzenia. Obcy właściciel otrzymuje `404`, a status próby zwraca tylko pola potrzebne klientowi.
- `SetTagForUnderAgeOfConsent(false)` oznacza brak oznaczenia requestu jako użytkownika poniżej wieku zgody; SDK UMP ma tę wartość domyślnie. Nie jest to weryfikacja wieku ani deklaracja audience. Ponieważ właściciel nie zatwierdził audience/age policy, reklamy pozostają wyłączone (`adsEnabled`, rewarded ads, SSV i `cmpConfiguredForProduction` false); nie aktywować ich przed tą decyzją.
- Telemetry ingest przyjmuje wyłącznie ograniczone wymiary i zdarzenie po zgodzie; niezatwierdzony `PayloadJson` jest odrzucany i nie trafia do store. Obecne klienty nie wysyłają tego pola. Umożliwienie payloadu wymaga osobnej allowlisty pól i przeglądu prywatności. Trwały zapis jest fail-closed przy `Telemetry:RetentionDays=0` (domyślnie); dodatnia wartość włącza zapis i codzienną retencję, ujemna blokuje start. Konkretny okres produkcyjny oraz polityka erasure nadal wymagają decyzji właściciela i przeglądu prywatności.
- Weryfikacja lokalna: Android Release APK build PASS (0 błędów, 26 ostrzeżeń XA0141/XA4301); `dotnet test Alarm112.sln -c Release --no-restore` PASS (285/285), w tym testy własności próby. To nie potwierdza działania formularza UMP, rzeczywistego AdMob requestu, polityki regionalnej ani konfiguracji konsoli. Pozostają testowa jednostka reklamowa/urządzenie oraz store/legal review.

Źródła API: [UMP ConsentInformation](https://developers.google.com/admob/android/reference/privacy/com/google/android/ump/ConsentInformation), [UMP ConsentStatus](https://developers.google.com/admob/android/reference/privacy/com/google/android/ump/ConsentInformation.ConsentStatus), [UMP age tag](https://developers.google.com/admob/android/reference/privacy/com/google/android/ump/ConsentRequestParameters.Builder), [AdMob non-personalized request extras](https://developers.google.com/admob/android/next-gen/migration/migrate-ad-requests).

## Blokery publikacji reklam

- brak certyfikowanego Web CMP (TCF) skonfigurowanego dla `centrumalarmowe.gbcom.pl`,
- brak wiadomości Privacy & messaging w AdSense/AdMob,
- Android App ID i Rewarded Ad Unit ID zostały przekazane w repozytoryjnym pliku
  `reklamakey.txt` i są przepisane do `data/config/ads.settings.json`; nie są wyliczane z
  identyfikatora wydawcy. Wartości iOS pozostają nieuzupełnione,
- endpoint SSV i weryfikator są zaimplementowane (`/api/admob/ssv/reward`), ale nie zostały jeszcze skonfigurowane i przetestowane produkcyjnie w panelu Google,
- brak decyzji o treściach chronionych, abonamencie i polityce dostępu.
