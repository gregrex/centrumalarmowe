# Migracja do .NET 10

## Zakres

- Backend, AdminWeb i testy były już kierowane do `net10.0`; wersję SDK utrwala `global.json` (`10.0.302` z bezpiecznym przejściem do nowszego feature bandu 10).
- Klient Stride został podniesiony do `net10.0`, `net10.0-windows7.0`, `net10.0-android36.1` i `net10.0-ios`. Android kompiluje przeciw API 36.1 z zainstalowanego workloadu (spełnia wymóg bindingów Google), a `SupportedOSPlatformVersion` zachowuje `minSdkVersion` 26.
- Usunięto przestarzałe ręczne ustawienia `AndroidManifestMerger` i `AndroidManifestOverlay`; .NET for Android automatycznie odczytuje `Properties/AndroidManifest.xml`, co zapobiega podwójnemu łączeniu manifestu.
- Klient SignalR i logowanie konsolowe podniesiono do gałęzi `10.0.8`; usunięto zbędne odwołanie do pakietu `System.Text.Json`, ponieważ dostarcza go współdzielony framework .NET 10.
- Usunięto trzy nieistniejące w NuGet referencje `Stride.Graphics.*`; wymagane platformowe zasoby dostarcza `Stride.Engine`, a launchery mobilne odwołują się bezpośrednio do `Stride.Games`.
- Launcher Windows nie odwołuje się już do `Stride.GameStudio`: edytor nie jest zależnością runtime gry, a jego stare zależności NuGet powodowały ostrzeżenia o podatnościach.
- Kod launcherów jest oznaczony rzeczywistymi kontraktami platform (`windows7.0`, `android21.0`), co usuwa fałszywe ostrzeżenia analizatora CA1416 bez ukrywania kontroli dostępności API.
- Skorygowano istniejące użycie API Stride dla przełączania scen, przestrzeni nazw renderingu/UI oraz marginesu elementu głównego, które wcześniej było zasłonięte przez błąd restore.
- Dodano tymczasowy, wyraźnie oznaczony launcher icon i motyw Androida oparty na zasobach systemowych. Należy zastąpić ikonę zatwierdzonym assetem przed publikacją.
- Obrazy Docker API i AdminWeb korzystają ze stabilnych tagów `mcr.microsoft.com/dotnet/*:10.0`, a nie `10.0-preview`.

## Weryfikacja

1. `dotnet build Alarm112.sln --no-restore`
2. `dotnet test Alarm112.sln --no-restore`
3. `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj`
4. Na maszynie z workloadem Android: `dotnet build client-stride/Alarm112.Android/Alarm112.Android.csproj`
5. Na macOS z Xcode i workloadem iOS: `dotnet build client-stride/Alarm112.iOS/Alarm112.iOS.csproj`

Wykonano 2026-08-02:

- `dotnet build Alarm112.sln --no-restore` — powodzenie, 0 ostrzeżeń i 0 błędów;
- wydzielone testy konfiguracji reklam i endpointu administratora — 14/14 zaliczonych;
- kompilacja Debug launchera Windows — powodzenie, 0 ostrzeżeń i 0 błędów;
- kompilacja Debug launchera Android — powodzenie; nie ma ostrzeżeń NuGet ani kodu C#, lecz pozostają ostrzeżenia binariów natywnych opisane niżej;
- `dotnet restore` launchera iOS — powodzenie. Weryfikację kompilacji i uruchomienia iOS trzeba wykonać na macOS z Xcode;
- launcher Windows został uruchomiony po kompilacji jako smoke test.

## Tymczasowy ekran startowy Windows

Repozytorium nie zawiera jeszcze scen Stride ani skompilowanych assetów UI, dlatego sam renderer uruchamiał czarne okno. Launcher Windows renderuje teraz ekran vertical slice (status dyżuru, tryb offline, CTA i stan coop/botów) przez `SpriteBatch`, z własną ilustracją tła `Assets/Generated/operations-center-background.png`. To oznaczony stub integracyjny: po dodaniu scen `Boot` i `Lobby` oraz finalnych assetów powinien zostać zastąpiony przez właściwy flow `GameBootstrapper`.

## Ryzyka do kontroli

Stride 4.3 jest stabilną linią z natywnymi targetami .NET 10, dlatego wszystkie pakiety Stride w kliencie mają spójną wersję `4.3.0.2507`.

Bindingi Google Mobile Ads i UMP zostały podniesione odpowiednio do `125.4.0.2` i `4.0.0.3`, które dostarczają assety `net10.0-android36.0`. Przed wydaniem należy wykonać build i test na każdym docelowym urządzeniu.

Aktualny Stride 4.3 nadal publikuje część używanych bibliotek Android bez wyrównania stron pamięci 16 KB (`Stride.Audio`, `Stride.Graphics`, `Stride.VirtualReality` oraz `Silk.NET.Windowing.Sdl`) i niekiedy przekazuje ich zduplikowane kopie do APK. Nie używane przez aktualny kod pakiety `Stride.Physics` i `Stride.Video` usunięto z `Alarm112.Game`, co obniżyło lokalny Android build z 26 do 23 ostrzeżeń. Pozostałe XA0141/XA4301 pochodzą z używanych zależności; prawidłowa naprawa wymaga wydania Stride/Silk z przebudowanymi bibliotekami albo ich własnej kompilacji, a nie wyciszenia ostrzeżeń. Przed publikacją na Android 16 trzeba użyć zgodnych binariów i wykonać test na urządzeniu ARM64.
