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

## Blokery publikacji reklam

- brak certyfikowanego Web CMP (TCF) skonfigurowanego dla `centrumalarmowe.gbcom.pl`,
- brak wiadomości Privacy & messaging w AdSense/AdMob,
- Android App ID i Rewarded Ad Unit ID zostały przekazane w repozytoryjnym pliku
  `reklamakey.txt` i są przepisane do `data/config/ads.settings.json`; nie są wyliczane z
  identyfikatora wydawcy. Wartości iOS pozostają nieuzupełnione,
- endpoint SSV i weryfikator są zaimplementowane (`/api/admob/ssv/reward`), ale nie zostały jeszcze skonfigurowane i przetestowane produkcyjnie w panelu Google,
- brak decyzji o treściach chronionych, abonamencie i polityce dostępu.
