# Migracja klientów platformowych

## Stan po migracji

Wspólnym źródłem prawdy dla klientów jest backend `Alarm112.Api`, kontrakty `src/Alarm112.Contracts` oraz content JSON. Klient Stride obsługuje Windows, Android i iOS, a web ma osobny klient Blazor WASM, ponieważ Stride nie udostępnia stabilnego backendu WebAssembly.

| Target | Projekt | Stan | Weryfikacja |
|---|---|---|---|
| Web | `client-stride/Alarm112.Web` | działający klient gry: start sesji demo, snapshot, mapa, dispatch, polling | `dotnet build client-stride/Alarm112.Web/Alarm112.Web.csproj` |
| Windows/local | `client-stride/Alarm112.Windows` | domyślny natywny launcher Stride 4.3 z code-native HUD 2D; WinForms pozostaje fallbackiem diagnostycznym | `dotnet run --project client-stride/Alarm112.Windows/Alarm112.Windows.csproj` |
| Android | `client-stride/Alarm112.Android` | target Stride z blokadą portrait i integracją sieciową | `dotnet build client-stride/Alarm112.Android/Alarm112.Android.csproj` |
| iOS | `client-stride/Alarm112.iOS` | target Stride/Metal, portrait manifest, usunięto nieistniejące `Stride.Starter` | build wymaga finalnie macOS + Xcode + signing |

## Uruchomienie web

Uruchom API na `http://localhost:5080`, następnie:

```powershell
dotnet run --project client-stride/Alarm112.Web/Alarm112.Web.csproj
```

Klient jest dostępny pod adresem pokazanym przez dev server. Bazowy adres API jest konfigurowany w `client-stride/Alarm112.Web/wwwroot/appsettings.json`; w środowisku produkcyjnym należy podmienić go na HTTPS. CORS API musi zezwalać na origin klienta webowego.

AdminWeb pakuje wynik klienta podczas buildu i udostępnia go pod `/game/`. Dockerfile
publikuje klienta WASM osobno i kopiuje wynik do obrazu, więc lokalny stack ma jeden host
webowy: `http://localhost:5081/game/`.

## Uruchomienie lokalnego klienta Stride

```powershell
dotnet run --project client-stride/Alarm112.Windows/Alarm112.Windows.csproj
# awaryjny podgląd WinForms:
dotnet run --project client-stride/Alarm112.Windows/Alarm112.Windows.csproj -- --fallback
```

Natywny HUD używa obecnie kodowego kompozytora `SpriteBatch` jako vertical-slice stubu
do czasu importu finalnej sceny i assetów Stride. Przepływ sieciowy i stan sesji pozostają
współdzielone przez `SessionNetworkClient`/`GameSessionManager` oraz backend SignalR.

## Braki przed wydaniem mobilnym

- iOS: build na macOS, certyfikat, provisioning profile, archiwum i test fizycznego urządzenia.
- Android: podpisany AAB, test fizyczny, usunięcie/zaaktualizowanie ostrzeżeń natywnych bibliotek Stride o page size 16 KB.
- Wszystkie platformy: test reconnectu SignalR, lifecycle tła oraz pełny scenariusz coop z przejęciem roli przez AI.

Lokalny build Android Release nie wymaga już interaktywnego jarsignera i tworzy unsigned/debug APK:

```powershell
dotnet build client-stride/Alarm112.Android/Alarm112.Android.csproj -c Release -p:AndroidKeyStore=false -p:AndroidPackageFormat=apk
```

Do produkcyjnego AAB trzeba jawnie przekazać keystore i hasła przez bezpieczny system CI, np. `AndroidKeyStore=true`, `AndroidPackageFormat=aab`, `AndroidSigningKeyStore`, `AndroidSigningKeyAlias` oraz sekrety signingowe.
