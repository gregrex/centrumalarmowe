# Incident Escalation And City Pressure Runtime

## Pressure inputs
- liczba aktywnych incydentów,
- blokady tras,
- zużycie jednostek,
- pogodowe utrudnienia,
- media tension,
- liczba objective at risk.

## Escalation chains
- medical -> traffic jam -> delayed fire -> media spike,
- stadium crowd -> police overload -> city pressure spike,
- blackout -> route failures -> cascading objectives.

## Zaimplementowana regula (v58)
- Autorytet: cisnienie liczy serwer w `CityPressurePolicy` (`src/Alarm112.Application/Services/CityPressurePolicy.cs`), klient tylko prezentuje (HUD + audio). Patrz `docs/implementation/51_CITY_PRESSURE_RUNTIME_WIRE.md`.
- Wagi wejsc z `data/config/city_pressure_rules.json`: perOpenIncident 6, perHighIncident 4, perCriticalIncident 9, noAvailableUnits 18, perUnavailableUnit 2, perCriticalAlert 5, perHighAlert 3, alertCap 12; kazda waga po sanalizacji miesci sie w 0-40 (fail-safe na domyslne).
- Modyfikatory scen z `data/content/city-pressure-runtime.v1.json`: traffic_heavy +8, weather_rain +4, media_spike +6, successful_dispatch -5.
- Bandy (ten sam content): stable 0-24, elevated 25-49, critical 50-79, collapse_risk 80-100. Prog bandu jest liczony jako „wartosc ponizej progu” (80 trafia do collapse_risk, nie do critical).
- Progi muzyki (20/45/70 w `AdaptiveMusicDirector`) to osobna oś prezentacji, nie ujednolicać ich z progami bandu.

## SLA incydentu (v59)
- Autorytet: SLA najpilniejszego otwartego zgloszenia liczy serwer w `IncidentSlaPolicy` (`src/Alarm112.Application/Services/IncidentSlaPolicy.cs`), klient tylko prezentuje (badge HUD + feed). Patrz `docs/implementation/52_INCIDENT_SLA_ON_WIRE.md`.
- Progi per severity z `data/config/incident_sla_rules.json`: critical 75 s, high 150 s, medium 240 s, low 300 s. Prog `low` jest fallbackiem dla severity poza slownikiem, zeby zla wartosc nie zerowala licznika.
- Pilnosc: najpierw severity (critical > high > medium > low), potem najstarszy `OpenedAtUtc`. Licznik idzie po jednym zgloszeniu, wiec operator widzi, co jest najgorzej opoznione.
- Otwarte zgloszenie = status inny niz `resolved` ani `failed` (ta sama definicja co przy cisnieniu miasta). Wiek = `now - OpenedAtUtc`, `remaining = prog - wiek`, po terminie gdy `remaining <= 0` (granica domknieta).
- Konsekwencja gameplayowa na dziś: przekroczenie SLA to sygnal (czerwony badge + wpis Critical na feedzie druzyny), nie kara punktowa. Kara i wplyw na ocene dyzuru wejdza razem z bilansem ocen (docs/data/02).
- Klient ma tylko rezerwe offline (`CriticalIncidentClock`): liczy czas od pierwszego zobaczenia criticala, a prog criticala przejmuje z drutu (`AdoptServerSla`).
