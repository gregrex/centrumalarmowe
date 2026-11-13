# 68. QuickPlay jako ekran wyboru roli i bot-fill preview (v93, K2: wybór roli + quick play)

> Autorytet skladu-role dyzuru niesie serwer: `src/Alarm112.Application/Factories/VerticalSliceFactory.cs:105-113`
> (`NormalizeRole`, case-sensitive; solo = gracz jako CallOperator plus trzy boty AI). Klient Stride tylko
> projektuje ekran wyboru roli i podglad obsady; nie przejmuje roli serwera ani nie tworzy wlasnego kanonu roli
> (kanon trzyma `client-stride/Alarm112.Game/Scripts/UI/RoleConstants.cs`, zgodny z serwerem). Zamyka to
> wiersze `docs/REQUIREMENTS_COVERAGE_MATRIX.md:117` (wybór roli) i `:127` (quick play), wczesniej `PARTIAL`.

## Podzial prawdy
- Kanon rol to serwer (`VerticalSliceFactory.NormalizeRole`) i jego klientskie lustro `RoleConstants.cs`
  (`RoleType.All`, `TryNormalizeRole`, `BotProfileFor`). Klient nie wymysla nowej roli ani nowej obsady.
- Tytuly paneli/rol pochodza z `client-stride/Alarm112.Game/Scripts/UI/RoleHudLayout.cs` (`For(role).Title`),
  wiec ten sam source prawdy co role-based HUD z v92.
- Prezentacja ekranu QuickPlay (karty, etykiety stanu, podsumowanie obsady) to model engine-free
  `client-stride/Alarm112.Game/Scripts/UI/RoleSelectionPreview.cs`; geometria i wejscia to
  `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs`; render i hit-mapa to
  `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`. `src/**` w tej turze nietkniete.

## Ekran QuickPlay jako wybor roli
- `MenuFlowState.QuickPlay` nie jest juz szkieletem z samym komunikatem statusu. `StartQuickPlay()`
  (`client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs:174`) wywoluje `InitializeSlots(coop:false)`
  (`:178`) i ustawia `StatusMessage = "SZYBKI DYŻUR — wybierz rolę."` (`:179`), czyli tworzy lokalny snapshot
  slotow (solo: CallOperator jako `PlayerAssigned`, pozostale role jako `BotAssigned`).
- `MoveSelection(delta)` (`client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs:244`) traktuje
  `QuickPlay` jak `RoleSelection`: `State is MenuFlowState.RoleSelection or MenuFlowState.QuickPlay` (`:249`)
  przesuwa fokus po karcie roli zamiast po widgetach home.
- Wejscie na QuickPlay jest z home (`:223`), z klawisza/menu (`:388`, `:436`) - wszedy tam, gdzie wczesniej
  odpalal sie szybki dyzur.

## Model prezentacji (engine-free)
- `RoleCardPreview` (`client-stride/Alarm112.Game/Scripts/UI/RoleSelectionPreview.cs:21`) to record:
  `Role`, `Title`, `StateLabel` (`:24`), `Occupant`, `BotPreview`, `Selected`. Jeden model kart = jeden source
  projekcji, dzieki czemu render i podsumowanie obsady nie licza stanu osobno.
- `StateLabel(SlotState)` (`:37`) mapuje stan slotu na polska etykieta: open->WOLNA, reserved->REZERWACJA,
  locked_by_mode->ZABLOKOWANA, bot_assigned->BOT AI, player_assigned->GRACZ, reconnect_pending->RECONNECT,
  pozostale->NEDOSTEPNA. To lustro stanow z `docs/ui/30_ROLE_SELECTION_BOT_FILL_PREVIEW.md` (Stany slotow).
- `Build(slots, selectedRole)` (`:49`) przeklada `IReadOnlyList<RoleSlot>` (snapshot `MenuFlowController`) na
  karty: `Title` przez `RoleHudLayout.For(role).Title`, `StateLabel` przez `StateLabel(slot.State)`,
  `BotPreview` dla `BotAssigned` jako profil bota ze slotu, `Selected` gdy `slot.RoleType == selectedRole`
  (`:61-64`). Cap = `RoleType.All.Count`, wiec nigdy wiecej kart niz rol.
- `RosterSummary` ma dwa przeciazenia: dla `IReadOnlyList<RoleSlot>` (`:71`) i dla
  `IReadOnlyList<RoleCardPreview>` (`:79`). Oba zwracaja `GRACZE n / BOTY m`, liczac po etykiecie stanu
  (gracz = `StateLabel(PlayerAssigned)`, bot = `StateLabel(BotAssigned)`). Przeciazenie dla kart liczy z
  gotowego podgladu, wiec podsumowanie nigdy nie rozmija sie z widocznymi kartami.
- `PreviewSolo(selectedRole)` (`:93`) to deterministyczny podglad solo (serwerowy sklad: jeden gracz + trzy
  boty): CallOperator jako `GRACZ`/`GRACZ LOKALNY`, pozostale role jako `BOT` z profilem z
  `RoleType.BotProfileFor(role)` (`:103-105`). Gdy brak `selectedRole`, domyslnie zaznaczony jest
  CallOperator, wiec zawsze jedna karta ma `Selected = true`.

## Render i wejscia (hit-mapa)
- `StrideHudRenderSystem.Draw` dostal `case MenuFlowState.QuickPlay:` (`:434`) wywolujacy
  `DrawQuickPlayRoleSelection()` (`:435`, definicja `:1329`). Render czyta `RoleSelectionPreview.PreviewSolo`
  / `Build`, rysuje cztery karty w rzedzie i akcent stanu karty przez `RoleCardAccent(card.StateLabel)`
  (`:1357`, helper `:1370`). Kolory akcentu roznia GRACZ / BOT AI / WOLNA / REZERWACJA, bez gate paneli.
- `RebuildHitMap` dostal `case MenuFlowState.QuickPlay:` (`:1578`) dodajacy karte CTA
  `UiScreenLayout.QuickPlayStartCard()` plus cztery `UiScreenLayout.RoleChip(index, RoleType.All[index])`.
  CTA START DYZURU to `UiAction.Advance` (`client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs:65`,
  stale `QuickPlayStartY = 1380f` `:63`, `QuickPlayStartHeight = 120f` `:64`), a chipy roli to
  `RoleChip(index, roleType)` (`:96`) - te same co na ekranie `RoleSelection`.
- Dyspozytor wejsci mapuje `UiAction.PickRole` (`client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:1433`)
  na `_flow.PickRole(payload)` (`:1436`). Tap na chipie = lokalna zmiana obsady gracza + bot-fill, a NIE
  fałszywe przejecie roli serwera (autorytet `VerticalSliceFactory` pozostaje nietkniety).
- Geometria jest w przestrzeni design 1080x1800 (`ViewportScaleModel.DesignWidth`); chipy licza szerokosc przez
  `RoleChipWidth()` = `(1080 - (4+1)*24)/4 = 240` (`:90-94`), wysokosc `84` (`:16`).

## Zgodnosc z docs/ui/30 i pola MVP jako punkt integracji
- Z `docs/ui/30` zrealizowane: role (4), stany slotow (`StateLabel`), kto zajmuje slot (`Occupant`), jaki bot
  przejmie role (`BotPreview` z `BotProfileFor`), nazwa roli (`Title`), przewidywany sklad druzyny
  (`RosterSummary` -> `GRACZE n / BOTY m`).
- MVP jako swiadomy stub (punkt integracji): `krótki opis`, `poziom trudności`, `recommended tag`,
  `bonus i ryzyka` dla roli oraz `styl zachowania`, `expected communication frequency`, `weak spots AI` z
  panelu bot-fill nie sa renderowane, bo NIE MA na nie zrodla w configu:
  `data/config/bot_profiles.json` (id/style/cooldownMs/riskTolerance), `data/config/ai_bots.json`
  (id/level/riskTolerance/explainActions) i `data/config/hud_layouts.json` (role->panele) nie niosa tych pol.
- Gdy pojawi sie config, rozszerzenie idzie jednym krokiem: dopelnic pola w `RoleCardPreview`, wypelnic je w
  `Build`/`PreviewSolo` z loadera, a render tylko rysuje - bez zmian autorytetu serwera ani hit-map.

## Straznicy i pomiar
- NOWE `tests/Alarm112.Game.UI.Tests/RoleSelectionPreviewTests.cs` (14 faktow): etykiety `StateLabel` dla
  kazdego `SlotState`, `Build` przenosi stan/selected z `Slots`, `RosterSummary` w obu przeciazeniach liczy
  GRACZE/BOTY, `PreviewSolo` = CallOperator/GRACZ + trzy boty z `BotProfileFor`, cap do `RoleType.All`.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` dolaczyl wpis `Compile` dla
  `client-stride/Alarm112.Game/Scripts/UI/RoleSelectionPreview.cs`.
- Pomiar: `dotnet test tests/Alarm112.Game.UI.Tests` = 679/679 (baza 665 + 14 faktow),
  `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow i 0 ostrzezen;
  `src` nietkniety, baza API 544/544 bez zmian.

## Ograniczenia MVP / punkty integracji
- Brak pol opis/trudnosc/recommended/bonus/ryzyka/styl/komunikacja/weak-spots (stub, oczekuje configu - patrz
  wyzej); brak karty roli po dotyku i bez testu na fizycznym urzadzeniu.
- QuickPlay nie jest osobnym kanonem roli - to projekcja `RoleSelection` na stan `QuickPlay` z lokalna obsada
  solo; autorytet przyznania roli i bota zawsze zostaje na serwerze.
