# 55 - Audio alarmow SLA spiety z feedem zdarzen dyzuru (autorytet prezentacji pozostaje w feedzie)

> Status: ZREALIZOWANE w v62 (klient: wpis feedu -> alarm audio + sciana glosowa SFX). Autorytet naruszenia pozostaje w polityce serwera (v59/v60), autorytet prezentacji zdarzenia pozostaje w feedzie rundy (v60).

## Zrodla prawdy i stan startu
- `docs/audio/02_SFX_EVENT_MATRIX.md` - dwie grupy sygnalow: Krytyczne (nowy incydent czerwony, utrata roli gracza, przejecie przez bota, blackout, zdarzenie masowe) oraz Informacyjne (nowy sredni incydent, przyjazd jednostki, domknienie incydentu, wzrost obciazenia systemu). Dokument NIE mial wiersza o naruszeniu terminu SLA, wiec v62 uzupelnia macierz.
- `docs/audio/03_ADAPTIVE_MUSIC_AND_MIX_STATES.md` - priorytet miksu 1..5: alert krytyczny, dispatch confirm / reject, reconnect / bot takeover, tlo muzyczne, ambience. Dokument NIE podaje liczb polifonii, cooldownu ani zywotnosci glosow.
- `docs/audio/05_SHARED_ACTION_AUDIO_AND_ALERT_STACKS.md` - stack alertow (1 critical incident, 2 shared action timeout, 3 route blocked, 4 dispatch accepted, 5 generic info), zasada ze ACK nie zaguszcza alarmu oraz rozdzielenie request / resolve success / resolve fail.
- `docs/audio/28_LIVE_ROUTE_TIMER_CHAIN_ALERT_AUDIO.md` - kolejnosc eskalacji live route: chain escalation > blocked route > timer critical > objective update > ambient.
- `docs/audio/22_FULL_MISSION_RUNTIME_AUDIO_STACK.md` - ducking tla muzycznego podczas alertu krytycznego (-5 dB); realizacja w `client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs` od v57.
- `docs/implementation/52_INCIDENT_SLA_ON_WIRE.md` (v59) - drut `sla*` w `RoundStateDto`, badge HUD i wpis `incident-sla` na feedzie. `docs/implementation/53_SLA_BREACH_GRADING.md` (v60) - trwaly znak `IncidentDto.SlaBreachedAtUtc`, licznik `RoundStateDto.SlaBreaches`, kara punktowa i wpis `incident-sla-breach`. `docs/implementation/54_SLA_REPORT_LINES_CLIENT.md` (v61) - wiersze SLA w raporcie klienta.
- `docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md` i `docs/implementation/51_CITY_PRESSURE_RUNTIME_WIRE.md` - warstwa audio klienta byla podpieta do STANU rundy (cisnienie, muzyka adaptacyjna), ale nie do POJEDYNCZYCH zdarzen feedu.
- Luka startu v62: v59 / v60 / v61 domkneli SLA w HUDzie, feedzie i raporcie, ale naruszenie terminu nie mialo ZADNEGO sygnalu audio. Gracz mobilny patrzacy na liste zgloszen, a nie na badge cisnienia, nie slyszal ze przegral termin. To ostatni nieoslyszany stan orzekany przez autorytet gry.
- Druga luka startu: `AudioCoordinator.Trigger` gral kazdy cue bez limitu jednoczesnych glosow, wiec stack alertow z `docs/audio/05` mogl zagluszyc sam siebie, a priorytety miksu z `docs/audio/03` nie byly egzekwowane po stronie klienta.

## Przyjeta regula MVP (feed = autorytet prezentacji, audio = pochodna)
- Audio NIE skanuje stanu incydentow, NIE prowadzi wlasnego zegara SLA i NIE porownuje czasow. Reaguje wylacznie na wpis juz wypchniety do feedu rundy, wiec nie powstaje druga interpretacja momentu naruszenia: serwer orzeka, `RoundWireBridge` wypycha, router gra.
- Router jest funkcja czysta (bez `IAudioBridge`, bez Stride, bez zegara): ta sama para (refId, flaga krytycznosci) daje zawsze ten sam klucz SFX albo null. Sciezka jest testowalna bez silnika audio.
- Alarm audio NIE jest warunkiem gradacji i NIE zmienia wyniku. Jesli budzet odmawia glosu (`Allow` zwraca false), nie zostaje nic zgrane, a feed, HUD i ocena pozostaja nietkniete - uchybienie warstwy audio nie moze uszkodzic stanu gry.
- Jeden sluchacz w renderze Stride (`HandleSessionFeedEntry`), podpinany raz i odpinany w `UnloadContent`. Brak sluchacza = brak alarmu, ale feed i HUD dzialaja dalej.
- Wpis `incident-sla` (termin jeszcze dotrzymywany) i `incident-sla-breach` (termin minel) sa rozrozniowane po `RefId`, nie po tekscie komunikatu - teksty feedu zmieniaja sie przy tlumaczeniach, stabilny jest `RefId`.


## Przeplyw danych (sciezka alarmu, siedem kroki)
1. Serwer: `src/Alarm112.Application/Services/IncidentSlaPolicy.cs` podnosi pilnosc i znak `SlaBreachedAtUtc`, `RoundRuntimeService` wystawia `RoundStateDto.SlaBreaches` (v59/v60 bez zmian w v62).
2. Most klienta: `client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:188-241` porownuje licznik z poprzedniego snapphota i przy PRZYROCIE wypycha `_objectives.Push(FeedKind.TeamWarning, ..., ObjectivePriority.Critical, atUtc, "incident-sla-breach")` (`:238-240`). Ten sam blok obsluguje wpisy `incident-sla` (`:191-197`), `city-pressure` (`:206-212`) i `shared-actions` (`:221-228`).
3. Tracker: `client-stride/Alarm112.Game/Scripts/Session/ObjectiveTracker.cs:179` `Push(...)` doklada `EventFeedEntry` do feedu i wywoluje `OnFeedEntry` (`:107`, wywolania `:189` i `:197`). Ten sam tracker jest wspoldzielony z HUDem (`client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:103`: `new RoundWireBridge(_round, _objectives)`), wiec audio i HUD czytaja identyczne zdarzenie.
4. Sluchacz: `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:638-639` w `BindSessionRound()` podpinaje `HandleSessionFeedEntry` pod `session.Objectives.OnFeedEntry` i ustawia flage `_feedAudioBound` (`:45`); `UnloadContent()` (`:178-181`) jodpinaje wylacnie gdy podpienie bylo wykonane.
5. Router: `client-stride/Alarm112.Game/Scripts/Audio/FeedAudioRouter.cs:31` `ResolveSfxKey(entry.RefId, entry.Priority == ObjectivePriority.Critical)` (`StrideHudRenderSystem.cs:649-661`) zwraca klucz SFX albo null dla zdarzen bez sygnalu.
6. Koordynator: `client-stride/Alarm112.Game/Scripts/Audio/AudioCoordinator.cs:51` `Trigger(key)` rozwiazuje cue w `SfxCueTable`, potem `:59` `_budget.Allow(cue, _clockMs)`; odmowa = `false` bez grania, zgoda = `:64` `_bridge.PlaySfx(cue)`. Zegar pcha `Advance(elapsedMs)` (`:42`), wywluwany z rendera (`StrideHudRenderSystem.cs:170`).
7. Mostek Stride: `client-stride/Alarm112.Windows/StrideAudioBridge.cs` przecla zlecenie do silnika Stride; `AudioMixController` (v57) robi ducking tla dla cue z priorytetem <= `MixPriority.Reconnect`, wiec alarm SLA (priorytet 1) realnie scisza tlo muzyczne.

## Mapaowanie refId feedu -> SFX (decyzja produktowa)
| refId wpisu feedu | priorytet wpisu | klucz SFX | intencja |
| --- | --- | --- | --- |
| `incident-sla-breach` | Critical | `incident.sla.breach` | termin najpilniejszego zgloszenia minel - alarm krytyczny plus wibracja |
| `incident-sla` | Critical | `incident.sla.deadline_missed` | podniesiona pilnosc przy dotrzymywanym jeszcze terminie - mocny, ale nie przegrywajacy alarm |
| `incident-sla` | ponizej Critical | `incident.sla.recovered` | powrot w termin / spadna pilnosc - miekki sygna informacyjny |
| `city-pressure` | Critical | `system.load.rise` | przegiecie cisnienia miasta (v58), bez zmiany w v62 |
| `city-pressure` | ponizej Critical | brak | cisnienie rosnace stopniowo pokazuje badge HUD, nie kazdy przelicznik ma byc slyszalny |
| `shared-actions` | Critical | `shared.action.request` | wezwanie wspolnej akcji wymagajace ACK (stack 2 z `docs/audio/05`) |
| `shared-actions` | ponizej Critical | brak | potwierdzenie / resolve nie generuje osobnego alarmu w MVP |
| brak `RefId` lub refId obcy | dowolny | brak | router nie zgaduje po tekscie komunikatu |

- Warunkiem alarmu krytycznego jest `isCritical`, czyli `entry.Priority == ObjectivePriority.Critical` (`client-stride/Alarm112.Game/Scripts/Session/ObjectiveTracker.cs:20`, `ObjectivePriority { Low, Medium, High, Critical }`).
- Para `incident-sla` + Critical daje `incident.sla.deadline_missed`, a `incident-sla-breach` + Critical daje `incident.sla.breach`; oba maja `Vibrate: true`, zeby przy wyciszonym dzwieku grac i tak poczul przegrany termin (wibracja jest juz w `docs/audio/02` dla nowego incydentu czerwonego).

## Sciana glosowa SFX (nowy `SfxVoiceBudget`)
- Parametry domyslne (`client-stride/Alarm112.Game/Scripts/Audio/SfxVoiceBudget.cs:18,21,24,27`): `DefaultMaxConcurrentVoices` 6, `DefaultVoiceLifetimeMs` 700, `DefaultSameCueCooldownMs` 900, `MaxConcurrentVoicesCeiling` 16.
- LICZBY NIE POCHODZA Z DOKUMENTOW: `docs/audio/03` i `docs/audio/05` podaja priorytety i stack, ale nie podaja polifonii ani czasow. Wartosci sa wiec decyzja MVP wpisana w tym dokumencie jako jedyne zrodlo prawdy dla tych trzech knobow; zmiana ma byc single-source (stale + testy).
- `Allow(AudioCue cue, double nowMs)` (`:56`): cue null lub `AudioKind.MusicLoop` przechodzi bez bramki (muzyka nie wyczerpuje puli SFX); ten sam cue w oknie cooldownu (`:60-69`) jest odrzucany; pelna pula (`:71`) odrzuca nowy dzwiek, jesli `TryPreemptWeakest` (`:112`) nie znajdzie slabszego glosu do zastapienia.
- Preempcja dziala w jedna strone: zwalniany jest aktywny cue o najwyzszej wartosci numerycznej `MixPriority` (czyli najslabszy w miksie, `Ambience`), i to wylacznie gdy nowy cue ma bezwzglednie wyzszy priorytet. Alarm krytyczny moze wyciac ambience, ambience nie wytnie alarmu - to egzekucja tabeli z `docs/audio/03` po stronie klienta.
- Liczniki `ActiveVoiceCount`, `DroppedVoiceCount`, `PreemptedVoiceCount` sa widoczne przez `AudioCoordinator.VoiceBudget` i `AudioCoordinator.DroppedCueCount` (`AudioCoordinator.cs:23,28`) - to hook pod telemetrie i panel mute / master gain (follow-up z v57).
- Sanityzacja w konstruktorze: 0 -> 1 glos, powyzej 16 -> 16, wartosci ujemne cooldownu i zywotnosci -> 0. Zly knob liveops nie moze wylaczyc alarmow ani zatrzymac puli.
- Zegar budzetu jest wstrzykiwany (parametr `nowMs`), a nie brany z `DateTime.Now`, dzieki czemu testy sa deterministyczne i nie potrzebuja sleepow.

## Nowe klucze SFX i cue id (`SfxCueTable`)
- `client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs:40-43` - stale `SlaDeadlineMissed` = `incident.sla.deadline_missed`, `SlaBreach` = `incident.sla.breach`, `SlaRecovered` = `incident.sla.recovered`, `SharedActionRequest` = `shared.action.request`.
- `client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs:59-62` - wpisy tabeli: `sfx_sla_deadline_missed` i `sfx_sla_breach` jako `AudioKind.Alert` + `MixPriority.CriticalAlert` + `Vibrate: true`; `sfx_sla_recovered` jako `AudioKind.Sfx` + `MixPriority.DispatchConfirm`; `sfx_shared_action_request` jako `AudioKind.Alert` + `MixPriority.DispatchConfirm` (wezwanie wspolnej akcji jest alertem widocznym, ale NIGDY nie zaguszcza alarmu krytycznego - `docs/audio/05`).
- `AudioAssetManifest.BuildSfxIds()` iteruje `SfxCueTable.KnownKeys`, wiec cztery nowe cue id wchodza do manifestu i do `MissingCueIds(...)` - brak assetow `Assets/Audio/sfx_sla_*.wav` jest widoczny jako luka assetowa, nie jako cichy blad runtime.

## Testy (baza po v62: Alarm112.Api.Tests 451/451, Alarm112.Game.UI.Tests 265/265)
- NOWY `tests/Alarm112.Game.UI.Tests/SlaAlertAudioTests.cs` - 22 fakty w siedmiu grupach: router (5: `Router_*`), tabela cue (3: `SlaAlarms_AreCriticalAlerts_WithVibration`, `SlaRecovered_IsASoftConfirm_NotAnAlarm`, `SharedActionRequest_SitsInStackSlotTwo_BelowCriticalIncident`), sciezka end-to-end feedu do alarmu (4: `Feed_SlaDeadlineCrossing_...`, `Feed_SlaBreachCounter_...OncePerBreach`, `Feed_SlaBackOnTrack_...`, `Feed_QuietRound_ProducesNoSfx`), budzet polifonii (7), sanityzacja knobow budzetu (1), licznik odrzucec koordynatora (1) oraz manifest assetow (1). Suma 5+3+4+7+1+1+1 = 22.
- Sciezka end-to-end przechodzi przez prawdziwy `ObjectiveTracker` i `RoundWireBridge`: snapshot z podniesionym `SlaBreaches` wypycha wpis `incident-sla-breach`, a `AudioStub.Requests` (`client-stride/Alarm112.Game/Scripts/Audio/AudioBridge.cs:27`) przyjmuje `AudioRequest(AudioOperation.Sfx, cue)` dla `sfx_sla_breach`. Bez zmian w kodzie produkcyjnym test nie przejdzie, czyli spinanie jest realnie sprawdzone.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` - dwa nowe wpisy `Compile` dla `FeedAudioRouter.cs` i `SfxVoiceBudget.cs` (projekt testowy dolacza pliki klienta jawnie).
- `AudioRoutingTests.cs` bez zmian; backend nie byl ruszany, dlatego Api.Tests utrzymuja 451/451 z v60.

## Swiadome uproszczenia i follow-upy
- Brak assetow `client-stride/Alarm112.Windows/Assets/Audio/sfx_sla_deadline_missed.*`, `sfx_sla_breach.*`, `sfx_sla_recovered.*`, `sfx_shared_action_request.*` - mostek Stride probuje grac i cicho pomija brak pliku (stan assetowy z `docs/implementation/50`). To zaleglosc assetowa, nie logiczna; manifest ja pokazuje.
- Liczby sciany glosowej (6 glosow / 700 ms / 900 ms) nie sa z dokumentow - `docs/audio/03` i `docs/audio/05` nie podaja polifonii. Ten dokument jest ich jedynym zrodlem prawdy; jezeli liveops bedzie ich potrzebowal w content bundle, nastepny krok wyciaga je do `data/config` wzorem `data/config/round_grading.json` z v61.
- Alarmu zwiekszonego cisnienia miasta nie ma jako alert krytyczny: `SystemLoadRise` ma `MixPriority.Ambience` zgodnie z sekcja Informacyjne w `docs/audio/02`. Router gra go tylko gdy wpis feedu jest Critical. To swiadoma decyzja: cisnienie to trend, nie zdarzenie wymagajace akceptowania. Jezeli playtest pokaze ze gracze nie patrza na badge, podniesienie priorytetu to zmiana jednej linii w `SfxCueTable`.
- Router nie rozroznia rol (operator / dispatch / jednostka). Podzial sygnalow per role opisuje `docs/audio/04_ROLE_FOCUSED_AUDIO_PRIORITIES.md` - to nastepna zaleglosc warstwy audio, wymaga filtrowania po roli sluchacza w `HandleSessionFeedEntry` i osobnych progach.
- Nastepne zaleglosci warstwy runtime / UI: `PlayableRuntimeMapDto` w kliencie, scalenie `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:211` (`SetCityPressure`) ze sciezka badge HUD, progi bandu cisnienia z content bundle (`data/content/city-pressure-runtime.v1.json`) zamiast stalych `src/Alarm112.Application/Services/CityPressurePolicy.cs:48-50`, polyphony SFX + panel mute / master gain, VFX (plan G2-G4 / M2-M4), ranking i sezony (decyzja produktowa, `docs/implementation/steps/PHASE_20.md` punkt 984).
- Zadne wdrozenie na `gbcom2` (katalog docelowy nie jest repozytorem Git) - blokery zewnetrzne bez zmian.