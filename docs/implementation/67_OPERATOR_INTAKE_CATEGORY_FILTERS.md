# 67. Slownik kategorii zgloszen i filtr kategorii panelu operatora (v90, R2.15)

> Autorytet: `src/Alarm112.Application/Services/IncidentCategoryPolicy.cs:154` (slownik, normalizacja,
> limit chipow) oraz `src/Alarm112.Application/Services/IncidentCategoryCatalog.cs:19 GetRulesAsync`
> (content bundle z fail-safe'em). Klient tylko projektuje chipy i filtr lokalnie; nie tworzy wlasnej
> kategorii ani nie zmienia kanonicznego klucza widocznego na serwerze.

## Podzial prawdy
- Slownik jest trescia (`data/config/incident_categories.json`, 82 linie, klucz glowny `categories` w linii 2),
  a reguly i normalizacja sa kodem po stronie serwera: `IncidentCategoryRules.Sanitize()`
  (`src/Alarm112.Application/Services/IncidentCategoryPolicy.cs:36`) oraz `Resolve` (`:97`).
- Serwer stempluje kategorie kanoniczna w trzech miejscach: projekcja karty w
  `src/Alarm112.Application/Services/OperationsBoardService.cs:120` (sciezka demo) i `:235` (sciezka sesji)
  oraz mutacja incydentu przy eskalacji w `src/Alarm112.Application/Services/SessionService.cs:375`.
- Klient (`client-stride/Alarm112.Game/Scripts/UI/OperatorIntakePanelModel.cs`) tylko odfiltrowuje rail i
  liczy podsumowanie; `SetCategoryFilter` (`:549`) przyjmuje wytacznie klucz zwrocony przez serwer, a klucz
  nieznany wraca do `ALL` (`:553-563`).
- Stary klient nie lamie sie: `CategoryOptions` w migawce jest opcjonalne
  (`src/Alarm112.Contracts/OperatorIntakeStateDto.cs:27`, domyslnie `null`), a `CategoryLabel` w karcie ma
  domyslna wartosc pusta (`:48`), wiec kontrakt z v89 pozostaje czytelny.

## Slownik contentu
- `data/config/incident_categories.json` ma osiem pozycji: `Medical`, `Fire`, `Police`, `Hazmat`, `Transit`,
  `WaterRescue`, `Crisis`, `Other`. Wiersz niesie pola `id`, `key`, `label`, `orderIndex`, `isDefault`,
  `scenario_override_allowed`, `notes`; tylko `Other` ma `isDefault: true`.
- Etykiety HUD sa bez diakrytykow (`MEDYCZNE`, `POZAR`, `POLICJA`, `CHEMICZNE`, `KOMUNIKACJA`, `WODNE`,
  `KRYZYSOWE`, `INNE`), bo rysuje je bufor tekstowy Stride w oknie pionowym.
- Limity regul: `MaxEntries = 8` (`src/Alarm112.Application/Services/IncidentCategoryPolicy.cs:29`),
  `MaxLabelLength = 14` (`:30`), `MaxFilterChips = 4` (`:31`). Klucz awaryjny to `FallbackKey = "Other"`
  (`:32`) z etykieta `FallbackLabel = "INNE"` (`:33`).

## Model regul (serwer)
- `Sanitize` (`:36`) odrzuca wpisy z pustym kluczem lub etykieta, przycina etykiety do 14 znakow (`:58-60`),
  deduplikuje po kluczu `OrdinalIgnoreCase` (`:52`), sortuje po `OrderIndex` a nastepnie po kluczu (`:71-73`),
  tnie do osmiu pozycji (`:74`) i domyka kolekcje jednym kluczem `Other` (`:80`, `:141`).
- `Resolve(string?)` (`:97`) rozpoznaje wartosc po kluczu (`:106-112`), po etykiecie (`:114-121`) i po formie
  zageszczonej (`Compact` `:147`, blok `:125-133`); brak trafienia daje wpis awaryjny `Other` / `INNE`
  (`:135-141`). Dzieki temu `medical`, `MEDYCZNE`, `water rescue` i `WaterRescue` trafia w ten sam klucz.
- Wartosci domyslne kodu: `IncidentCategoryPolicy.Default()` (`:157`) z osmioma wpisami (`:158-166`)
  z domknieciem `.Sanitize()` (`:167`); `FromRows` (`:170`) konwertuje wiersze z pliku i tez sanitizuje (`:183`).
- `OptionsFor` (`:190`) liczy kategorie po kartach (`:200-211` przez `Resolve`), zwraca tylko opcje z
  licznikiem wiekszym od zera i odcina nadwyzke do czterech chipow (`:216`). To serwer decyduje, ktore chipy sa
  widoczne, a `rules is null` daje slownik domyslny (`:194`).

## Catalog contentu i DI
- `src/Alarm112.Application/Services/IncidentCategoryCatalog.cs:9` czyta `incident_categories.json` przez
  `IContentBundleLoader` (`:31`), cacheuje wynik w `_resolvedRules` (`:12`, zapis `:40`) i przy uszkodzonym
  pliku (`IOException`, `InvalidOperationException`, `JsonException` w `:34`) wrocic do slownika domyslnego.
  Shape pliku to zagniezdzone `IncidentCategoriesFile` (`:44`).
- Interfejs: `src/Alarm112.Application/Interfaces/IIncidentCategoryCatalog.cs:8` z `GetRulesAsync` (`:10`).
  Rejestracja DI jako singleton w `src/Alarm112.Api/ServiceCollectionExtensions.cs:105`.

## Kontrakt DTO
- `src/Alarm112.Contracts/OperatorIntakeStateDto.cs:8` dostaje `CategoryOptions` (`:27`) jako
  `IReadOnlyList<OperatorIntakeCategoryOptionDto>?` z domyslna `null`.
- `OperatorIntakeCardDto` (`:30`) ma `Category` (`:33`) jako klucz kanoniczny po `Resolve` oraz nowa
  `CategoryLabel` (`:48`) z domyslna etykieta pusta dla starych klientow.
- `OperatorIntakeCategoryOptionDto(Key, Label, Count)` (`:54`) to gotowy chip filtra: klucz, etykieta, licznik.
- Trasy bez zmian: GET `src/Alarm112.Api/Endpoints/HudEndpoints.cs:96` i POST
  `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:152`; v90 nie dodaje nowego endpoindu.

## Serwer: projekcja i eskalacja
- Projekcja: `OperationsBoardService.cs:88` (demo) i `:217` (sesja) pobieraja reguly przez
  `ResolveCategoryRulesAsync` (`:271`); karta dostaje `entry = rules.Resolve(...)` (`:120-123`, `:235`) i
  zapisuje `Category: entry.Key` razem z `CategoryLabel: entry.Label` (`:235-245`); migawka niesie
  `CategoryOptions` (`:140` demo, `:263` sesja). Stub nieznanej sesji zwraca puste `CategoryOptions` (`:214`),
  czyli brak chipow, nie blad.
- Eskalacja: `SessionService.cs:343 ApplyEscalationAsync` pobiera reguly (`:348`) i normalizuje kategorie z
  payloadu (`:367-369`). Pusty lub calkowicie brakowy `category` nie rusza kategorii incydentu, a wartosc
  nieznana spada na `Other`. Mutacja to `i with { Status = "escalated", Category = category.Key }` (`:375`),
  czyli serwer nigdy nie zapisuje tekstu wpisanego przez klient.
- Payload akcji: `ActionPayload(..., string? Category = null)` (`:554`), wiec dawne requesty bez `category`
  pozostaja poprawne. Bez wstrzyknietego katalogu (`SessionService.cs:36`) serwer uzywa slownika domyslnego
  (`ResolveCategoryRulesAsync` `:471-474`).

## Klient: filtr kategorii (engine-free)
- Stan: `_allCards` (`OperatorIntakePanelModel.cs:84`) trzyma pelny rail przed filtrem, `_categoryOptions`
  (`:86`) niesie chipy, `_categoryFilterKey` (`:87`) przechowuje aktywny filtr, a `AllCategoriesKey = "ALL"`
  (`:71`) jest wartoscia bazowa.
- `Apply` (`:179`) zapisuje pelna liste (`:208`), buduje chipy (`RebuildCategoryOptions` `:580`) i dopiero
  potem filtruje (`ApplyCategoryFilter` `:566`). Sekundnik eskalacji jest seedowany z listy pelnej (`:219`), a
  lookup karty tez liczy sie na pelnej liscie (`:233`) - filtr nie kasuje licznika pozycji ukrytych.
- `RebuildCategoryOptions` (`:580-633`) odrzuca opcje z pusta etykieta, klucz `all`, licznik rowny zero oraz
  duplikaty, tnie do `MaxFilterChips = 4` (`:76`) i przycina etykiety do `MaxCategoryLabelLength = 14` (`:75`).
  Gdy serwer nie dal chipow, opcje sa derivowane z kart (`:603-624`), a filtr wskazujacy kategorie, ktora
  zniknela z kolejki, jest kasowany (`:630-633`).
- Wejscie: `CycleCategoryFilter` (`:536`) przechodzi `ALL`, pierwszy chip, nastepne, wroc do `ALL`;
  `SetCategoryFilter` (`:549`) ustawia konkretny klucz albo wraca do `ALL`. `MatchesFilter` (`:659-662`)
  porownuje klucz albo etykieta `OrdinalIgnoreCase`, dzieki czemu sciezka demo z etykieta zamiast klucza
  wciaz dziala.
- Teksty: `CategorySummaryText` (`:126`) daje `MEDYCZNE 2  POZAR 1`, `NoCardsForFilterText` (`:68`) rozdziela
  pusta kolejke od pustego filtra, a `SummaryText` (`:156`) dokleja `FILTR <ETYKIETA>`. `Reset` (`:438-441`)
  zeruje chipy i filtr razem z railem.

## HUD i wejscia
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:387 IntakeFilterText` (startowo
  `FILTR: WSZYSTKIE`), `IntakeCategorySummaryText` (`:389`) i `IntakeFilterActive` (`:391`); reset w
  `:442-444`, mapowanie migawki w `:477-479`, nowe opcjonalne parametry `ShiftIntakeSnapshot` (`:578-580`).
- Geometria: `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs:251 IntakeFilterHeight = 44f` oraz
  `IntakeFilterY()` (`:269`) rowne `IntakePanelTop() + 56f`, wiec pasek filtra wchodzi miedzy gorny pasek
  panelu a pierwszy slot karty bez kolizji; `IntakeFilterCard()` (`:304-305`) ma pelna szerokosc raila, id
  `intake-filter` i akcje `UiAction.IntakeCycleFilter` (`client-stride/Alarm112.Game/Scripts/UI/UiHitMap.cs:41`).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: klawisz `F` (`:252`) przelacza filtr,
  `SyncIntakeFromSession` (`:808`) niesie pola filtra w migawce (`:848-850`), `DrawIntakePanel` (`:972`) rysuje
  pasek filtra (`:994-999`) z aktywnym akcentem pomaranczowym i podsumowaniem kategorii, case
  `IntakeCycleFilter` (`:1432-1433`), a hit mapa palca dokleja `IntakeFilterCard()` (`:1485`).
- Kadencja pulla bez zmian (7,0 s, korekta 0,5 s po envelope `session.snapshot.delta`). Filtr jest lokalny,
  wiec nie generuje dodatkowego ruchu sieciowego.

## Straznicy
- NOWE `tests/Alarm112.Api.Tests/IncidentCategoryPolicyTests.cs` - 27 faktow (378 linii): limit osmiu
  pozycji, deduplikacja i sort, clamp etykiety, dokladnie jeden klucz domyslny, `Resolve` po kluczu,
  etykiecie i formie zageszczonej, wpadka na `Other`, liczniki, kolejnosc i cap czterech chipow w `OptionsFor`.
- NOWE `tests/Alarm112.Api.Tests/IncidentCategoryCatalogTests.cs` - 8 faktow (191 linii): slownik z pliku,
  cache jednego odczytu, fail-safe na uszkodzonym JSON i na brak pliku, zgodnosc `data/config` z limitami.
- `tests/Alarm112.Api.Tests/V26DispatchAndHubTests.cs` - 4 nowe fakty (razem 32, 571 linii): chipy sciezki
  demo mieszcza sie w limitach HUD, karty demo niosa kategorie slownikowa i jej etykieta, chipy sesji
  pochodza ze slownika, a nieznana sesja nie ma chipow.
- `tests/Alarm112.Api.Tests/SessionServiceTests.cs` - 3 nowe fakty (razem 29, 564 linie): znana kategoria z
  payloadu taguje incydent kluczem kanonicznym, nieznana kategoria spada na `Other`, brak `category` nie
  zmienia kategorii incydentu.
- `tests/Alarm112.Game.UI.Tests/OperatorIntakePanelModelTests.cs` - 56 faktow plus jeden `Theory` z osmioma
  wariantami `InlineData` (819 linii): chipy z migawki, derivacja chipow bez migawki, cap i odrzucenie
  pustych licznikow, cykl filtra, kasowanie filtra po zniknieciu kategorii, dopasowanie po kluczu i etykiecie,
  sekundnik oraz lookup liczone z pelnej listy, teksty `FILTR` i `BRAK ZGLOSZEN W KATEGORII`, reset.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` - 48 faktow (680 linii) z prezentacja tekstu filtra,
  podsumowania kategorii i flagi filtra. `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` - 21 faktow
  (343 linie), w tym `IntakeFilterY() == IntakePanelTop() + 56f` w `:295`, wiec pasek dokleja sie do raila
  bez kolizji i bez nowych gestow.

## Ograniczenia MVP
- Filtr jest lokalny i jednorazowy: jeden chip na raz, bez wyboru wielokrotnego i bez szukania tekstem.
  Wyszukiwarka oraz filtr wagi zgloszenia to przyszly zakres.
- Limit czterech chipow wynika z wysokosci pionowego raila; przy osmiu kategoriach w kolejce czesc licznikow
  nie jest widoczna, ale zgloszenia spoza chipow pozostaja widoczne pod filtrem `ALL`.
- `scenario_override_allowed` w pliku jest na tym etapie metadana contentu - nadpisanie slownika per scenariusz
  nie jest jeszcze polaczone z `src/Alarm112.Application/Services/RoundRuntimeService.cs`.
- Brak testu SignalR i filtrowania na fizycznym urzadzeniu - walidacja desktopowa (build Debug,
  646 testow UI, 586 testow API).