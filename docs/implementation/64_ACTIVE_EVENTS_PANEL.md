# 64. Panel aktywnych zdarzeń w kliencie Stride (v87, R2.12)

> Autorytet: `GET /api/v1/sessions/{id}` (`SessionSnapshotDto.Incidents`) i drut `round.state`
> z `IncidentSlaPolicy`. Klient tylko projektuje kolejność i licznik; nie tworzy i nie zamyka zdarzeń.

## Podział prawdy
- Serwer wyznacza zbiór otwartych zgłoszeń, pilność, strefę i trwały znak naruszenia SLA
  (`IncidentDto.SlaBreachedAtUtc`, docs/implementation/52 i 53).
- Klient układa rail (`client-stride/Alarm112.Game/Scripts/UI/ActiveEventsModel.cs:109
  ActiveEventsBoard`) i liczy lokalny licznik jako rezerwę między pullami.
- Render (`client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:623 DrawIncidentRail`) nie ma
  własnych progów ani własnej kolejności - bierze wiersze z modelu HUD.
- Świadomie NIE używamy `GET /sessions/{id}/active-incidents`: to demo-stub z
  `src/Alarm112.Application/Services/OperationsBoardService.cs:23-33`, inny stan niż snapshot sesji.

## Progi SLA na kliencie
- Defaulty lustrzane z `src/Alarm112.Application/Services/IncidentSlaPolicy.cs`:
  critical 75 s, high 150 s, medium 240 s, low 300 s (`ActiveEventsModel.cs:21`).
- Serwer nadpisuje wybrany prog drutem: `round.state` niesie `SlaSeverity` + `SlaSeconds`,
  a `GameSessionManager.cs:665` woła `AdoptFromWire`; wartość spóza zakresu jest odcinana
  przez `Sanitize` (15-1800 s), żeby zły liveops nie zepsuł HUD.
- Brak `OpenedAtUtc` w snapshotu = zgłoszenie nie jest „po terminie" - tak samo jak po stronie serwera.
- Trwałe naruszenie liczymy wyłącznie po znaku serwera; lokalny licznik jest tylko wskazówką gracza.

## Sortowanie i widoczność
- Kolejność identyczna z serwerem: rangę severity malejąco, potem `OpenedAtUtc ?? MaxValue`
  (najstarsze pierwsze), na koniec `IncidentId` porządkowo (`ActiveEventsModel.cs:141-145`).
- Zgłoszenie `resolved`/`failed` wychodzi z raila, bo serwer przestaje je liczyć (`ActiveEventsModel.cs:206-208`).
- Rail mieści `MaxRows = 3` wiersze (`ActiveEventsModel.cs:112`), a licznik `OpenCount` liczy wszystkie
  otwarte; nadwyżka wraca jako `n WIECEJ W KOLEJCE` w HUD (`ShiftHudModel.cs:189-190`).
- Limit wierszy w HUD to `ShiftHudModel.ActiveEventsRowLimit = 3` (`ShiftHudModel.cs:222`), więc
  projekcja przycina wiersze nawet gdyby model zwrócił ich więcej.

## Przepływ danych
1. Watek gry `Execute()` → `TickBotFills()` (`GameSessionManager.cs:604`) ciągnie snapshot sesji
   (`SessionNetworkClient.cs:289`) i po każdej odpowiedzi woła `ApplyActiveEvents` (`GameSessionManager.cs:609`).
2. `ApplyActiveEvents` (`GameSessionManager.cs:530`) podaje `snapshot.Incidents` do `ActiveEventsBoard.Apply`
   z bieżącym czasem `DateTimeOffset.UtcNow`; licznik chodzi między pullami 6 s (kadencja rosteru).
3. Watek renderu `SyncActiveEventsFromSession()` (`StrideHudRenderSystem.cs:661`) buduje
   `ShiftActiveEventsSnapshot` (`ShiftHudModel.cs:260`) i wstrzykuje go do HUD przez `SetActiveEvents`
   (`ShiftHudModel.cs:192`).
4. `DrawActiveShift` rysuje nagłówek `ActiveEventsSummaryText` (`StrideHudRenderSystem.cs:700`),
   rail (`:703`) i stopkę `ActiveEventsDetailText` (`:704`).
5. Reconnect: `JoinSessionAsync` czyści board (`GameSessionManager.cs:175`), więc stara sesja nie świeci w railu.

## Teksty HUD
- Nagłówek: `n AKTYWNE  n KRYT [ n PO TERMINIE]` (`ShiftHudModel.cs:186`).
- Wiersz: `PILNOSC  Tytuł  mm:ss [ PO TERMINIE]`, gdzie PILNOSC to KRYT/WYS/SR/NIS (`ActiveEventsModel.cs:81-93`).
- Drugi wiersz wiersza: `STREFA  SLA mm:ss` albo `STREFA  SLA PRZEKROCZONE` (`ActiveEventsModel.cs:93`).
- Stopka: `NARUSZENIA SLA: n [ n WIECEJ W KOLEJCE]` (`ShiftHudModel.cs:189`).
- Akcent wiersza: czerwony gdy po terminie, pomarańczowy dla krytycznego, niebieski dla high,
  cyjanowy dla reszty (`StrideHudRenderSystem.cs:631`).
- Serwer potwierdził ciszę (snapshot, zero otwartych) - rail pokazuje `BRAK OTWARTYCH ZGLOSZEN`
  (`StrideHudRenderSystem.cs:645-649`); brak snapshotu - stub `CZEKAM NA DANE SESJI` z etykietą `STUB`.

## Strażniki
- `tests/Alarm112.Game.UI.Tests/ActiveEventsModelTests.cs` - 20 faktów: defaulty progów, `Sanitize`,
  `SecondsFor`, `AdoptFromWire` (nadpisanie, odrzucenie wartości <= 0, clamp), sort severity + wiek + id,
  filtr `resolved`/`failed`, `null` incidents, cap wierszy kontra `OpenCount`, brak `OpenedAtUtc`,
  znak serwera, przekroczenie lokalne, przejęty prog, formaty `Label`/`DetailText`/`ClockText`,
  brak strefy, mapowanie etykiet, pusty tytuł, `SummaryText`, `Reset`.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` - 37 faktów (31 plus 6 z v87): `null` ukrywa rail,
  snapshot karmi podsumowanie, potwierdzona cisza = rail cichy, clampy liczników, przycięcie wierszy
  i licznik kolejki, wiersze trwają po projekcji (akcent renderu).
- Build `client-stride/Alarm112.Windows/Alarm112.Windows.csproj` jest strażnikiem kodu renderu i sieci:
  to on wyłapał martwe odwołania do starego pola `ActiveEventLabels`.

## Ograniczenia MVP (świadome)
- Brak karty zdarzenia i gestu dotyku wyboru zgłoszenia: rail jest informacyjny, decyzje nadal
  idą przez panele ról i `UiHitMap` pozostaje bez wejścia dla zdarzeń.
- Brak testu SignalR i pulla snapshotu na fizycznym urządzeniu; weryfikacja to build Stride i testy modeli.
- Brak lokalnego szerokiego okna historii zdarzeń: rail pokazuje 3 najważniejsze, reszta w liczniku.
- Progi per severity na kliencie istnieją tylko po to, żeby licznik tykał między pullami; raport ocenia
  serwer po `SlaBreachedAtUtc`.

