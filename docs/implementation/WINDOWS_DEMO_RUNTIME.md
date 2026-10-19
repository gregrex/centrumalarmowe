# Windows demo runtime

## Cel

Ten launcher prezentuje pierwszy lokalny, grywalny przepływ jednej misji bez wymagania gotowych scen Stride. Jest przeznaczony do sprawdzenia czytelności pionowego UI oraz warstwy wizualnej przed podłączeniem pełnych assetów i sesji SignalR.

Windowsowy launcher jest celowo lekkim podglądem UI (WinForms) i korzysta z obrazu tła oraz responsywnego układu w pionie. W repozytorium nie ma jeszcze assetów `Scene`/`GraphicsCompositor` Stride, dlatego właściwy klient Stride pozostaje osobnym punktem integracji dla docelowych scen Android/iOS.

## Sterowanie

- `Enter` / `Spacja`: Home → Briefing → aktywny dyżur;
- `D`: wyślij jednostkę w trakcie dyżuru i przejdź do raportu;
- `R`: z raportu wróć do Home;
- `Esc`: wróć do Home z każdego ekranu.

## Assety autorskie

- `client-stride/Alarm112.Windows/Assets/Generated/operations-center-background.png` — centrum operacyjne;
- `client-stride/Alarm112.Windows/Assets/Generated/city-map-background.png` — mapa taktyczna miasta.

Oba assety zostały wygenerowane na potrzeby prototypu. Nie zawierają logotypów, znaków służb ani tekstu i wymagają późniejszej walidacji licencyjnej oraz testu na urządzeniach mobilnych.

## Mapa dyżuru

Widok aktywnego dyżuru pokazuje na mapie: zgłoszenie `ZGŁ. 01`, jego lokalizację, jednostkę medyczną `ZRM-02`, straż `JRG-1`, patrol `PATROL-4` oraz przerywane trasy dojazdu i ETA. To dane demonstracyjne; ich źródłem produkcyjnym będzie stan incydentu i pozycje jednostek z sesji.

## Dashboard i dostępność

Dashboard uruchamia się w trybie pełnoekranowym z mapą centralną, kolejką zgłoszeń po lewej, listą jednostek po prawej i paskiem decyzji na dole. Klawisz `O` otwiera ustawienia widoku:

- `+` / `-`: skala fontów od 80% do 150%;
- `PageUp` / `PageDown`: gęstość paneli od 80% do 125%;
- `F11`: przełącznik pełnego ekranu i okna.

## Granica prototypu

Przepływ Windows jest funkcjonalnym demo UI. Produkcyjny vertical slice nadal wymaga scen `Boot`/`Lobby`, prawdziwej synchronizacji z `SessionNetworkClient`, obsługi akcji incydentu oraz wejścia dotykowego Android/iOS.

## Walidacyjny pakiet Windows

CI publikuje dla `win-x64` self-contained output .NET i pakuje go jako unsigned ZIP `Alarm112.Windows-win-x64-self-contained-validation.zip` z SHA-256 sidecarem. Pakiet nie wymaga osobno zainstalowanego .NET Desktop Runtime, ale nadal jest artefaktem walidacyjnym: nie ma podpisu wydawcy, instalatora, kanału aktualizacji ani testu instalacji na czystym systemie. Nie należy dystrybuować go użytkownikom jako zatwierdzonego release.

Aktualne widoki referencyjne: `docs/implementation/screenshots/windows-home.png`, `docs/implementation/screenshots/windows-active-shift.png` oraz `docs/implementation/screenshots/windows-dashboard-settings.png`.
