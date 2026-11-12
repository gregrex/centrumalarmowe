# CHANGELOG.md — Historia zmian

> Format: [Keep a Changelog](https://keepachangelog.com/en/1.0.0/)

---

## [v72] - 2026-11-12 - Domkniecie dryfu id mapy w contencie runtime (R2.1)

**Content i testy**
- `data/content/playable-runtime-map.v1.json` - przepisany na kanoniczne wezly `data/content/city-map.v1.json`: strefy `zone.central` (`district.center`, `critical`), `zone.residential.north` (`residential.cluster`, `medium`), `zone.industrial.east` (`industrial.site`, `high`); incydenty `inc.med.010` (`zone.central`, `critical`), `inc.fire.011` (`zone.industrial.east`, `high`), `inc.pol.012` (`zone.central`, `medium`). Regula: `zone.risk` = najwyzszy priorytet incydentu w strefie, brak incydentu daje `medium`; `zone.type` = `typeId` wezla mapy.
- `tests/Alarm112.Api.Tests/PlayableRuntimeMapContentTests.cs:1` - NOWY plik (127 linii, 3 fakty): `RuntimeMapContent_EveryZoneResolvesInCityMapGeometry` (kazda strefa istnieje w geometrii i bierze typ z `typeId`), `RuntimeMapContent_MirrorsRuntimeDemoPayload` (plik = lustro `/api/playable-runtime-map/demo`: `zoneId` = `nodeId`, `type` = `incidentTypeId`, `priority` = `severity`, ta sama misja i `currentZoneId`), `RuntimeMapContent_ZoneRiskMatchesHighestIncidentPriorityInZone`.
- Helpery testu: `ParseContent`, `FindSolutionRoot` (marsz w gore do `Alarm112.sln`) i tabela `PriorityRank` (`low`, `medium`, `high`, `critical`).
- Weryfikacja: filtr `PlayableRuntimeMapContent` 3/3, `dotnet test tests/Alarm112.Api.Tests -c Release` 463/463 (baza 460), `dotnet build Alarm112.sln -c Release` 0 bledow / 0 ostrzezen. Testy klienta nietkniete (378/378) - plik contentu nie jest tam czytany.

**Uwagi**
- Sprostowanie wczesniejszego zalozenia o kaskadzie contentu: `tools/content-verify.sh` sprawdza istnienie plikow i `json.loads`, a duplikaty id weryfikuje tylko dla `reference-data.*`; `tools/smoke-v15.sh:19` i `tools/smoke-v15.ps1:10` robia tylko `require_file`. Zmiana id wewnatrz pliku nie psuje zadnego narzedzia, wiec wczesniejsza obawa byla nieaktualna.
- Zaden plik w `data/art`, `data/ui`, `data/audio` i `data/reference` nie uzywal `zone.center`, `zone.mall`, `zone.west_bridge` ani `mall_block` (grep = 0 trafien).
- Fixtury prompt-packow ze starymi id pozostaja swiadomie nietkniete: `data/content/route-overlay.v1.json`, `data/content/unit-cooldowns.v1.json`, `data/content/full-mission-runtime.v1.json`. Nie sa czytane przez API - `/api/sessions/{id}/active-incidents` i `/api/sessions/{id}/route-overlay` buduja payload ze storeu sesji (`src/Alarm112.Api/Endpoints/SessionEndpoints.cs:231,285`).
- Hotspoty misji 01.04 w `data/content/mission-briefing.v1.json`, `data/content/full-mission-runtime.v1.json` i `data/content/mission-script.01.full.json:26` (`west_bridge`, `mall_block`, `hospital_corridor`, `stadium_perimeter`) to rejestr narracyjny level designu, nie geometria miasta. Decyzja: nie mapowac na `city-map.v1.json`; zasada zapisana w `docs/data/01_ENUMS_KEYS_AND_IDS.md`.
- `src/Alarm112.Application/Services/ContentValidationService.cs:1-74` nadal tylko sprawdza istnienie i parsuje JSON. Brame referencji do geometrii miasta dodamy w R2.2 razem z edytorem i publikacja contentu.
- Push NIE wykonany (origin/master nie ruszony). Nastepny krok: R2.2 event catalog lifecycle w AdminWeb (Draft -> Validation -> Playtest -> Approved -> Released -> Archived).

---

## [v71] - 2026-11-12 - Paczka exact-SHA i gotowosc wdrozenia (R3, bez zapisu na gbcom2)

**Paczka deploy**
- `artifacts/ci/deploy/centrum-alarmowe-e732eae00923.tar.gz` - 23 799 710 B, sidecar `.sha256` z SHA-256 `249c5a90706518bb8955c2f127b656c25d6f185b3fac7e8d70e349a59f0abb47`; `artifacts/ci/deploy/archive-entries.txt` = 2256 wpisow.
- `artifacts/ci/release-manifest.json:3` - `sourceRevision = e732eae00923e53d05d8e94c1542370088aced11`, `worktreeClean: true`, `releaseStatus: "HOLD"`.
- Budowa: `& 'C:\Program Files\Git\bin\bash.exe' tools/create-deployment-package.sh` -> `centrum-alarmowe-e732eae00923.tar.gz: OK`. Rozmiar 23,8 MB wobec ~12 MB starszych paczek to efekt wzrostu repo (2112 blobow / 28 663 936 B z `git ls-tree -r -l HEAD`: `Assets/Generated`, `docs/implementation/screenshots`, `assets/art/generated`), nie wada archiwum.
- Paczka jest zbudowana przed commitem v71, a commit v71 zmienia tylko `docs/`; obraz serwerowy Docker buduje z `src/`, dlatego przebudowa paczki nie jest potrzebna.

**Diagnoza produkcji (potwierdzona odczytem, bez zapisu)**
- Adres produkcyjny: `https://centrumalarmowe.gbcom.pl` (`gbcom2.pl` nie resolwuje DNS).
- `/health` = 200 `{"ok":true,"service":"Alarm112.AdminWeb","version":"v26"}`; `/game/` = 200, 370 B HTML, ekran wisi na `LADOWANIE STANOWISKA`.
- `GET /game/_framework/dotnet.js` = 200 i 50 511 B, a w tresci wskazuje `icudt_CJK.tjcz0u77k5.dat`, `icudt_EFIGS.tptq2av103.dat`, `icudt_no_CJK.lfu7j35m59.dat`; te ostatnie plus `icudt_CJK` i `icudt_EFIGS` ida z `404`.
- Wniosek: hashowane nazwy w `dotnet.js` sie zgadzaja, w obrazie v26 brakuje plikow ICU. `404 /game/_framework/blazor.boot.json` jest normalne dla .NET 10 i nie jest liczone jako blad.
- Lokalny bundle ma te pliki: `artifacts/bin/Alarm112.AdminWeb/Release/net10.0/wwwroot/game/_framework/icudt_CJK.tjcz0u77k5.dat` 956 416 B, `icudt_EFIGS.tptq2av103.dat` 550 832 B, `icudt_no_CJK.lfu7j35m59.dat` 1 107 168 B (`.gz`: 359 741 / 220 093 / 347 783 B).

**Weryfikacja lokalna**
- API `tests/api/` 82/82 przez `node .\node_modules\@playwright\test\cli.js test tests/api/ --reporter=line`; AdminWeb `tests/admin/` 52/57 w pierwszym przebiegu i 5/5 w drugim (3,8 s) - piec failow to wyczerpanie limitu `admin-login` 30/min (`src/Alarm112.AdminWeb/Program.cs:116-125`), nie regresja; lacznie 57/57 osiagalne, w tym boot `/game/` w 390x844 (`tests/e2e/tests/admin/admin-panel.spec.ts:301`) i regresja CSP.
- Kontekst E2E laduje `.env` z glownego katalogu (`tests/e2e/playwright.config.ts:6`): `ADMIN_USERNAME`, `ADMIN_PASSWORD`, `ADMIN_PORT=5081`, `API_BASE_URL`. Start AdminWeb bez tych zmiennych (serwer z `ci-admin`) dal 30 failow `Nieprawidlowa nazwa uzytkownika lub haslo` - lokalny AdminWeb musi miec kredencjaly zgodne z `.env`.
- Strazniki: `tools/test-deployment-package.sh` OK, `tools/test-deploy-update.sh` 6 PASS, `tools/test-backup-verifier.sh` 7 PASS plus `SKIP` dla bitow POSIX (do potwierdzenia na Linuksie).
- Serwisy lokalne (porty 5080 i 5081) po testach zatrzymane; `dotnet build Alarm112.sln -c Release` pozostaje 0 bledow / 0 ostrzezen.

**Dokumentacja i uwagi**
- `docs/deployment/STATUS.md:145` - sekcja `Recheck produkcji i gotowa paczka exact-SHA` plus runbook `Operacje do zatwierdzenia` (backup, scp, `sha256sum -c`, `deploy/ovh/deploy-update.sh`, smoke 390x844, `rollback.sh`).
- Zaden zapis na `gbcom2` nie zostal wykonany; R3 czeka na zgode uzytkownika. Push NIE wykonany. Nastepny krok: zgoda na wdrozenie albo R2 (CMS i liveops).
## [v70] - 2026-11-12 - VFX profilowe i spojnosc scen (R1.6)

**Nowe pliki (content + cztery warstwy bez zaleznosci od silnika)**
- data/config/vfx-motion-profiles.v1.json - 28 profili ruchowych: 28 unikalnych id z prefiksem `vfx_`, kazde z `docsRef` (9x `docs/art/08`, 11x `docs/art/26`, 8x `docs/art/30`); 10 petli i 18 one-shot; warstwy 5 background / 5 map / 13 hud / 5 overlay. `budget`: maxConcurrentEffects 6, ceiling 16, sameEffectCooldownMs 480, effectLifetimeMs 900, reducedMotionAlphaScale 0.4; `tokenDurationsMs` fast 120 / base 220 / slow 380 = lustrzane odbicie `assets/ui/design-tokens.css`.
- client-stride/Alarm112.Game/Scripts/UI/VfxMotionProfile.cs:19,27,45,52 - cztery typy danych bez logiki (`VfxLayer`, `VfxMotionProfile`, `VfxMotionBudget`, `VfxMotionProfileSet`); `:74,82` `TryGet` i `MissingCueIds`; `:111` `Load`, `:119` marsz w gore od `AppContext.BaseDirectory` do `Alarm112.sln`, `:136` parser, `:174` `ParseLayer` (nieznana warstwa = `hud`, zero wyjatkow).
- client-stride/Alarm112.Game/Scripts/UI/VisualEffectModel.cs:62,101,133,150,182,216 - zegar i budzet bez silnika: `Trigger`, `EnsureAmbient`, `ReleaseAmbient`, `SetTransitionCue`, `Advance`, `Reset`; `:224` `HasRoom` (budzet twardy, bez preempcji), `:226` `RebuildSnapshot` (sort warstwa -> id, czyli stabilna kolejnosc renderu), `:261` `ProgressFor` (alfa = peak * sin(PI * progress), peak w polowie trwania), `:234,241` galaz `ReducedMotion`; `:17` `ActiveVfx` niesie `RendererOwnsMotion`.
- client-stride/Alarm112.Game/Scripts/UI/FeedVfxRouter.cs:17-20,27,50 - jeden wpis feedu -> jeden cue wizualny, tylko dla krawedzi `isCritical`: `vfx_global_alarm`, `vfx_alert_pulse`, `vfx_risk_zone_pulse`, `vfx_inbox_ping`; poza Critical zwraca null, a `sla recovery` ma dzwiek (v62) ale nie ma flasha.
- client-stride/Alarm112.Game/Scripts/UI/SceneContinuityRules.cs:17-26,32,45,62,70 - troje praw o spojnosc menu: `ContinuityCueId` dla szesciu udokumentowanych skokow (m.in. Briefing -> ActiveShift = `vfx_mission_entry_rise`, ActiveShift -> Report = `vfx_reward_shine`), `AmbientCueIdsFor` (ekrany z tym samym tlem miasta dostaja ten sam ambient; Report i stany niewymienione sa ciche), `TransitionCueIdFor` tylko dla `RouteToSessionWipe` i `QuickPlayFlash`.

**Zmieniono (klient Windows)**
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:59-63,204-209 - pola `_vfx`, `_lastVfxState`, `_mapRect`; w `Update` model lustruje `SceneRouter.ReducedMotion`, `SetTransitionCue` bierze cue tylko gdy router animuje, potem `SyncContinuityEffects()` i `_vfx.Advance(elapsed * 1000.0)`.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:745,757,774,777 - subskrypcja `OnFeedEntry`, handler `HandleSessionFeedEntry`, `FeedVfxRouter.ResolveVfxCueId` i `_vfx.Trigger`: reakcja wizualna idzie tym samym torem co audio z v62, ale liczy sie osobno.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:838-861 - `SyncContinuityEffects` przy zmianie stanu menu: `:845-847` zwalnia ambient poprzedniego stanu, `:850-853` odpala cue spojnosci, `:856-858` uruchamia ambient nowego stanu, `:861` zapamietuje stan. To spina `docs/art/41_MAIN_MENU_TO_MISSION_VISUAL_CONTINUITY.md` (przejscie menu -> dyzur nie zaczyna sie od zera).
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:329,625,870-899 - `DrawVisualEffects()` wywolane PRZED `DrawTransition()` (`:330`), wiec wipe zostaje na wierzchu; `:872` prostokat mapy tylko w `ActiveShift`, poza nim pas 30-70 % widoku (`:896`); `:875` pomija `RendererOwnsMotion` i `Alpha <= 0`; `:882-888` staly odcien warstwy; `:892` pelny ekran dla background/hud/overlay; `:625` `_mapRect` liczony przy rysowaniu mapy runtime.
- W renderze nie ma wlasnych czasow animacji ani progow reakcji: czasy, alfa, skale i offsety ida wylacznie z profilu. Pilnuja tego `VfxMotionProfileTests.Durations_ComeFromTheDesignTokenLadder` i `ConfigTokens_MirrorDesignTokensSoTheTwoFilesCannotDrift`.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:58-61 - cztery nowe pliki `Scripts/UI` wejsciem kompilacji testow; bez tego testy nie widza modelow.

**Testy**
- tests/Alarm112.Game.UI.Tests/VfxMotionProfileTests.cs:19,26,33,43,62,72,87,98,126,134,154,166,179 - 13 faktow o pliku contentu: konfiguracja znaleziona z bin folderu testow, unikalnosc id i prefiks `vfx_`, obecosc `docsRef`, invariant petla-vs-one-shot (28/28), drabinka czasow i jej lustro w `assets/ui/design-tokens.css`, slownik warstw i fallback na `hud`, brak pliku = zbior pusty, cue transitionowe niosa tylko tozsamosc, zakresy alfa/skal/offsetow, budzet wg zasady jednego punktu skupienia oraz to, ze kazdy cue routera i spojnosci ma swoj profil.
- tests/Alarm112.Game.UI.Tests/VisualEffectModelTests.cs:43,57,70,82,96,113,125,139,148,159,169,184,196,205,218,236,250,260,277,293,307,319,334,345 - 24 fakty o czasie i budzecie: peak w polowie trwania i wlasny czas zycia, fallback do lifetime budzetu, cooldown tego samego cue, twardy limit wspolbieznosci bez kradziezy slotu, petla = dokladnie jeden cykl, odmowa dla cue nalezacych do `SceneRouter`, `EnsureAmbient` idempotentny / owijany po `periodMs` / ulepszajacy pulse / odmawiajacy one-shotow, `ReleaseAmbient` zdejmujacy tylko ambienty, slot transitionowy trzymany i zwalniany, reduced motion, sort warstwa -> id, interpolacja skal i offsetow, brak cofania zegara, `Reset`, brak configu = brak efektow oraz realny config napedzajacy cue menu i alarmu.
- tests/Alarm112.Game.UI.Tests/FeedVfxRouterTests.cs:19,23,32,44,48,56,70 - 14 faktow: krawedzie krytyczne dostaja cue, niekrytyczne zostaja wizualnie ciche, `sla recovery` bez flasha (zakaz spamu alarmowego), nieznane i puste refId nic nie rysuja, determinizm bez duplikatow, kazdy wyprodukowany cue ma profil i jest najglosniejszy na swojej warstwie.
- tests/Alarm112.Game.UI.Tests/SceneContinuityRulesTests.cs:25,39,43,51,60,67,74,85,111,161,188 - 26 faktow: szesc udokumentowanych skokow ma cue, pozostale zostaja przy czystym przejsciu routera, QuickPlay to transition owned a nie continuity cue, ambience ekranowy i celowa cisza na Report, wspoldzielony ambient miedzy ekranami z tym samym tlem miasta, tylko dwa style trzymaja transition cue, `KnownCueIds` rowne temu co reguly moga wyprodukowac, kazdy cue ma ksztalt w profilu, kazdy stan menu przechodzi przez model, cala sciezka singleplayer odpala tylko udokumentowane cue.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` (ten projekt poza solution) = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 378/378 (301 + 77 nowych, w podziale 13 + 24 + 14 + 26); `dotnet test tests/Alarm112.Api.Tests -c Release --no-build` = 460/460 (bez zmian).
- `data/config/vfx-motion-profiles.v1.json` przejrzany przez `ConvertFrom-Json`: 28 id, 28 `docsRef`, 10 petli z `periodMs` i 18 one-shot bez periodu, 0 powtorzen id, warstwy 5 / 5 / 13 / 5.
- docs/implementation/56_VFX_AND_SCENE_CONTINUITY.md (71 linii) opisuje podzial trzech warstw, osmiokrokowa sciezke efektu, budzet oraz swiadome uproszczenia.
- push NIE wykonany (origin/master nie ruszony). Otwarte: 14 cue z pliku nie ma producenta w kodzie (`vfx_location_ping`, `vfx_route_line`, `vfx_siren_flare`, `vfx_dispatch_confirm`, `vfx_action_fail`, `vfx_link_failure`, `vfx_bot_takeover`, `vfx_menu_card_hover_pulse`, `vfx_reward_claim_burst`, `vfx_badge_spark`, `vfx_weather_glow`, `vfx_cloud_drift`, `vfx_rain_streak`, `vfx_profile_frame_shimmer`) - to punkty integracji; brak sprite''ow w `fx/`, wiec render rysuje prostokaty w odcieniu warstwy. Nastepny krok: R3 (gbcom2, wymaga zgody) albo R2 (CMS i liveops); M3 (pelny dyzur sieciowy) pozostaje otwarty.

---

## [v69] - 2026-11-12 - Assety audio: deterministyczne stuby WAV dla kazdego cue (R1.5)

**Nowe pliki (narzedzie + assety)**
- tools/generate-audio-stubs.ps1:24-28 - `-Verify` (audyt katalogu, `exit 1` przy luce `:194`) i `-Force` (nadpisanie); `SourceRoot` liczony od `tools/`, wiec generator dziala z kazdego CWD.
- tools/generate-audio-stubs.ps1:42-64 - ids cue parsowane z `client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs` (sekcja `MusicCue` plus `new AudioCue("...")` w `SfxCueTable`), dedup z zachowaniem kolejnosci: tabela C# pozostaje jedynym zrodlem prawdy, a generator nie ma wlasnej listy.
- tools/generate-audio-stubs.ps1:66-69 - hash cue id przez SHA-256 i `BitConverter.ToUInt32` (pierwsza proba FNV-1a na `UInt64` promowala `Uint64 -band Int64` do `Double` i przepebnala przy drugim znaku); `:71-87` ksztalt dzwieku (`music_*` i `*_loop` = 1.0 s, `*_sting` = 0.6 s, reszta 0.35 s; `alarm|blackout|sla|role_lost|last_minute|critical|breach` = trojdzwiek alarmowy), `:89-117` generuje sinus z envelope 0.35 i skalem 196..784 Hz.
- tools/generate-audio-stubs.ps1:119-157 - zapis RIFF/WAVE PCM mono 16-bit 16000 Hz wraz z chunkiem `LIST/INFO/ICMT = alarm112 stub cue=<id>` i parzysta padka, czyli plik jest czytelny dla kazdego dekodera i identyczny bajtowo przy powtorce; `:159-169` `Test-StubWav`, `:179-195` raport `MISSING` / `INVALID` / `ORPHAN`, `:198` tworzenie katalogu.
- client-stride/Alarm112.Windows/Assets/Audio/ - 27 stubow (11 muzyki + 16 SFX), ~0,5 MB lacznie; dwukrotne `-Force` dawalo identyczne SHA-256, wiec assety ida do repo bez szumu w diffie.

**Zmieniono (klient Windows)**
- client-stride/Alarm112.Windows/Alarm112.Windows.csproj:22 - `<Content Include="Assets\Audio\*.wav" CopyToOutputDirectory="PreserveNewest" />`; bez tego mostek patrzy w `AppContext.BaseDirectory` (`client-stride/Alarm112.Windows/StrideAudioBridge.cs:32`) i plik by nie istnial. Po buildzie w `bin/Release/net10.0-windows7.0/Assets/Audio` lezy 27 plikow `.wav`.
- client-stride/Alarm112.Windows/StrideAudioBridge.cs:123-133 - `Game.Content.Load<Sound>` w `try/catch`: plik na dysku to nadal nie asset pack Stride, wiec brak adresu jest logowany jako `audio: file present but not in content pipeline: <url> (<ExceptionType>)` (`:130`) z `MissingAssetCount++` i powrotem bez glosu (AGENTS.md rule 7); komentarz integracyjny `:6-13` mowi teraz, ze pliki istnieja jako stuby z generatora.
- docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md - synchronizacja stanu: 16 id SFX zamiast stalej liczby 12 (`:20`, `:76`), podwojne strzezenie `Content.Load<Sound>` (manifest plus `try/catch`), punkty integracji o assetach i pipeline Stride przerobione pod V69, mute i glosnosc master oznaczone jako wystawione w V68; dopisane sekcje `Aktualizacja V69` i `Weryfikacja V69` (plik 80 -> 112 linii).

**Testy**
- tests/Alarm112.Game.UI.Tests/AudioAssetStubTests.cs:19,25,33,47,62,73,86 - siedem faktow: katalog istnieje, `AudioAssetManifest.MissingCueIds` zwraca puste, `ResolveExisting` oddaje `.wav` dla kazdego cue, kazdy plik to POPRAWNY RIFF/WAVE PCM mono 16-bit 16000 Hz z niepustym `data`, kazdy stub ma probeke niezerowa, kazde cue ma inne bajty (distinct SHA-256), brak plikow osieroconych i liczba plikow rowna liczbie cue.
- tests/Alarm112.Game.UI.Tests/AudioAssetStubTests.cs:99-116,134-207 - helper katalogu repo (marsz w gore od `AppContext.BaseDirectory` do `Alarm112.sln`) i wlasny parser chunkow WAV (`fmt `/`data` z padem) plus `PeakAmplitude`; test nie wymaga bibliotek audio ani silnika.

**Weryfikacja**
- `pwsh -NoProfile -File tools/generate-audio-stubs.ps1` = `Cues: 27, written: 27, skipped: 0`; `-Verify` = `Cues: 27, missing: 0, invalid: 0, orphans: 0` i `exit 0`; powtorka z `-Force` nie zmienila hashy plikow (determinizm).
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` i `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` (ten projekt poza solution) = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 301/301 (294 + 7 nowych); `dotnet test tests/Alarm112.Api.Tests -c Release --no-build` = 460/460 (bez zmian).
- push NIE wykonany (origin/master nie ruszony); R1.5 zamkniete po stronie plikow na dysku. Otwarte pozostaje: rejestracja cue w pipeline Stride (`.sda` / asset pack, wzorzec `docs/art/23`) - bez tego glos w grze nie leci, mimo ze pliki sa; licencjonowany pakiet audio podstawiamy pozniej. Nastepny krok: R1.6 (VFX i spojnosc scen) albo R3 (gbcom2, wymaga zgody).

---

## [v68] - 2026-11-12 - Panel ustawien spiety z audio: mute to master gain 0, preferencje w pliku lokalnym (R1.4)

**Nowe pliki (klient UI)**
- client-stride/Alarm112.Game/Scripts/UI/AudioSettingsModel.cs:9 - kontrakt `AudioSettingsSnapshot(Volume, Muted)`; `:17,18` stale `DefaultVolume` 1.0 i `VolumeStep` 0.1; `:22,24` `Muted` i `Volume`; `:27` `EffectiveGain`, czyli mute = 0.0 bez osobnych progow w renderze; `:29` `VolumePercent`; `:31` `SetVolume` z `Math.Clamp` 0..1; `:36` `StepVolume`; `:41` `ToggleMute` niewalujacy objetosci; `:46` `Apply`; `:52` `Snapshot`; `:54,59` etykiety PL bez diakrytykow (`AUDIO: WYCISZONE`, `AUDIO: GLOSNOSC <n>%`, `MUTE: WLACZONY` / `MUTE: WYLACZONY`).
- client-stride/Alarm112.Game/Scripts/Session/ClientSettingsStore.cs:11 - preferencje miedzy sesjami: stale katalogu i pliku `:13,14` (`centrumalarmowe/client-settings.json`), `SchemaVersion` 1 `:16`, opcje JSON `:17,18`, `FilePath` `:25`, `DefaultFilePath` w `LocalApplicationData` `:66`, `SettingsFile(Version, Volume, Muted)` `:74`.
- client-stride/Alarm112.Game/Scripts/Session/ClientSettingsStore.cs:27,46,64 - `Load` fail-open (brak pliku, zla `Version`, `IOException` / `UnauthorizedAccessException` / `JsonException` = `DefaultSnapshot` `:64`), `Save` tworzy katalog i zwraca `false` zamiast rzucac; `Volume` klampowany przy odczycie i zapisie.

**Zmieniono (klient UI)**
- client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs:258-279 - `AudioSettings` `:262`, `ToggleMute` `:264`, `AdjustVolume` `:270`, `ApplyAudioPreferences` `:276`; status overlayu idzie przez `StatusText`, a gate klawiszy zostaje w renderze (`MenuOverlay.Settings`), wiec flow nie zna miksera.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:48,106-109 - `ClientSettingsStore` w renderze: `LoadContent` wczytuje preferencje, naklada je na flow i pcha `EffectiveGain` do `AudioMixController.SetMasterGain` (`client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs:103`), czyli mute to master gain 0 zgodnie z `docs/audio/47`.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:131,136,141,767-771 - trzy nowe klauzule tylko w overlayu ustawien: `M` = mute, `LEWO` i `PRAWO` = krok objetosci; kazda wywoluje `PushAudioSettings`, ktora aktualizuje mikser i zapisuje plik; panel `:793,794` pokazuje `GLOSNOSC <n>%`, `MUTE: ...` i skrot klawiszy.

**Testy**
- tests/Alarm112.Game.UI.Tests/AudioSettingsOverlayTests.cs:15,30,44,58,75,88,104 - siedem faktow o intencji: mute daje `EffectiveGain` 0 i `MasterGain` 0 w mikserze, unmute przywraca objetosc, clamp 0..1, krok 0.1 z granicami, statusy `AUDIO: ...`, wczytana preferencja `muted=true` nie kasuje objetosci, etykiety bez diakrytykow.
- tests/Alarm112.Game.UI.Tests/AudioSettingsOverlayTests.cs:115,134,156,173,197 - piec faktow o pliku: round-trip objetosci i mute, tworzenie katalogu i nazwa pliku, brak pliku = default, uszkodzony JSON oraz nieznana `Version` = default, zapis w zla sciezke = `false` bez wyjatkow i odczyt fail-open.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:56,57 - jawne `<Compile Include>` dla `AudioSettingsModel.cs` i `ClientSettingsStore.cs`, bo projekt testowy nie globuje katalogu klienta.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen (ten projekt nie jest w `Alarm112.sln`, budowany osobno).
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 460/460 (bez zmian); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 294/294 (282 + 12 nowych).
- Naprawione po drodze: `savedAudio.EffectiveGain` nie istnieje w kontrakcie `AudioSettingsSnapshot` (blad `CS1061`); gain jest brany z `flow.AudioSettings` po `ApplyAudioPreferences`.
- push NIE wykonany (origin/master nie ruszony); R1.4 zamkniete. Redukcja animacji i jakosc obrazu w panelu zostaja bez implementacji. Nastepny krok: R1.5 (katalog `client-stride/Alarm112.Windows/Assets/Audio` nie istnieje, `client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs:97` `MissingCueIds` raportuje wszystkie cue).

---


## [v67] - 2026-11-12 - Prezentacja mapy runtime w kliencie Stride: piny i trasy z drutu, zero drugiego ukladu wspolrzednych (R1.1 krok 2)

**Zmieniono (serwer/content)**
- src/Alarm112.Application/Services/PlayableRuntimeService.cs:29,31-33 - konstruktor przyjmuje opcjonalna zaleznosc `ICityMapService? cityMap = null`; DI w `src/Alarm112.Api/ServiceCollectionExtensions.cs:102` rejestruje `ICityMapService` przed `:116 AddSingleton<IPlayableRuntimeService, PlayableRuntimeService>()`, wiec demo kotwiczy sie na prawdziwej geometrii miasta.
- src/Alarm112.Application/Services/PlayableRuntimeService.cs:36-40 - `GetPlayableRuntimeMapAsync` najpierw prosi o kotwice, a liczba encji demo jest `Math.Min(DemoSlotCatalog.Length, anchors.Count)`, czyli trzy sloty (`:19 DemoSlotCatalog`) tylko gdy mapa je daje.
- src/Alarm112.Application/Services/PlayableRuntimeService.cs:75-111 - NOWE `ResolveAnchorsAsync`: kotwica to realne polaczenie `station.* -> zone.*` z `map.Connections` (`:86-91`, dedup stacji `:88`), MVP fallback `:99-108` paruje stacje i strefy po koleji, a brak serwisu mapy (`:77-78`) daje payload bez encji - serwer nie wymysla identyfikatorow wezlow.

**Zmieniono (klient UI)**
- client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:184,211 - NOWE `GetCityMapAsync` (GET `/api/city-map`) i `GetRuntimeMapAsync(string? missionId)` (GET `/api/playable-runtime-map/demo?missionId=`) w tym samym wzorcu co `GetRoundStateAsync`: `_http` z timeoutem 8 s, `_pullJson`, `OperationCanceledException` idzie w gore, kazny inny blad to `Log.Warning` i `null`.
- client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs:10,21,37 - NOWY helper engine-free: `MapMarkerView`, `MapRouteView`, `RuntimeMapPresentation`; `:39-40` stale `MarkerIncident` / `MarkerUnit`, `:48,50,53` `Markers` / `Routes` / `UnresolvedEntityIds`, `:55,57,61` `HasGeometry` / `HasRuntime` / `CurrentZoneIsResolved`, `:64` `SetGeometry` i `:77` `SetRuntime` przebudowuja oba zbiory, wiec kolejosc docierania payloadow nie ma znaczenia.
- client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs:84,97,165,246 - `TryGetNode`, `TryProject` (wspolrzedne 0..1 razy wymiary panelu), `Rebuild` odrzuca encje wskazujace na nieznany wezel i notuje je w `UnresolvedEntityIds` (`:246`), etykiety PL bez diakrytykow `:110-163`, a nieznany key to fallback uppercase z `.` i `-` zastapionym `_`.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:51,66,69,148,257-269 - pole i wlasnosc `RuntimeMap`, `RuntimeMissionId` jako punkt integracji flow misji (`null` = demo serwera), wywolanie `PullRuntimeMapAsync` w petli `Execute()` `:148`; geometria pobierana raz i ponawiana az do `HasGeometry`, encje odswiezane w kazdym oknie polla. Martwe `MapX` / `MapY` incydentu zastapione `Zone` (`:407`), ktora serwer realnie wysyla.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:387-434,425,436,588 - trzy zamaloowane prostokaty pinow zastapione `DrawRuntimeMap` (geometria, trasy, piny), `MarkerColor` (incydent critical czerwony, jednostka bot-AI niebieska) i `FillLine` (kreska z `Fill`-y, stub bez assetu VFX); brak geometrii = komunikat `CZEKAM NA GEOMETRIE MIASTA Z SERWERA`, follow-up `pelna prezentacja runtime` usuniety, `// TODO (docs/art/23)` przeniesiony za wywolanie.

**Testy**
- tests/Alarm112.Api.Tests/PlayableRuntimeMapCoherenceTests.cs:15,47 - NOWE dwa fakty: `RuntimeMapDemo_AnchorsEveryEntityToCityMapGeometry` rowna kazdy `nodeId`, `currentNodeId` i kazdy koniec trasy z wezlami `/api/city-map`; `RuntimeMapServiceWithoutCityMap_EmitsNoInventedNodes` dowodzi, ze serwis bez mapy zwraca zero encji.
- tests/Alarm112.Game.UI.Tests/RuntimeMapPresentationTests.cs:13,34,58,75,97,117,136,148,164,180,197 - jedenaście nowych fakto w: piny tylko ze znanych wezlow, trasa z nieznanym koncem odrzucona i odnotowana, brak geometrii = zero encji i same unresolvedy, `SetRuntime(null)` czysci encje i zostawia geometrie, kolejnosc setow bez znaczenia, wymiana geometrii odrzuca stare wezly, nieznany `CurrentZoneId` raportowany bez wymyslania, `TryProject` skaluje do panelu, bot-AI jako piny critical z badge `AI`, etykiety PL, fallback etykiet.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:24,55 - `ProjectReference` do `src/Alarm112.Contracts/Alarm112.Contracts.csproj` i jawny `<Compile Include>` dla `RuntimeMapPresentation.cs`, bo projekt testowy nie globuje katalogu klienta.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen (ten projekt nie jest w `Alarm112.sln`, budowany osobno).
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 460/460 (458 + 2 nowe); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 282/282 (271 + 11 nowych).
- push NIE wykonany (origin/master nie ruszony); R1.1 zamkniete krokami 1/2 (v66) i 2/2 (v67).

---


## [v66] - 2026-11-12 - Geometria mapy miasta z content bundle: serwer bez drugiego ukladu wspolrzednych (R1.1 krok 1)

**Zmieniono (serwer/content)**
- src/Alarm112.Application/Services/CityMapService.cs:11,13-18 - NOWE stale `CityMapContentFile = "city-map.v1.json"`, opcjonalna zaleznosc `IContentBundleLoader? _contentLoader` (`CityMapService(IContentBundleLoader? contentLoader = null)`) i cache `CityMapDto? _cachedMap`; DI w `src/Alarm112.Api/ServiceCollectionExtensions.cs:24` rejestruje loader przed `:102 AddSingleton<ICityMapService, CityMapService>()`, wiec API czyta content.
- src/Alarm112.Application/Services/CityMapService.cs:21-42 - `GetCityMapAsync` jest `async`: geometry bierze z `data/content/city-map.v1.json`, a `IOException` / `InvalidOperationException` / `JsonException` (brak albo uszkodzony content) nie wylacza mapy - zostaje lustro MVP; wynik trafia do cache (`:41`).
- src/Alarm112.Application/Services/CityMapService.cs:47-87 - NOWE `ToCityMapDto`: wspolrzedne `x` / `y` ida wylacznie z pliku, wezel bez `nodeId` jest pomijany, polaczenie wskazujace na nieznany wezel jest odrzucane (`:72`), brak `connectionId` = `c<n>`, brak `typeId` polaczenia = `road.primary`, brak `labelKey` = `nodeId`, puste `cityId` / `presetId` = `city.nowogrod` / `map.v1.quickplay`.
- src/Alarm112.Application/Services/CityMapService.cs:89-118 - `FallbackCityMap` to swiadome lustro pliku (szesc wezlow, piec polaczen) dla MVP bez content bundle; prywatne rekordy `CityMapDocument` / `CityMapNodeFile` / `CityMapConnectionFile` bez publicznego DTO contentu.
- `data/content/city-map.v1.json`, `src/Alarm112.Contracts/CityMapDto.cs` i kontrakt `GET /api/city-map` w `src/Alarm112.Api/Endpoints/ContentEndpoints.cs:31` bez zmian - klient nie widzi roznicy; `GetTimelineAsync` i `DispatchAsync` bez zmian.

**Testy (tests/Alarm112.Api.Tests)**
- tests/Alarm112.Api.Tests/CityMapContentTests.cs:16,36 - NOWE dwa fakty: `CityMapEndpoint_ServesGeometryFromContentBundle` rowna odpowiedz `/api/city-map` z plikiem (cityId, presetId, liczba wezlow, `typeId` i wspolrzedne kazdego wezla, pary `fromNodeId` / `toNodeId` polaczen), `CityMapServiceWithoutLoader_MirrorsContentBundle` pilnuje, iz `FallbackCityMap` jest lustrzem pliku.
- tests/Alarm112.Api.Tests/CityMapContentTests.cs:50,63,68,80,90 - helpery `AssertWireNodesMatchFile` / `AssertWireConnectionsMatchFile` / `AssertTypedNodesMatchFile` / `AssertTypedConnectionsMatchFile` / `EndpointsOf` oraz `FindSolutionRoot` (`:107`) w wzorcu `CityPressurePolicyTests`; plik contentu czytany jawnie, bez globowania katalogu klienta.
- `tests/Alarm112.Api.Tests/Alarm112ApiFactory.cs` bez zmian: `ContentBundles:DataRoot` wskazuje na `data/` repo, wiec endpoint w tescie realnie czyta `data/content/city-map.v1.json`.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen (poprawka po first patchu: stale i rekord o tej samej nazwie `CityMapContentFile` dawaly blad `CS0102`, rekord przemianowany na `CityMapDocument`).
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 458/458 (456 + 2 nowe); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 271/271 (bez zmian, klient Stride nie ruszony).
- push NIE wykonany (origin/master nie ruszony); R1.1 krok 2 (prezentacja `PlayableRuntimeMapDto` w kliencie) pozostaje do dowiezienia w v67.

---


## [v65] - 2026-11-12 - Jedno zrodlo prezentacji cisnienia miasta w kliencie: band z drutu, zero progow w renderze (R1.2)

**Zmieniono (klient UI)**
- client-stride/Alarm112.Game/Scripts/UI/CityPressurePresentation.cs:8-33 - NOWY statyczny helper prezentacji cisnienia: `:10-13` stale bandow (`pressure.stable` / `pressure.elevated` / `pressure.critical` / `pressure.collapse_risk`), `:16` `Clamp` (0..100), `:19-20` `Normalize` (pusty band = stable, nieznany band zostaje w polu), `:23-29` `Label` (`PODWYZSZONE` / `KRYTYCZNE` / `KRYSYS` / `STABILNE`) i `:32-33` `Badge` ("MIASTO: <kwalifikator> <wartosc>%"). Komentarz pliku: autorytet progow ma serwer (`src/Alarm112.Application/Services/CityPressurePolicy.cs`), a sciezka audio (`AdaptiveMusicDirector`, progi 20/45/70) pozostaje osobna.
- client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:112 - usuniete stale `CityPressureCritical = 80` i drugi prog `>= 50` w badge; `:126` NOWE `CityPressureBand`; `:154` `CityPressureBadge` liczy kwalifikator z bandu; `:201` `SetCityPressure(int pressure, string? band = null)` (opcjonalny band = stara sygnatura wywolan integracyjnych).
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:31,33,35,69,70 - `CityPressureBand`, `CityPressureLabel`, `CityPressureText` i `SetCityPressure` deleguja do `CityPressurePresentation`; model HUD nie ma wlasnych mappingow ani clampa.

**Testy (tests/Alarm112.Game.UI.Tests)**
- tests/Alarm112.Game.UI.Tests/CityPressurePresentationTests.cs:7,16,26,34,47,58 - NOWE szesc fakto w: mapa band -> etykieta PL, nieobecny / nieznany band (etykieta `STABILNE`, wartosc z drutu zostaje), clamp wartosci w `Badge`, badge `LiveRouteRenderer` slucha bandu a nie wartosci (`49` + `pressure.collapse_risk` = `MIASTO: KRYSYS 49%`, `95` + `pressure.stable` = `MIASTO: STABILNE 95%`), brak bandu = stable, identyczny badge w `ShiftHudModel` i `LiveRouteRenderer`.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:49 - helper dolaczony jawnym `<Compile Include>`, bo projekt testowy globuje tylko swoj katalog.
- tests/Alarm112.Game.UI.Tests/AudioClientWiringTests.cs i tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs bez zmian: dawne wywolania `SetCityPressure(int)` nadal sie kompiluja, a muzyka adaptacyjna swiadomie liczy progi 20/45/70 osobno.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` = 0 bledow / 0 ostrzezen (solution nie obejmuje projektow Stride, CI buduje `client-stride/Alarm112.Windows/Alarm112.Windows.csproj`).
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 271/271 (265 + 6 nowych); `dotnet test tests/Alarm112.Api.Tests -c Release` = 456/456 (bez zmian).
- push NIE wykonany (origin/master nie ruszony); wdrozenie na gbcom2 odlozone do R3.

---

## [v64] - 2026-11-12 - Progi bandu cisnienia miasta z content bundle: stale 25/50/80 wyszly z kodu (R1.3)

**Zmieniono (application / content)**
- src/Alarm112.Application/Services/CityPressurePolicy.cs:41 - NOWY model wiersza `CityPressureBandRow(string Id, int Min, int Max)`, dokladnie format `data/content/city-pressure-runtime.v1.json`.
- src/Alarm112.Application/Services/CityPressurePolicy.cs:51-107 - NOWY `CityPressureBandThresholds(ElevatedAt = 25, CriticalAt = 50, CollapseAt = 80)`: `MaxPressure = 100`, `Sanitize()` (clamp 1..100, progi nierosnace = defaulty MVP) i `CityPressurePolicy.cs:70` `FromBands(...)` (case-insensitive `elevated` / `critical` / `collapse_risk`, brak wiersza = default dla tego bandu). Fail-safe zgodny z AGENTS.md: brak lub uszkodzony content nie zatrzymuje gry.
- src/Alarm112.Application/Services/CityPressurePolicy.cs:118 - usuniete stale `ElevatedAt = 25`, `CriticalAt = 50`, `CollapseAt = 80`; serwer nie ma juz wlasnych progow HUDa.
- src/Alarm112.Application/Services/CityPressurePolicy.cs:209 - `BandKey(int pressure, CityPressureBandThresholds? thresholds = null)`: clamp cisnienia 0..100, progi z parametru, `null` = defaulty bedace lustrzem contentu.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:28,131 - pole `_resolvedBandThresholds` i wywolanie `ResolveBandThresholdsAsync` przed zlozeniem payloadu; `CityPressurePolicy.BandKey(cityPressure, bandThresholds)`.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:213-238 - `ResolveBandThresholdsAsync` (cache per serwis) czyta `IContentBundleLoader.LoadContentAsync<CityPressureRuntimeFile>("city-pressure-runtime.v1.json")`; `IOException` / `InvalidOperationException` / `JsonException` = defaulty MVP. `RoundRuntimeService.cs:238` rekord `CityPressureRuntimeFile(IReadOnlyList<CityPressureBandRow>? Bands)`.
- Band w drucie (`RoundWireModel.CityPressureBand`) liczony z progow contentu; klient nadal tylko prezentuje, bez drugiej definicji progow.

**Testy (tests/Alarm112.Api.Tests)**
- tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs:206 - `BandThresholds_MatchCityPressureRuntimeContent` przerobiony: sklada progi `CityPressureBandThresholds.FromBands` z pliku i dla kazdego cisnienia 0..100 porownuje band z tabela `bands` contentu.
- tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs:233,252,271,293 - NOWE: `BandThresholds_CodeDefaultsMirrorContentBundle` (defaulty kodu = lustro contentu), `BandThresholds_LiveopsContentMovesBandBorders` (liveops 40/60/90 przesuwa granice bandow), `BandThresholds_PartialOrBrokenContentFallsBackToMvpDefaults` (czesciowy, nierosnacy i null content), `BandKey_ClampsPressureOutsideZeroHundred`.
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs:368 - NOWY `GetRoundStateAsync_TakesBandThresholdsFromContentBundle`: temp `dataRoot` z progami 10/20/30, to samo cisnienie 25 zwraca `pressure.critical` zamiast `pressure.elevated`; sprzatanie w `finally`.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 456/456 (451 + 5 nowych); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 265/265.
- push NIE wykonany (origin/master nie ruszony); wdrozenie na gbcom2 odlozone do R3.


## [v63] - 2026-11-12 - Higiena repozytorium: 19 commitow warstwami, odsledzenie sekretow, gate CI testow klienta

**Zmieniono (DevOps / higiena repozytorium)**
- .gitignore:51,55,58,59 - wzorce publish/, *.tmp_* i codex-start.ps1; katalog publish/ (65 575 577 B) wyszedl z indeksu, pliki zostaly na dysku.
- git rm --cached dla Dane serwera.txt i reklamakey.txt - dokumenty przestaly byc sledzone; historia Gita NIE byla przepisywana (filter-repo/BFG/force-push nieuzYTE), rotacja sekretow = decyzja wlasciciela.
- usuniete smieci 182 i .tmp_v53_method.txt; docs/archive/zakoncz.md przeniesiony z roota do docs/archive/.
- .github/workflows/ci.yml:84 - nowy krok Run client model tests: dotnet test tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj --no-build -c Release z raportem trx do ./artifacts/ci/client-model-tests; gate CI pilnuje testow modelu klienta.
- Alarm112.sln:22 - projekt tests/Alarm112.Game.UI.Tests wlaczony do solution, dzieki czemu --no-build w CI dziala po jednym buildzie.
- 19 commitow warstwami: contracts, application, infrastructure, api, adminweb, content, assety, art, klient Session/Network, klient UI, klient Audio, assety PNG klienta, Web csproj, testy backend, solution i testy UI, e2e login, CI, dokumentacja - zgodne z AGENTS.md zasada 3 (brak mieszania warstw).
- docs/PLAN-DOKONCZENIA-PROJEKTU.md:20-28 - sekcja R0 oznaczona jako zamknieta 2026-11-12 wraz z pozostalosciami (rotacja sekretow, fizyczne usuniecie plikow, decyzja o historii, archiwizacja reszty dokumentow roota).

**Weryfikacja**
- dotnet build Alarm112.sln -c Release = 0 warningow / 0 bledow.
- dotnet test tests/Alarm112.Api.Tests -c Release = 451/451; dotnet test tests/Alarm112.Game.UI.Tests -c Release = 265/265.
- git status --porcelain pusty poza docs/archive/; push NIE wykonany (origin/master nie ruszony), wdrozenie gbcom2 odlozone do R3.

## [v62] - 2026-11-12 - Alarm SLA slyszalny: router zdarzen feedu, sciana glosowa SFX i cztery nowe cue id

**Zmieniono (klient / audio alarmow ze zdarzen dyzuru)**
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:45,638-639 - pole `_feedAudioBound` i podpianie `session.Objectives.OnFeedEntry += HandleSessionFeedEntry` w `BindSessionRound()`; sluchacz jest podpinany dokladnie raz przy kazdym powiazaniu sesji rundy.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:649-661 - `HandleSessionFeedEntry(EventFeedEntry entry)`: guard `_music is null || entry is null`, nastepnie `FeedAudioRouter.ResolveSfxKey(entry.RefId, entry.Priority == ObjectivePriority.Critical)` i `_music.Trigger(key)` gdy klucz nie jest null. Audio nie skanuje stanu incydentow - reaguje wylacznie na wpis juz wypchniety do feedu.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:178-181 - `UnloadContent()` odpina sluchacza wylacznie gdy podpienie bylo wykonane (`_feedAudioBound`), brak wycieku handlerow miedzy scenami.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:170 - `_music?.Advance(elapsed * 1000.0)` w `Update` przed `_bridge?.Advance`, wiec budzet polifonii ma aktualny zegar: cooldowny i zywotnosc glosow licza sie w czasie gry.
- client-stride/Alarm112.Game/Scripts/Audio/AudioCoordinator.cs:13-23,28,42,51-64,68 - konstruktor `(IAudioBridge bridge, SfxVoiceBudget? budget = null)`, pola `_budget` i `_clockMs`, wlasciwosci `VoiceBudget` i `DroppedCueCount`, nowe `Advance(double elapsedMs)`; `Trigger` przechodzi przez bramke `_budget.Allow(cue, _clockMs)` przed `_bridge.PlaySfx(cue)`; `StopAll()` resetuje budzet.
- client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs:40-43,59-62 - stale `SlaDeadlineMissed` / `SlaBreach` / `SlaRecovered` / `SharedActionRequest` i cztery wpisy tabeli: `sfx_sla_deadline_missed` i `sfx_sla_breach` jako `Alert` + `CriticalAlert` + `Vibrate: true`, `sfx_sla_recovered` jako `Sfx` + `DispatchConfirm`, `sfx_shared_action_request` jako `Alert` + `DispatchConfirm`.

**Nowe (klient / router feedu i sciana glosowa SFX)**
- client-stride/Alarm112.Game/Scripts/Audio/FeedAudioRouter.cs - NOWY: `FeedRefId` sloci feedu (`incident-sla`, `incident-sla-breach`, `city-pressure`, `shared-actions`) i czysty `ResolveSfxKey(refId, isCritical)`; `incident-sla-breach` + Critical => `incident.sla.breach`, `incident-sla` + Critical => `incident.sla.deadline_missed`, ponizej Critical => `incident.sla.recovered`, `city-pressure` + Critical => `system.load.rise`, `shared-actions` + Critical => `shared.action.request`, refId obcy lub pusty => null (brak zgadywania po tekscie komunikatu).
- client-stride/Alarm112.Game/Scripts/Audio/SfxVoiceBudget.cs - NOWY: pula 6 glosow SFX, cooldown tego samego cue 900 ms, zywotnosc glosu 700 ms, sufit 16 glosow; `Allow(AudioCue, nowMs)` puszca `MusicLoop` i cue null bez bramki, odrzuca spam tego samego cue i pelna pule; `TryPreemptWeakest` zwalnia wylacznie najslabszy cue (najwyzej wartosciowy `MixPriority`) gdy nowy jest bezwzglednie wyzszy; liczniki `ActiveVoiceCount` / `DroppedVoiceCount` / `PreemptedVoiceCount`; sanityzacja knobow (0 -> 1, powyzej 16 -> 16, ujemne -> 0).
- Backend, drut i gradacja bez zmian: autorytet naruszenia pozostaje w `src/Alarm112.Application/Services/IncidentSlaPolicy.cs` i `src/Alarm112.Application/Services/SessionReportGrader.cs`, a alarm audio jest tylko prezentacja wpisu feedu z v60.

**Testy**
- tests/Alarm112.Game.UI.Tests/SlaAlertAudioTests.cs - NOWY, 22 fakty: router (5: breach, krawedzie `incident-sla`, krawedz Critical cisnienia, request vs ACK shared actions, refId obcy/pusty), tabela cue (3: alarmy krytyczne z wibracja, `SlaRecovered` jako miekki confirm, shared action w drugim slocie stacku), sciezka end-to-end feedu do alarmu (4: deadline, breach raz na przyrost licznika, powrot w termin jako miekki cue, spokojna runda bez SFX), budzet polifonii (7), sanityzacja knobow (1), licznik odrzucec koordynatora (1), manifest assetow jako luka (1).
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj - dwa nowe wpisy `Compile` dla `FeedAudioRouter.cs` i `SfxVoiceBudget.cs`.
- Baza po v62: UI.Tests 243 -> 265/265, Api.Tests bez zmian 451/451 (backend nie byl ruszany).

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests` = 265/265; `dotnet test tests/Alarm112.Api.Tests` = 451/451; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen; kontrola mojibake (`rg`) czysta.
- Dokumentacja: NOWY `docs/implementation/55_SLA_FEED_AUDIO.md` (autorytet feedu, mapaowanie refId -> SFX, sciana glosowa, testy, follow-upy); `docs/audio/02_SFX_EVENT_MATRIX.md` (alarm naruszenia SLA w grupie Krytyczne, powrot w termin i wezwanie shared action w grupie Informacyjne); `docs/audio/03_ADAPTIVE_MUSIC_AND_MIX_STATES.md` (sekcja Alarmy i polifonia: priorytety 1 i 2, zrodlo zdarzen = feed, parametry puli).

---

## [v61] - 2026-11-12 - SLA w raporcie klienta: prog kary i gwiazdki po stronie klienta, wiersze SLA w panelu raportu

**Zmieniono (klient / progi balansu i ocena rundy)**
- client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs:14 - `RoundBalanceThresholds(..., int SlaPenalty = 40, int MaxBreachesTwoStars = 2)` jako ostatnie argumenty z defaultem, wiec dotychczasowe wywolania szescioargumentowe i rownosc progow w testach nie pekaja.
- client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs:26-29,76-78,136 - stale `DefaultSlaPenalty` 40, `DefaultMaxBreachesTwoStars` 2, `SlaPenaltyCeiling` 200, `MaxBreachesTwoStarsCeiling` 10; parser czyta `slaPenalty` i `slaMaxBreachesTwoStars` z `data/config/round_grading.json:14-15` przez `Clamped(..., 0, ceiling)` (ten sam plik co serwer z v60); `IsCoherent` doklada `SlaPenalty >= 0 && MaxBreachesTwoStars >= 0`.
- client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:59 - `GradingInputs(..., int ReadinessBonus, int SlaBreaches = 0)` jako ostatnie pole, bez zmian w dotychczasowych konstruktorach.
- client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:89,92,104,120,132-136 - `SlaBreaches` (clamp < 0 -> 0, zero w `Start`) i `SlaPenalty` jako iloczyn naruszen x prog kary; `Finish()` przejmuje licznik z wejsc, nowy `FinishWithServerGrade(grade, slaBreaches)` dla sciezki raportu serwera.
- client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:233-235,247-248 - bramka gwiazdek zgodna z serwerem: trzy gwiazdki wymagaja zerowa liczba naruszen, dwie gwiazdki mieszcza sie w `MaxBreachesTwoStars`, powyzej progu jedna gwiazdka; `ComputeSlaPenalty` sluzy WYLACZNIE do wyswietlenia tej samej kary, ktora odejmowal serwer (client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:247-248) - brak podwojnego odejmowania, autorytet wyniku zostaje w `src/Alarm112.Application/Services/SessionReportGrader.cs:101-108`.
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:46-47,266 - `RoundReportWire(..., int SlaBreaches = 0)` i `ApplyReport` -> `FinishWithServerGrade(grade, report.SlaBreaches)`, wiec licznik z raportu dociera do oceny prezentowanej w UI.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:201,206,209 - `ApplyReport` buduje wire z wartoscia metryki `metric.incidents.sla_breaches`; stala `SlaBreachesMetricId` i helper `ReportMetricValue` (foreach bez LINQ) - brak metryki lub zle sparowana wartosc = 0, starszy payload nie wywola bledu.

**Zmieniono (klient / wiersze raportu i render Stride)**
- client-stride/Alarm112.Game/Scripts/UI/RoundReportModel.cs:23,50,64,99-117,119 - `MetricLines` jako `IReadOnlyList<string>` (uzupelniane w `Build`, czyszczone w `Reset`); `SlaLines` daje `SLA: 0 naruszen - pelne punkty` przy zerze, a inaczej `SLA: N <odmiana> (-X pkt)` plus wiersz limitu `Limit SLA L zachowany - max 2 gwiazdki` / `Limit SLA L przekroczony - 1 gwiazdka`; `BreachWord` odmienia liczebnik (1 naruszenie, 2-4 naruszenia, 5+ naruszen, wyjatki 12-14).
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:570-588 - panel raportu `Panel(56f, 700f, 968f, 420f, ColPanel)` renderuje `report.MetricLines` od `y = 790f` (font 34, krok 44), pozniej `Advice` w `lineY + 6f` i `FailureLines` od `lineY + 60f` z guardem `if (hintY > 1056f) break;`, zeby wiersze nie wyszly za dol panelu w rozdzielczosci 1080x1920.
- Styl tekstow UI pozostal bez diakrytykow (por. `Powtorz misje`) - swiadomie, dla renderu Stride i czytelnych diffow.

**Testy**
- tests/Alarm112.Game.UI.Tests/RoundBalanceRulesTests.cs +3 fakty: parsowanie `slaPenalty` i `slaMaxBreachesTwoStars`, klamp powyzej sufitu i ujemnej wartosci, defaulty przy braku pol w JSON.
- tests/Alarm112.Game.UI.Tests/RoundFlowModelTests.cs +4 fakty: trzy gwiazdki tylko przy zerze naruszen, dwie gwiazdki w progu tolerancji i jedna gwiazdka powyzniej, kara punktow slucha knoba (`SlaPenalty = 50` => 150 pkt, ujemny licznik => 0), licznik i jego zera w `Finish` / `Start` / `FinishWithServerGrade`.
- tests/Alarm112.Game.UI.Tests/RoundReportModelTests.cs +4 fakty: wiersz kary i wiersz limitu przy naruszeniach, jeden czysty wiersz przy zerze, odmiana `BreachWord`, reset `MetricLines` w `Reset`.
- tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs +1 fakt: `ApplyReport` z `SlaBreaches: 4` przenosi licznik do oceny (`SlaBreaches = 4`, `SlaPenalty = 160`).
- Baza po v61: UI.Tests 231 -> 243/243, Api.Tests bez zmian 451/451 (backend nie byl ruszany).

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests` = 243/243; `dotnet test tests/Alarm112.Api.Tests` = 451/451; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen; kontrola mojibake (`rg`) czysta.
- Dokumentacja: NOWY `docs/implementation/54_SLA_REPORT_LINES_CLIENT.md` (parity klient/serwer i zakaz podwojnego odejmowania kary), `docs/ui/48_REPORT_ROOM_POLISH_AND_DEMO_FINAL_FLOW.md` (wiersze SLA w scenie raportu).

---

## [v60] - 2026-11-12 - Naruszenia SLA: trwaly znak serwera, kara punktowa i gwiazdki (regula gradacji + knob liveops)

**Zmieniono (backend / autorytet domeny)**
- src/Alarm112.Contracts/IncidentDto.cs:15 - pole `SlaBreachedAtUtc` (`DateTimeOffset?`, ostatni opcjonalny argument) jako trwaly znak naruszenia SLA na zgloszeniu. Znak postawiony raz nigdy nie jest zdejmowany, nawet gdy incydent pozniej trafia do `resolved` - naruszenie jest faktem z dyzuru, nie stanem biezacym.
- src/Alarm112.Application/Services/IncidentSlaPolicy.cs:121-155 - `EvaluateMarks(snapshot, rules, nowUtc)` doklada znak tylko otwartym incydentom majacym `OpenedAtUtc`, gdy `age >= prog severity`; `CountBreaches(incidents)` liczy oznaczone zgloszenia. Autorytet pozostaje w polityce SLA, grader tylko czyta wynik.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:134-137 - kazdy `GetRoundStateAsync` oznacza nowe naruszenia i liczy `slaBreaches`; `:165-176` `MarkSlaBreaches` zapisuje snapshot do store tylko gdy licznik faktycznie urosl, wiec stany bez zmian nie generuja zbednych zapisow.
- src/Alarm112.Contracts/RoundStateDto.cs:26-27 - pole `SlaBreaches` (int, default 0) na drucie jako opcjonalne, wiec starszy klient nie pada na nowym payloadzie.
- src/Alarm112.Application/Services/SessionReportGrader.cs:19-22 i :57-70 - regula gradacji SLA: `slaPenalty` default 40 (clamp 0-200) i `slaMaxBreachesTwoStars` default 2 (clamp 0-10); `:101-108` `score -= breaches * slaPenalty` w clampie 0-1000; `:111-120` trzy gwiazdki wymagaja zerowa liczba naruszen, dwie gwiazdki mieszcza sie w progu tolerancji.
- Jawne odstepstwo od doslownego `utrzymane SLA` z docs/gameplay/29_OBJECTIVES_GRADING_AND_STAR_SYSTEM.md: 2 gwiazdki dopuszczaja do `slaMaxBreachesTwoStars` naruszen, bo dokument nie podawal liczb, a kara punktowa juz obniza wynik. Knob `slaMaxBreachesTwoStars = 0` przywraca brzmienie doslowne. Uzasadnienie: docs/implementation/53_SLA_BREACH_GRADING.md.
- data/config/round_grading.json:14-15 - `slaPenalty` 40 i `slaMaxBreachesTwoStars` 2 jako dostepny knob liveops; src/Alarm112.Application/Models/ContentJsonModels.cs:171-173 przejmuje obie wartosci z contentu (brak w pliku = defaulty).
- src/Alarm112.Application/Factories/VerticalSliceFactory.cs:79 i src/Alarm112.Application/Services/QuickPlayService.cs:68 - metryka `metric.incidents.sla_breaches` (`Up`) uzupelniana wartoscia z oceny serwera, wiec raport pokazuje naruszenia jako liczbe.

**Zmieniono (klient / prezentacja + feed)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:37-38,112,136,234-238,250-251 - `SlaBreaches` w `RoundWireSnapshot` i `RoundWireBridge`; kazdy przyrost licznika doklada na feed `ObjectiveTracker` jeden wpis `Critical` z `RefId` = `incident-sla-breach`, wiec ten sam stan nie duplikuje komunikatu.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:76,187 - `SlaBreaches` czytany z mostka drutu i `dto.SlaBreaches` wpiety w snapshot.
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:52,59,84 - `SlaBreaches` z clampem < 0 -> 0; `SlaText` dostaje przyrostek ` xN` gdy licznik jest wiekszy od zera.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:199 - `SetIncidentSla(...)` dostaje czwarty argument z liczba naruszen (badge licznika w slupku SLA).

**Testy**
- tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs +3 fakty: znak pojawia sie dopiero po progu, otwarty incydent bez `OpenedAtUtc` nie dostaje znaku, znak nie znika po `resolved`, a `CountBreaches` liczy tylko oznaczone.
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs +2 fakty (`session.live.015` / `session.live.016`): `SlaBreaches` rosnie na drucie po przekroczeniu progu i utrzymuje sie po zamknieciu incydentu.
- tests/Alarm112.Api.Tests/SessionReportGraderTests.cs +5 fakty: 1 naruszenie = kara 40 pkt i 2 gwiazdki (960 / 2), 3 naruszenia = 880 / 1 gwiazdka, przy `slaMaxBreachesTwoStars = 0` single naruszenie obniza do 1 gwiazdki, oba knoby konfigurowalne i klampowane.
- tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs +2 fakty (feed `Critical` raz na przyrost, `SlaBreaches` z drutu); tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs +2 fakty (przyrostek ` xN`, clamp ujemnego licznika).
- Baza po v60: Api.Tests 441 -> 451/451, UI.Tests 227 -> 231/231.

**Weryfikacja**
- `dotnet test tests/Alarm112.Api.Tests` = 451/451; `dotnet test tests/Alarm112.Game.UI.Tests` = 231/231; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen.

---

## [v59] - 2026-11-12 - SLA incydentu na drucie: autorytet serwera (IncidentSlaPolicy) + badge HUD i feed klienta

**Zmieniono (backend / autorytet domeny)**
- src/Alarm112.Contracts/IncidentDto.cs:12 - pole `OpenedAtUtc` (`DateTimeOffset?`, ostatni opcjonalny argument) jako czas przyjecia zgloszenia; bez niego liczymy od pelnego progu SLA. Fabryki `DemoFactory`, `VerticalSliceFactory` i `ShowcaseSessionFactory` uzupelniaja to pole, wiec seedowane sesje maja realny wiek incydentow.
- src/Alarm112.Contracts/RoundStateDto.cs:21-25 - pola `SlaIncidentId`, `SlaSeverity` (string?), `SlaSeconds`, `SlaSecondsRemaining` (int?) i `SlaOverdue` (bool, default `false`) jako opcjonalne, wiec starszy klient nie pada na nowym drucie.
- src/Alarm112.Application/Services/IncidentSlaPolicy.cs - NOWA polityka: `IncidentSlaRules` (critical 75, high 150, medium 240, low 300) z `Sanitize()` (kazdy prog clamp 15-1800), `SecondsFor` (nieznane severity = prog `low`), `Evaluate(snapshot, rules, nowUtc)` i `FromRows`. Pilnosc = ranga severity, a przy rownej rangie najstarszy `OpenedAtUtc`; `age = floor(now - opened)`, `remaining = sla - age`, `overdue` gdy `remaining <= 0`. Otwarty incydent = status inny niz `resolved` / `failed` (OrdinalIgnoreCase).
- src/Alarm112.Application/Services/RoundRuntimeService.cs:129-130 - `GetRoundStateAsync` liczy SLA polityka serwera; `:145-149` dokleja piec pol do payloadu. Sciezka demo (`:18-21` stale, `:260-264` payload) zwraca `inc.medical.004` / critical / 75 / 47. `:185-208` `ResolveSlaRulesAsync` czyta progi z `data/config/incident_sla_rules.json` przez `IContentBundleLoader` (cache + fail-safe na IOException | InvalidOperationException | JsonException = defaults MVP), `:210` rekord `IncidentSlaRulesFile`.
- data/config/incident_sla_rules.json - NOWY: progi per severity jako wrapper `{"slaRules": [...]}` (`sla.critical` 75, `sla.high` 150, `sla.medium` 240, `sla.low` 300) z `min` / `max` / `default` i polem `_docs`.

**Zmieniono (klient / prezentacja + feed)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:30-36 - `RoundWireSnapshot` przejmuje piec pol SLA z drutu; `:126-133` mostek trzyma `SlaIncidentId / SlaSeverity / SlaSeconds / SlaSecondsRemaining / SlaOverdue` plus `HasSla`; `:109` i `:209-235` rising edge (false -> true) doklada na feed `ObjectiveTracker` wpis `Critical` z `RefId` = `incident-sla`, a falling edge wpis `Low`. `SlaOverdue` liczymy dopiero gdy drut realnie niesie `SlaSecondsRemaining`.
- client-stride/Alarm112.Game/Scripts/Session/CriticalIncidentClock.cs:18 i :52-60 - `AdoptServerSla(int?)` i `EffectiveSlaSeconds`: drut przejmuje autorytet (clamp < 1 = null), a lokalny zegar zostaje rezerwa offline.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:68-73 - odczyt SLA z mostka drutu; `:79-84` `CriticalIncidentOverdue` bierze `SlaOverdue` gdy drut ma SLA, inaczej zegar offline; `:184-185` wpienie `dto.Sla*` w snapshot i `AdoptServerSla(dto.SlaSeconds)`.
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:45-55 i :75-80 - `SetIncidentSla(int?, bool, string?)` z clampem < 0 -> 0; `SlaText` = `SLA: BRAK` / `SLA: PO TERMINIE` / `SLA m:ss` (InvariantCulture).
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:199 i :456 - `SyncIncidentSla()` karmi model, badge SLA w prawym slupku obok cisnienia miasta; czerwony gdy `SlaOverdue`, pomaranczowy w terminie.

**Testy**
- NOWE tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs - 14 faktow: progi domyslne, `Sanitize` (clamp 15-1800, nieznane severity = prog `low`), pilnosc severity, tie-break najstarszym `OpenedAtUtc`, brak otwartych incydentow = stan pusty, `OpenedAtUtc == null` = pelny prog bez przeterminowania, przekroczenie progu = `overdue`, `FromRows` i determinizm `Evaluate`.
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs - +3 fakty na sesjach `session.live.012` / `session.live.013` / `session.live.014`: odliczanie SLA najpilniejszego otwartego zgloszenia, flaga `SlaOverdue` po progu oraz pusty SLA gdy brak otwartych incydentow.
- tests/Alarm112.Game.UI.Tests/CriticalIncidentClockTests.cs +3 fakty `AdoptServerSla` (8 -> 11); tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs +6 faktow SLA (helper `SlaSnap`: value/default/rise/fall/brak remaining/empty); tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs +5 faktow `SlaText` i clampu.
- Baza po v59: Api.Tests 424 -> 441/441, UI.Tests 213 -> 227/227.

**Weryfikacja**
- `dotnet test tests/Alarm112.Api.Tests` = 441/441; `dotnet test tests/Alarm112.Game.UI.Tests` = 227/227; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen.

---
## [v58] - 2026-11-12 - Cisnienie miasta: polityka serwera -> drut -> HUD i audio (autorytet CityPressurePolicy)

**Zmieniono (backend / autorytet domeny)**
- src/Alarm112.Contracts/RoundStateDto.cs:15-18 - pola `CityPressure` (int) i `CityPressureBand` (string, default `pressure.stable`) jako opcjonalne, wiec starszy klient nie pada na nowym drucie. Komentarz wskazuje autorytet (`CityPressurePolicy`, docs/gameplay/37) i konsumentow (HUD + audio adaptacyjne, docs/audio/03).
- src/Alarm112.Application/Services/CityPressurePolicy.cs - NOWA polityka: `CityPressureWeights` (perOpenIncident 6, perHighIncident 4, perCriticalIncident 9, noAvailableUnits 18, perUnavailableUnit 2, perCriticalAlert 5, perHighAlert 3, alertCap 12), `Sanitize()` z clampem kazdej wagi 0-40, `Evaluate(...)` z `SessionSnapshotDto` oraz `BandKey(int)`.
- Progi bandu zostaly ZREKONCILIOWANE z content bundle: `ElevatedAt` 25, `CriticalAt` 50, `CollapseAt` 80, a `BandKey` to < 25 stable, < 50 elevated, < 80 critical, >= 80 collapse_risk. Wczesniejsza proba v58 brala progi 20/45/70 z docs/audio/03, czyli rozjezdzala sie z data/content/city-pressure-runtime.v1.json (stable 0-24, elevated 25-49, critical 50-79, collapse_risk 80-100). Naprawiony zostal tez off-by-one: `<= CollapseAt` wypychalo 80 do bandu `critical`, a content mowi ze 80 to `collapse_risk`.
- Progi muzyki 20/45/70 zostaja w `AdaptiveMusicDirector` jako osobna oś: muzyka ma narastac wczesniej niz badge HUDa. To swiadome rozdzielenie dwoch osi, nie blad.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:120 i :134-135 - `GetRoundStateAsync` liczy cisnienie z pelnego snapshotu sesji i dokleja `BandKey`; sciezka demo (:215-216) zwraca `DemoCityPressure` 57 = band critical.
- data/config/city_pressure_rules.json - wagi jako wrapper `{"cityPressure": {...}}`, czytanie przez `IContentBundleLoader` z cache i fail-safe (IOException | InvalidOperationException | JsonException = defaults MVP). Pole `_docs` opisuje teraz dwie osie progow (25/50/80 HUD, 20/45/70 muzyka).

**Zmieniono (klient / prezentacja + audio)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:17,29 - `RoundWireSnapshot.CityPressure` i `CityPressureBand`; `RoundWireBridge` (line 94) trzyma wartosc i band, `PressureRank` (line 118) to elevated 1, critical 2, collapse_risk 3, rest 0.
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:177-191 - debounce po rangu bandu: rising edge (< 2 -> >= 2) doklada na feed `ObjectiveTracker` wpis `Critical` z `RefId` = `city-pressure`, falling edge (>= 2 -> < 2) wpis `Low` z tym samym `RefId`. Skoki w obrebie jednego pasma nie zasypuja HUDa.
- client-stride/Alarm112.Game/Scripts/Session/CriticalIncidentClock.cs - NOWY zegar przyblizenia SLA: `DefaultSlaSeconds` 75 (konstruktor klampuje < 1 do 75), `Track(id, priority, nowUtc)` liczy tylko priorytety krytyczne (OrdinalIgnoreCase, pierwszy czas otwarcia zostaje), `Close` i `Reset` kasuja, `IsOverdue(nowUtc)` true przy >= SLA.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:64-69 - `CityPressure`, `CityPressureBand` i `CriticalIncidentOverdue` jako odczyt z mostka drutu; :167 wpija `dto.CityPressure` i `dto.CityPressureBand` w `RoundWireSnapshot`.
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:54-57 - `SetCityPressure(int, string?)` klampuje 0-100, pusty band to `pressure.stable`, `CityPressureText` = `MIASTO: <etykieta> <wartosc>%`; nieznany band dostaje etykiety `STABILNE`, ale sam band zostaje w modelu.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:165 i :187-208 - `SyncCityPressure()` + `PressureAccent(band)` (collapse_risk i critical czerwony, elevated pomaranczowy, reszta cyan); :448 badge w linii `03 JEDNOSTKI`; :168 i :217 `ApplyMusicForState()` wola `AudioCoordinator.ApplyRuntime(cityPressure, criticalIncidentOverdue, roundEnded)`. Usuniety zostal nieaktualny komentarz o punkcie integracji cisnienia (cisnienie idzie juz drutem).

**Testy**
- tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs - 13 faktow: skladniki cisnienia, `Sanitize`, alert cap, fail-safe configu, `BandKey_MapsThresholdsToReferenceBands` z granicami 24/25, 49/50, 79/80 oraz NOWY `BandThresholds_MatchCityPressureRuntimeContent` (parytet: przejscie 0-100 po tabeli bandow z data/content/city-pressure-runtime.v1.json).
- NOWE tests/Alarm112.Game.UI.Tests/CriticalIncidentClockTests.cs (8 faktow: ponizej SLA false, rowno SLA true, priorytet case-insensitive i zachowanie pierwszego czasu otwarcia, niekrytyczne ignorowane, downgrade kasuje, `Close`/`Reset`, niestandardowe SLA z clampem, pusty id to no-op).
- tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs - +5 faktow cisnienia (helper `PressureSnap`): band i wartosc z drutu, default `0` / `pressure.stable`, pusty band = `pressure.stable`, rise do critical = jeden wpis `Critical` z `RefId` `city-pressure`, fall critical -> elevated = dwa wpisy z `Low` na drugim.
- NOWE tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs (5 faktow: default `MIASTO: STABILNE 0%`, bandy -> etykiety `STABILNE / PODWYZSZONE / KRYTYCZNE / KRYSYS`, nieznany band = etykieta `STABILNE` przy zachowanym bandzie, band null = `pressure.stable`, clamp -5 -> 0 i 140 -> 100) oraz tests/Alarm112.Game.UI.Tests/AudioClientWiringTests.cs (1 fakt: `LiveRouteRenderer.SetMission` + `SetCityPressure(10/30/80)` -> `MusicCue.IdleShift / BusyShift / Crisis`).
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj - +4 wpisy `Compile Include` (CriticalIncidentClock.cs, RoundWireModel.cs, ShiftHudModel.cs, LiveRouteRenderer.cs); suite UI 194 -> 213/213, Api.Tests 423 -> 424/424.

**Weryfikacja**
- `dotnet test tests/Alarm112.Api.Tests` = 424/424; `dotnet test tests/Alarm112.Game.UI.Tests` = 213/213; `dotnet build Alarm112.sln -c Debug` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen.

---

## [v57] - 2026-11-12 - Mostek Stride.Audio i mikser muzyki w czasie (domkniecie punktu integracji z V52)

**Zmieniono (klient / prezentacja + warstwa klienta engine-free)**
- client-stride/Alarm112.Windows/StrideAudioBridge.cs - NOWY mostek `IAudioBridge` (PlaySfx/SwitchMusic/StopAll) na `Stride.Audio`, budowany z `AudioMixController`. Bedy muzyczne trzymane jako `SoundInstance` w slowniku `_voices` per cue id: `SwitchMusic` odpala nowy bed i rampuje stary, `Advance(ms)` przepisuje gainy z miksera i wygasza skonczone bedy, `PlaySfx` ustawia duck i status (polyphony SFX to osobny krok), `StopAll` zatrzymuje wszystko. Styl repo (zero `catch`): `Content.Load<Sound>` jest strzezone przez `AudioAssetManifest.ResolveExisting`, wiec brak pliku daje cicha sciezke i log zamiast wyjatku w renderze. Klasa ma `[SupportedOSPlatform("windows7.0")]`, czyli bez CA1416.
- client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs - mikser liczacy czas: dwa beds (biezacy + przechodzacy) i crossfade w `Advance(elapsedMs)` z ramp `AudioCue.FadeInMs`/`FadeOutMs` (docs/audio/09: fade in 250-600 ms, fade out 200-500 ms). Ducking liczony z `MixPriority` (docs/audio/03): priorytety 1-3 latchuja duck, 4-5 nie przeszkadzaja miksowi; glebokosc ma tylko `CriticalAlert` = 0.5623 liniowo = -5 dB (docs/audio/22 to jedyne zrodlo liczby), pasma 2-3 latchuja sie bez glebokosci do czasu realnych assetow mixu. `DefaultDuckHoldMs` 1200 ms i `MaxStepMs` 250 ms sa parametrami do balainsu (docs/audio nie podaje liczby), `SetMasterGain` klampuje 0-1 (mute = 0 zgodnie z docs/audio/47), `StopAll` kasuje beds, gainy i duck.
- client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs - manifest 11 id muzyki i 12 id SFX z tabel z V52, kandydaci `.wav`, `.ogg`, `.mp3` w `Assets/Audio`, `ResolveExisting`/`IsMissing`/`MissingCueIds` jako raport brakow (AGENTS.md pkt 7: stub + oznaczony punkt integracji). Inicjalizacja pety muzyki przez `new List<string>`, bo inicjator kolekcji na polu typu `IReadOnlyList<string>` to blad CS0622.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs - wpiecie zycia audio w render: `AudioMixController` + `StrideAudioBridge` + `AudioCoordinator` tworzone w `LoadContent`; w `Update` kolejnosc to `ApplyMusicForState()`, potem `_bridge.Advance(elapsedMs)`, potem `_hud.Tick`; `UnloadContent` zatrzymuje i zeruje mostek. Menu dostaje cue z `MenuMusicDirector.Evaluate(...)` (coop lobby = stan `CoopSelect`, raport = `Report`), wejscie w aktywny dyzur grze `SfxCueTable.SystemLoadRise`, a `ApplyRuntime` jest wywolane z `cityPressure: 0` jako oznaczony punkt integracji cisnienia miasta.

**Testy**
- tests/Alarm112.Game.UI.Tests/AudioMixControllerTests.cs - NOWY, 19 faktow: dwa beds i flaga transition, gainy 0/1 w fazach rampy, crossfade po `Advance`, duck -5 dB pod krytycznym alarmem, priorytety 2-3 latchuja duck bez glebokosci (dispatch), priorytet 5 (ambience) zostawia miks nietkniety, stop marker, `StopAll`, clamp kroku czasu, `SetMasterGain` z mute, kontrakt `IAudioBridge`, `HasCriticalRoute`, manifest (11 id muzyki / 12 id SFX, `ResolveExisting`, `MissingCueIds`, fallback formatow). Asercja sciezki manifestu przez `Path.GetFullPath`, bo `Path.Combine(root, "Assets/Audio", name)` daje mieszane separatorki.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj - +2 wpisy `Compile Include` (AudioMixController.cs, AudioAssetManifest.cs); suite UI 175 -> 194/194.

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow / 0 ostrzezen i to samo w `-c Release`; `dotnet build Alarm112.sln -c Debug` = 0 bledow / 0 ostrzezen; `dotnet test tests/Alarm112.Game.UI.Tests` = 194/194; `dotnet test tests/Alarm112.Api.Tests` = 405/405 bez regresji.
- Behawioralnie: render Stride ma zycie audio (muzyka menu, sting wejscia w dyzur, ducking w czasie), ale w repo nie ma assetow `client-stride/Alarm112.Windows/Assets/Audio/*.wav|.ogg|.mp3`, wiec mostek gra status zamiast dzwieku i `AudioAssetManifest.MissingCueIds` zwraca wszystkie 23 id. Punkty integracji (asset pack Stride dla audio, cisnienie miasta w `ApplyRuntime`, polyphony SFX, mute/master gain z panelu, wibracje) zebrane w `docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md`.

---

## [v56] - 2026-11-12 - Pacing akcji bota (cooldownMs profilu) + szybszy cykl BotTick

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- src/Alarm112.Application/Services/BotDirector.cs - `cooldownMs` z `data/config/bot_profiles.json` przestalo byc parametrem martwym. Po gate'cie okna ochronnego (`bot:protected:*`) dochodzi gate cooldownu: klucz `bot:cooldown:{sessionId}:{role}` w `IDistributedCacheService`, jezeli istnieje to rola jest pomijana w tym ticku. Klucz zapisywany jest dopiero po zaakceptowaniu akcji przez `SessionService` (po `_log.AppendAsync`), wiec pacing liczy sie od realnie wykonanej akcji. Helper `ApplyRoleCooldownAsync`: `cooldownMs = 0` oznacza brak pacingu (brak klucza), wartosci spoza zakresu panelu admina sa klampowane do 100-60000 ms (panel waliduje ten zakres, ale plik configu moze go lamac). Cooldown jest per sesja i per rola - inne role i inne sesje graja w tym samym ticku.
- src/Alarm112.Application/Services/BotTickHostedService.cs - cykl hosta zamiast 5 s tyka co 2 s, a leader-lock ma TTL 1,5 s (krotsze okno rezygnacji przy przejeciu przywodztwa). Dotychczasowe cooldowny w profilach (1100-2500 ms) przy tiku 5 s byly calkowicie niewidoczne. Minimalny odstep miedzy akcjami roli = okno hosta (2 s), realny odstep = najmniejsza wielokrotnosc okna nie mniejsza niz cooldownMs. Zgodne z `docs/01_ARCHITEKTURA_AKTUALNA.md`, ktora juz wczesniej mowila o 2 s.

**Testy**
- tests/Alarm112.Api.Tests/BotDirectorTests.cs - +5 testow: cooldown blokuje druga akcje tej samej roli; cooldown jest per rola (CallOperator i Dispatcher graja w jednym ticku); cooldown jest per sesja (druga sesja gra normalnie); `cooldownMs = 0` wylacza pacing; `cooldownMs` ponizej zakresu panelu nadal pace role (clamp do 100 ms). Helper `CreateBotDirectorWithProfileJson` wykorzystany ponownie + stale `LongCooldownProfileJson` i helper `SavePendingDispatchSession`. Test `ExecuteBotTick_SecondCallAfterDispatch_ResolvesIncident` przemianowany na `ExecuteBotTick_SecondCallAfterCooldownExpires_ResolvesIncident` (odczyt logu po odczekaniu okna cooldownu, bo druga akcja tej samej roli jest swiadomie blokowana). BotDirectorTests 25 -> 30 faktow.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Debug` = 0 bledow; `dotnet test tests/Alarm112.Api.Tests` = 405/405; `dotnet test tests/Alarm112.Game.UI.Tests` = 175/175 nietkniety. Behawioralnie: przy domyslnych profilach role botowe graja rzadziej niz w V55 (conservative 4 s, balanced i aggressive 2 s), a dwie role moga grac rownolegle w tym samym ticku.

---

## [v55] - 2026-11-12 - Pasma riskTolerance w progach OpsBot i CrisisBot

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- src/Alarm112.Application/Services/BotDirector.cs - riskTolerance z data/config/bot_profiles.json przestalo byc parametrem martwym dla dwoch botow. Nowe helpery: ResolveRiskBand (pasmo Cautious ponizej 0.3 / Standard / Aggressive powyzej 0.7), BandAdjustedCrisisThreshold, OpsCriticalThreshold oraz private enum RiskBand. CrisisBot: prog aktywacji procedury kryzysowej zalezy teraz od stylu profilu i pasma (Cautious minimum 3, Aggressive 1, Standard = prog stylowy); OpsBot: progi koordynacji multi_critical 3/2/1 zamiast stalej 2. Modyfikator stabilizacji z V54 (+1) zostaje i laczy sie z pasmem. Profil bez riskTolerance = dotychczasowy prog stylowy, więc configy bez tego pola zachowuja stare decyzje.

**Testy**
- tests/Alarm112.Api.Tests/BotDirectorTests.cs - +5 testow pasm (CrisisBot niskie wysokie i brak pola, OpsBot niskie i wysokie) przez nowy helper CreateBotDirectorWithProfileJson (temp katalog z config/bot_profiles.json + JsonContentBundleLoader, sprzatanie Directory.Delete w finally). Api.Tests 395 -> 400/400; UI 175/175 nietkniety. Behawioralnie zmiana tylko dla profilow conservative (OpsBot 2->3) i aggressive (OpsBot 2->1).

---

## [v54] - 2026-11-12 - Tryb stabilizacji slabszej sesji coop w BotDirectorze

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- src/Alarm112.Application/Services/BotDirector.cs - wprowadzony tryb stabilizacji (reguly docs/ai/06 reg.5 i docs/gameplay/07 reg.4): helper IsStabilizationMode (co najmniej polowa ról bez gracza i minimum 2 role offline - dolny prog zostawia zwykly takeover przy jednym rozlaczeniu), liczony per rola przy kazdym ticku (snapshot ponownie odczytywany). Flaga stabilizing przeplywa CreateBotAction -> CreateCrisisBotAction: prog aktywacji procedury kryzysowej rosnie o 1 (aggressive 1->2, balanced 2->3, conservative 3->4), a przy >=3 rolach botowych CrisisBot zamiast eskalacyjnego crisis_activate(high_bot_backfill_alert) zapisuje koordynacyjny marker coordinate(signal=stabilization_hold) - alert informacyjny, bez zmiany statusow incydentow. Stary alarm pozostaje osiagalny dla sesji, w ktorych boty sa mniejszoscia rol.

**Testy**
- 	ests/Alarm112.Api.Tests/BotDirectorTests.cs +3: CrisisBot_ThresholdMet_WithHumanMajority_ActivatesProtocol (wiekszosc graczy -> mass_fire_protocol), CrisisBot_ThresholdMet_WithBotMajority_StabilizesInsteadOfEscalating (3/4 ról botowych -> stabilization_hold bez eskalacji i bez backfill alertu), CrisisBot_BotMajority_AboveRaisedThreshold_StillActivatesProtocol (stabilizacja nie paralyzuje: 5 criticali > conservative+1). Test CrisisBot_ThreeBotRoles_IssuesHighBotBackfillAlert przemianowany na CrisisBot_ThreeBotRoles_StabilizesInsteadOfEscalating (asercje: brak high_bot_backfill_alert, presence stabilization_hold). Api.Tests 392 -> 395/395.

**Weryfikacja**
- dotnet build Alarm112.sln = 0/0; dotnet test tests/Alarm112.Api.Tests = 395/395; dotnet test tests/Alarm112.Game.UI.Tests = 175/175 (bez regresji).

**Dokumentacja**
- docs/PLAN-DOKONCZENIA-PROJEKTU.md (sekcja v54), docs/FILE_INDEX.md (V54 additions), docs/11_POSTEP_PRAC.md (Sesja 43), docs/ai/06_OFFLINE_AND_MISSING_PLAYER_FILL.md (implementacja reg.5), docs/ai/BOT_POLICIES.md (progi CrisisBot + marker stabilizacji), docs/ai/BOT_TUNING.md (stabilizacja niekonfigurowalna), docs/gameplay/07_INCIDENT_CHAINS_AND_DIRECTOR_RULES.md (implementacja reg.4).
---

## [v53] - 2026-11-12 - Wspoldzielone zrodlo riskTolerance dla risk gate'a shared actions

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- `src/Alarm112.Application/Services/SharedActionCoordinator.cs` - risk gate shared actions pobiera tolerancje ryzyka z tego samego zrodla co `BotDirector` (`data/config/bot_profiles.json` przez `IContentBundleLoader`), zamiast stale zahardkodowanej listy. Konstruktor dostaje opcjonalny `IContentBundleLoader configLoader` (ostatni parametr). `ResolveRiskTolerancesAsync`: jawna `botRiskTolerances` (testy/multi-node) ma primat, nastepnie cache `_resolvedRiskTolerances`, nastepnie load z configu (filtr `0 < riskTolerance <= 1`), na koncu fallback `DefaultRiskTolerances` 0.25/0.5/0.8 przy braku/uszkodzeniu pliku (`IOException`/`InvalidOperationException`/`JsonException`). Odczyt konfigu poza lockiem sesji.
- DI: `IContentBundleLoader` jest singletonem (`src/Alarm112.Api/ServiceCollectionExtensions.cs:24`), kontener wstrzykuje loader do singletonu `SharedActionCoordinator` (`src/Alarm112.Api/ServiceCollectionExtensions.cs:108`) - sciezka config dziala w produkcji.

**Testy**
- `tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs` +3: `Submit_BotAssistAllowed_WhenConfigRiskToleranceAboveActionRisk` (config 0.95 -> cross-district 0.9 dozwolony; dyskryminator: zaden default 0.25/0.5/0.8 by nie dolcil), `Submit_BotAssistBlocked_WhenConfigRiskToleranceBelowActionRisk` (config 0.1 -> blokada), `Submit_FallsBackToDefaultRisk_WhenConfigFileMissing` (brak pliku -> fallback default + blokada bez crasha). Helpery `CreateWithConfigLoader`, `CreateTempConfigRoot`. Api.Tests 389 -> 392/392.

**Weryfikacja**
- `dotnet build Alarm112.sln` = 0/0; `dotnet test tests/Alarm112.Api.Tests` = 392/392; `dotnet test tests/Alarm112.Game.UI.Tests` = 175/175 (bez regresji).

**Dokumentacja**
- `docs/PLAN-DOKONCZENIA-PROJEKTU.md` (FIX stale w Audycie + sekcja v53), `docs/FILE_INDEX.md` (V53 additions), `docs/11_POSTEP_PRAC.md` (Sesja 42), `docs/gameplay/16_SHARED_COOP_ACTIONS_AND_CONFIRMATIONS.md` (config-back riskTolerance).
## [v52] - 2026-11-12 - Warstwa audio klienta Stride (adaptive music + SFX, engine-free, stuby)

**Dodano (klient / UI / gameplay - engine-free, testowalne headless)**
- client-stride/Alarm112.Game/Scripts/Audio/AudioCue.cs - model cue (AudioKind, MixPriority 1..5 wg docs/audio/03, record AudioCue z fade'ami + pomocnicze Loop/Sting/StopMarker).
- client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs - idy petak muzycznych (MusicCue wg docs/audio/01 + docs/audio/09) oraz tabela SFX (SfxCueTable: critical 3-tonowy alarm + wibracja, role.lost, blackout, timer.last_minute, bot.takeover/reconnect, medium/arrival/closed/load_rise) wg docs/audio/02.
- client-stride/Alarm112.Game/Scripts/Audio/AudioBridge.cs - IAudioBridge (PlaySfx/SwitchMusic/StopAll) + AudioStub kolejkujacy AudioRequest (AGENTS.md pkt 7: stub gdy brak assetow; punkt integracji = StrideHudRenderSystem.cs).
- client-stride/Alarm112.Game/Scripts/Audio/AdaptiveMusicDirector.cs - stan runtime wg docs/audio/03 (calm<20, rising 20-45, overload 45-70, crisis>70 LUB critical overdue, end_report).
- client-stride/Alarm112.Game/Scripts/Audio/MenuMusicDirector.cs - stan menu wg docs/audio/07 + docs/audio/09 (coop lobby tylko przy 2+ realnych graczach; reward reveal + crisis preview jako stingi).
- client-stride/Alarm112.Game/Scripts/Audio/AudioCoordinator.cs - fasada UI/Stride: dedup pety muzycznej, Trigger SFX (false dla nieznanego klucza), StopAll resetujacy biezacy bed.

**Zmieniono (klient / prezentacja - punkt integracji)**
- client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs - HasCriticalRoute (prowizja "critical incident overdue"), AudioMusicCueId() (muzyka adaptacyjna z CityPressure + Outcome), AudioSfxCueId() (sygnal ostatniej minuty timera); adnotacja "AudioStub pending" zrealizowana logika cue.
- client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs - MusicCueId() (petla menu/lobbii/debriefingu wg stanu flow).
- Render Stride (client-stride/Alarm112.Windows/StrideHudRenderSystem.cs) swiadomie NIE podlaczony w tym kroku - interfejs gotowy, podlaczenie mostka Stride.Audio to osobny krok.

**Testy**
- tests/Alarm112.Game.UI.Tests: AdaptiveMusicDirectorTests (11) + MenuMusicDirectorTests (8) + AudioRoutingTests (6) + AudioClientWiringTests (3) = 28 nowych; suite UI 175/175 (147 baseline + 28).

**Weryfikacja**
- dotnet build Alarm112.sln = 0 bledow / 0 ostrzezen (Game SDK globuje Scripts/Audio).
- dotnet test Alarm112.Game.UI.Tests = 175/175.
- dotnet test Alarm112.Api.Tests (Release) = 389/389 - brak regresji (audio nie rusza backendu).

## [v51c] - 2026-11-12 - Risk gate bota z riskTolerance profilu + host tla emitujacy shared-action.expired

**Dodano (backend / siec)**
- src/Alarm112.Api/Services/ExpiredActionSweepHostedService.cs - BackgroundService (tick 3 s) pod leader-lockiem (klucz sharedactionexpired:leader, TTL 2 s): co tick pobiera kolejke (GetQueueAsync wymiata i zapisuje expired) i oglosza jednorazowo envelope session.shared-action.expired (kanał session.envelope, senderRole=system, schemaVersion 1.0) do grupy SignalR sesji Active. Dedup per sesja (zestaw ogloszonych sharedActionId, przycinany gdy wpis znika z kolejki lub sesji). Bez stuzby locka (single-node/testy) dziala zawsze; lock zajety => tick pominiecy; blad akwizycji/sklepu/sesji => log + kontynuacja bez wylotu petli. Publiczne AnnounceExpiredAsync(sendAsync, ct) + AnnounceAsync/WithLeaderLockAsync testowalne poza SignalR.

**Zmieniono (backend / gameplay)**
- src/Alarm112.Application/Services/SharedActionCoordinator.cs - risk gate bota zamiast stalej whitelist typow akcji: statyczna mapa ryzyka ActionTypeRisk (lock.high-priority-lane 0.2, escalate.major-incident 0.5, reallocate.cross-district 0.9; typ poza mapa = double.MaxValue = zawsze zablokowany). Profil sesji wybierany stabilnie identycznie jak w BotDirector (StableBotProfileSelector.GetIndex(sessionId, N)); asysta dozwolona gdy ryzyko <= riskTolerance profilu. Konstruktor przyjmuje opcjonalny botRiskTolerances (kolejnosc jak data/config/bot_profiles.json: conservative 0.25, balanced 0.5, aggressive 0.8); DI uzycie domyslnych. Reason kod: bot-assist.blocked.risk-profile.
- src/Alarm112.Api/ServiceCollectionExtensions.cs:166 - rejestracja ExpiredActionSweepHostedService obok RoundStateBroadcastHostedService.

**Testy**
- tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs - helper CreateWithTolerances + 3 testy progu: low-risk (lock 0.2) dozwolony przy conservative 0.25; escalate 0.5 zablokowany przy conservative 0.25; reallocate.cross-district 0.9 zablokowany nawet przy aggressive 0.8 (docs/gameplay/17). Test Submit_BotAssistBlocked_WhenRoleOnline przerobiony na typ lock.high-priority-lane (przechodzi risk gate, dochodzi do role-online).
- tests/Alarm112.Api.Tests/ExpiredActionSweepHostedServiceTests.cs - 4 testy: expired ogloszony raz + dedup w kolejnych tickach; sesja nie-Active pominiecia; nie-lider pominiecia; lider oglosza.

**Weryfikacja**
- dotnet build Alarm112.sln = 0 bledow / 0 ostrzezen.
- dotnet test Alarm112.Api.Tests = 389/389 (382 baseline + 3 progu ryzyka + 4 expired host).

## [v51] - 2026-11-12 - Multi-node: bezstanowy koordynator kolejki shared actions (Redis state + lock per sesja)

**Dodano (backend / siec)**
- src/Alarm112.Application/Interfaces/ISharedActionStateStore.cs - kontrakt magazynu kolejki shared actions per sesja (LoadSessionAsync / SaveSessionAsync z TTL-retencja).
- src/Alarm112.Infrastructure/Cache/InMemorySharedActionStateStore.cs - implementacja dev/test/single-node (ConcurrentDictionary, ExpiresAt = UtcNow + ttl, pusta kolejka usuwa klucz).
- src/Alarm112.Infrastructure/Cache/RedisSharedActionStateStore.cs - implementacja multi-node przez StackExchange.Redis (IDatabase), klucz sharedactions:state:{sessionId}, snapshot JSON, TTL = najdalszy termin wpisu.

**Zmieniono (backend / siec)**
- src/Alarm112.Application/Interfaces/ISharedActionCoordinator.cs i src/Alarm112.Application/Services/SharedActionCoordinator.cs - koordynator bezstanowy: SubmitAsync/GetQueueAsync/CountAwaitingAckAsync (wczesniej synchroniczne Submit/GetQueue/CountAwaitingAck). Stan kolejki nie mieszka w słowniku singletona, lecz w ISharedActionStateStore; kazda mutacja per sesja serializowana semaforem lokalnym plus opcjonalnym IDistributedLockService (klucz sharedactions:{sessionId}, TTL 10 s, czas czekania 5 s). Sweep leniwy zachowany; semantyka timeline/timeout/bot-assist 1:1 z v49.
- src/Alarm112.Application/Services/OperationsBoardService.cs:69,74 - wywolania SubmitAsync/GetQueueAsync (Task.FromResult usuniete).
- src/Alarm112.Application/Services/RoundRuntimeService.cs:81 - GetRoundStateAsync jako async; licznik SharedActionsAwaitingAck przez await CountAwaitingAckAsync (fallback 0 gdy brak koordynatora).
- src/Alarm112.Api/ServiceCollectionExtensions.cs:104-108 - rejestracja ISharedActionStateStore (Redis gdy Redis:Url/REDIS_URL, w przeciwnym razie InMemory).

**Testy**
- tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs - przepisane na async, ctor z InMemorySharedActionStateStore (10 testow).
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs - test AwaitAck uzupelniony o ISharedActionStateStore i SubmitAsync.

**Weryfikacja**
- dotnet build Alarm112.sln = 0 bledow / 0 ostrzezen.
- dotnet test Alarm112.Api.Tests = 382/382 (378 baseline + 4 nowe dwuwezlowe jednostkowe). Projekt Alarm112.Api.IntegrationTests kompiluje sie 0/0; testy Postgres i Redis odpala wytacznie CI (brama srodowiskowa).
- tests/Alarm112.Api.Tests/SharedActionCoordinatorMultiNodeTests.cs - 4 testy dwuwezlowe (dwa SharedActionCoordinator na wspoldzielonym InMemorySharedActionStateStore + InMemoryDistributedLockService): widocznosc submit A->B, resolve z acka na B widziany przez A, idempotentny retry z B, konflikt z B widziany przez A.
- tests/Alarm112.Api.IntegrationTests/RedisSharedActionMultiNodeIntegrationTests.cs - 4 testy dwuwezlowe na prawdziwym Rediszie; brama srodowiskowa ALARM112_TEST_REDIS (wzor ALARM112_TEST_POSTGRES), uruchamia sie tylko w CI.
- .github/workflows/ci.yml - job postgres-integration (id bez zmian, potrzebny w needs) dostal serwis redis:7-alpine (healthcheck redis-cli ping) + env ALARM112_TEST_REDIS; ten sam job odpala cala suite IntegrationTests (Postgres + Redis).

**Pozostaje (v51c, swiadomie poza biezacym zakresem)**
- V51c: host tla emitujacy jawny envelope shared-action.expired (sweep leniwy juz utrzymuje AwaitingAck) oraz risk gate bota liczony z riskTolerance profilu (data/config/bot_profiles.json) zamiast stalej whitelist.

---

## [v50] - 2026-11-12 - Multi-node: leader-lock broadcastu stanu rund + rewokacja biletow AdminWeb w Rediszie

**Dodano (backend / siec)**
- src/Alarm112.Api/Services/RoundStateBroadcastHostedService.cs - opcjonalna zaleznosc IDistributedLockService (ostatni parametr primary konstruktora, dotychczasowe wywolania 4-arg pozostaja kompaktowalne) oraz publiczny helper WithLeaderLockAsync(workAsync, ct). Klucz locka roundstate:leader, TTL 2 s (krotszy niz interval 3 s). Brak zarejestrowanej stuzby locka (single-node, testy) => praca zawsze; lock zajęty przez inny wezel => tick pominiecy; blad akwizycji => log blad + pominiecie ticka bez wylotu watka tla; OperationCanceledException przy shutdown => rzucana dalej.
- src/Alarm112.AdminWeb/Services/AdminSessionRevocationStores.cs - kontrakt IAdminSessionRevocationStore (Revoke / IsRevoked) i factory AdminSessionRevocationStores.Create(IConfiguration, ILogger): Redis gdy Redis:Url albo REDIS_URL (AbortOnConnectFail=false, ConnectTimeout i SyncTimeout 3000 ms), w przeciwnym razie i przy bladach store lokalny. CompositeAdminSessionRevocationStore zapisuje lokalnie oraz do store udostepnionego (blad Redisa nie blokuje logoutu), IsRevoked najpierw lokalnie potem udostepnie. RedisAdminSessionRevocationStore: klucz adminweb:revoked:<sha256 biletu>, TTL = czas do naturalnego wygasniecia biletu.
- tests/Alarm112.Api.Tests/RoundStateBroadcastHostedServiceTests.cs - 3 nowe testy: inny wezel trzyma leader-lock (tick pominiecy, brak nadanego stanu), leader nadaje i uwalnia lock, blad locka nie wywala tla. Razem 6 testow w klasie (fake IDistributedLockService + FakeReleaser).

**Zmieniono (backend / AdminWeb)**
- src/Alarm112.AdminWeb/Services/AdminSessionTicket.cs:44 - publiczny statyczny TryReadFutureExpiry(ticket, out DateTimeOffset) jako wspolne parsowanie formatu <unix expiry>.<signature>.
- src/Alarm112.AdminWeb/Services/AdminSessionRevocationTracker.cs - implementuje IAdminSessionRevocationStore, parsowanie biletu przez AdminSessionTicket.TryReadFutureExpiry (wlasna prywatna metoda usunieta).
- src/Alarm112.AdminWeb/Endpoints/LoginEndpoints.cs:29 - zaleznosc IAdminSessionRevocationStore zamiast konkretnej klasy trackera.
- src/Alarm112.AdminWeb/Program.cs - store tworzony przez AdminSessionRevocationStores.Create po builder.Build() (konfiguracja Redis:Url w appsettings albo REDIS_URL); wczesniejsza bezposrednia deklaracja AdminSessionRevocationTracker usunieta.
- src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj - StackExchange.Redis 2.9.32 (dokladnie ta sama wersja co Alarm112.Api).

**Weryfikacja**
- dotnet build Alarm112.sln -c Release = 0 bledow / 0 ostrzezen; src/Alarm112.AdminWeb 0/0; client-stride/Alarm112.Windows 0/0.
- dotnet test: Alarm112.Api.Tests 378/378 (375 + 3 nowe), Alarm112.Game.UI.Tests 147/147.
- E2E Playwright lokalnie: tests/api/ 82/82 i tests/admin/ 57/57 = 139/139 na Chromium; login.spec.ts (12 testow logowania, biletu i rewokacji) przeszedl przeciw AdminWeb z composite store bez skonfigurowanego Redisa.

**Pozostaje (swiadomie poza zakresem v50)**
- Lock kolejki shared actions pozostaje in-memory (src/Alarm112.Application/Services/SharedActionCoordinator.cs, calkowicie synchroniczny gate + Dictionary). docs/network/08 wprost dopuszcza to jako uproszczenie MVP; przejscie na Redis zmieniloby sygnatury na async i wymagaloby lockow per incydent, co rusza endpointy i okolo 12 testow.
- Risk gate bota: risk tolerance z profilu (data/config/bot_profiles.json) zamiast whitelist typow akcji.
- Envelope expired emitowany przez hosta tla zamiast sweepa leniwego.

## [v49] - 2026-11-11 - Kolejka potwierdzen shared actions (coop locks/acks) + odczyt kolejki z API

**Dodano (backend / siec)**
- src/Alarm112.Contracts/SharedActionQueueDto.cs - kontrakt kolejki potwierdzen: SharedActionQueueItemDto (sharedActionId, incidentId, requiredRole, state, requestedByRole, accepted, isBot, duplicate, requestedAtUnixSeconds, expiresAtUnixSeconds, secondsRemaining, reasons, timeline) oraz SharedActionQueueDto (sessionId, awaitingAck, resolved, conflict, expired, items, timeline).
- src/Alarm112.Application/Interfaces/ISharedActionCoordinator.cs - Submit / GetQueue / CountAwaitingAck.
- src/Alarm112.Application/Services/SharedActionCoordinator.cs - kolejka potwierdzen zgodna z docs/network/08: lock in-memory per sharedActionId, stany pending/resolved/conflict/expired, timeout domyslny 20 s (cap 45 s), retencja zaktualizowanych 120 s, sweep leniwy (bez hosta tla), konflikt = inny pending na tym samym incidentId, retry idempotentny oznaczany Duplicate=true, timeline per sharedActionId.
- Risk gate bota w wariancie MVP (whitelist typow akcji): kody bot-assist.blocked.risk-profile, bot-assist.blocked.role-online, bot-assist.role-offline, bot-assist.role-empty. Przy okazji naprawiony martwy warunek HasClaimedHuman (nigdzie nieustawiany) zastapiony przez HasHumanClaimed liczone z IConnectionRegistry.
- src/Alarm112.Api/Endpoints/SessionEndpoints.cs - GET /api/sessions/{sessionId}/shared-actions (odczyt kolejki, autoryzacja odczytu sesji jak pozostale GET-y).
- tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs - 10 testow (pending, resolved, konflikt na tym samym incydencie, wygaśniecie po timeout, retencja, retry idempotentny, gate bota role-online/role-empty/whitelist, licznik awaiting-ack, timeline).
- tests/Alarm112.Api.Tests/SharedActionEndpointTests.cs - 2 testy HTTP: POST zwraca envelope per stan, GET zwraca kolejke.

**Zmieniono (backend / siec)**
- src/Alarm112.Api/Endpoints/SessionEndpoints.cs - POST /api/sessions/{sessionId}/shared-actions zwraca envelope dobrany do ResultCode: session.shared-action.resolved | rejected (konflikt i role-not-required) | expired | pending; payload rozszerzony o Duplicate.
- src/Alarm112.Contracts/SharedActionAckDto.cs - nowe pole Duplicate (idempotentny retry nie tworzy drugiego locka).
- src/Alarm112.Contracts/RoundStateDto.cs - nowe pole SharedActionsAwaitingAck (licznik akcji coop oczekujacych na potwierdzenie), obok istniejacego SharedActionsPending.
- src/Alarm112.Application/Interfaces/IOperationsBoardService.cs oraz Services/OperationsBoardService.cs - delegacja GetSharedActionQueueAsync do koordynatora.
- src/Alarm112.Application/Services/RoundRuntimeService.cs - opcjonalna zaleznosc ISharedActionCoordinator; SharedActionsAwaitingAck = CountAwaitingAck(sessionId). SharedActionsPending zostawiony bez zmian (licznik otwartych incydentow krytycznych, v43) - oba pola sa teraz osobne, bo to dwa rozne sygnaly UI.
- src/Alarm112.Api/ServiceCollectionExtensions.cs - rejestracja ISharedActionCoordinator jako singleton przed IRoundRuntimeService.

**Zmieniono (klient Stride)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs - RoundWireSnapshot + SharedActionsAwaitingAck; sygnal wspolnych akcji dla feedu rise/fall = SharedActionsPending + SharedActionsAwaitingAck, tak aby push i pull dawaly ten sam przebieg.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs - mapowanie DTO -> snapshot przenosi SharedActionsAwaitingAck.

**Zweryfikowano**
- dotnet build Alarm112.sln: 0 bledow / 0 ostrzezen (TreatWarningsAsErrors).
- Alarm112.Api.Tests: 375/375 (baseline 362 + 10 koordynator + 2 endpointy).
- Alarm112.Game.UI.Tests: 147/147 (baseline 146 + 1 test SharedActionsAwaitingAck_RaisesAndClearsCombinedSignal).
- client-stride/Alarm112.Windows build Release: 0 bledow / 0 ostrzezen.
- E2E bez zmian w flow; baseline 139/139 (82 api + 57 admin) utrzymany jako referencja.

**Pozostaje (follow-up)**
- Leader-lock / Redis dla locka shared actions przy wielu wezlach sesji (docs/PLAN-DOKONCZENIA-PROJEKTU.md pkt 3).
- Risk gate bota liczony z risk tolerance profilu (data/config/bot_profiles.json) zamiast whitelist typow akcji.
- Wygaszanie timeoutow przez hosta tla albo broadcast envelope expired, zamiast tylko sweepa leniwego przy odczycie.

## [v48] - 2026-11-11 - Assety scen miasta: szesc presetow SVG 1080x1920, usuniete stuby *_STUB

**Dodano (content)**
- assets/art/placeholders/scene_city_evening.svg, scene_city_rain.svg, scene_city_winter.svg - zrodla SVG dla trzech brakujacych presetow z docs/art/27 (evening amber, heavy rain, winter fog), viewBox 0 0 1080 1920.
- tools/generate-scene-placeholder-svgs.cjs - proceduralny generator szesciu scen miasta: niebo z gradientem, daleki i bliski skyline, okna, budynki SHR/FIRE/POLICE, drogi, swiatla uprzywilejowane, warstwa pogody (deszcz, mgla, burza), winieta. Seed liczony z nazwy presetu, bez elementu <filter> (resvg go nie wspiera).

**Poprawiono (content)**
- assets/art/placeholders/scene_city_day.svg, scene_city_night.svg, scene_blackout.svg - viewBox 1024x1024 zastapiony przez 1080x1920. Wczesniej assety o nazwie 1080x1920 renderowaly sie jako 1080x1080, wiec nazwa byla niezgodna z docs/art/ASSET_NAMING.md i z pionem mobile (AGENTS.md: UI czytelne w pionie).
- tools/generate-placeholder-assets.ps1 - trzy nowe wpisy w $named (evening/rain/winter) oraz usuniecie bloku kopiujacego nearest-preset jako kopie *_STUB; .DESCRIPTION zaktualizowany.
- tools/render-svg.mjs - usuniecie BOM przed JSON.parse. PowerShell 5 Set-Content -Encoding UTF8 dodaje BOM, przez co render-svg.mjs wywolywal SyntaxError i caly pipeline padal pod ps5 (pwsh 7 dzialal).

**Usunieto (content)**
- Szesc martwych plikow art_scene_city_evening_1080x1920_amber_STUB.png, art_scene_city_rain_1080x1920_heavy_STUB.png, art_scene_city_winter_1080x1920_fog_STUB.png z assets/art/generated/ oraz z client-stride/Alarm112.Windows/Assets/Generated/.

**Zweryfikowano**
- assets/art/generated/assets.manifest.json: 99 wpisow, zero rekordow stub=true; wszystkie szesc scen 1080x1920 w stanach clear/amber/calm/heavy/fog/storm.
- Kopie w client-stride/Alarm112.Windows/Assets/Generated/ identyczne binarnie z assets/art/generated/.
- Podglad wizualny renderow (evening, rain, blackout, winter): kompozycja w pionie, warstwy i kolory zgodne z docs/art/27.
- Kod klienta, API i testy nie byly dotykalne: baseline Alarm112.Api.Tests 362/362 i Alarm112.Game.UI.Tests 146/146 bez regresji, build Windows 0 bledow / 0 ostrzezen.

---

## [v47] - 2026-11-11 - Formularz logowania AdminWeb (signed session cookie) + 12 testow e2e

**Dodano (kod)**
- src/Alarm112.AdminWeb/Endpoints/LoginEndpoints.cs - GET/POST /login i POST /logout. POST porownuje kredensy admina w sposob staly czasowo (SHA-256 + FixedTimeEquals), a next przechodzi przez SafeTarget (odrzuca //, odwrotny ukosnik i /login), więc brak open redirect.
- src/Alarm112.AdminWeb/Services/AdminSessionTicket.cs - bilet sesji w cookie: <unix expiry>.<hmac-sha256 base64url>, waznosc 8 h. AdminAuth:SessionSigningKey (min 32 znaki) nadaje waznosc biletom miedzy restartami i replikami; gdy nieustawiony, klucz jest wyprowadzany z kredensow admina.
- src/Alarm112.AdminWeb/Services/AdminSessionRevocationTracker.cs - lista rewindu biletow po logout (limit 4096 wpisow, auto-pruning przy zapisie i odczycie). Bilet pozostaje poprawny kryptograficznie do wygaśnięcia, dlatego logout zapamietuje go i odrzuca; bez tego podmieniony/stary cookie dalej logowal.
- src/Alarm112.AdminWeb/Templates/Login.html - formularz self-contained (karta do 420 px, inputy min 48 px i font 16 px pod telefony), meta robots noindex, ukryte next, blok bledu .login-error.
- src/Alarm112.AdminWeb/Program.cs - polityka limitera admin-login (30 POST / minute per IP) tylko dla POST /login; middleware akceptuje cookie biletu ORAZ Basic-Auth; IsBrowserHtmlRequest kieruje przegladarke na /login?next=, a sciezki /api/* zawsze dostaja 401 + WWW-Authenticate.
- src/Alarm112.AdminWeb/Templates/Dashboard.html - kontrolka logout w naglowku (form POST /logout); klucz i18n admin.nav.logout w siedmiu jezykach (wwwroot/js/i18n.js).

**Dodano (testy)**
- tests/e2e/tests/admin/login.spec.ts - 12 testow: formularz publiczny bez challenge, next tylko same-site, 302 na /login dla /admin (Accept: text/html), 401 + Basic dla /api/admin/*, bledne kredensy daja 401 bez cookie i z blokiem bledu, poprawne daja 302 + cookie httponly/samesite=lax, off-site next ignorowany, cookie uprawnia dashboard, logout rewinduje bilet (stary valor odrzucony), bilet podmieniony odrzucony, flow przegladarki oraz kontrolka logout.

**Zweryfikowano**
- dotnet build src/Alarm112.AdminWeb -c Release: 0 bledow / 0 ostrzezen (TreatWarningsAsErrors=true).
- E2E lokalnie na zywo: tests/api/ 82/82 PASS oraz tests/admin/ 57/57 PASS = 139/139 (Chromium, API 5080 + AdminWeb 5081).
- Smoke curl: /login 200; /admin (Accept: text/html) 302 => /login?next=%2Fadmin; /api/admin/sessions 401 + WWW-Authenticate niezaleznie od Accept.
- Brak zmian w API i kodzie dzielonym: baseline Api.Tests 362/362 i UI.Tests 146/146 bez regresji.

---

## [v46] - 2026-11-11 - Lokalny przebieg suite e2e (127/127) i instrukcja odpalenia stosu (docs)

**Zweryfikowano lokalnie (zywy stos)**
- tests/api/ = 82/82 PASS oraz tests/admin/ = 45/45 PASS, lacznie 127/127 na Chromium (Windows); API na http://localhost:5080 i AdminWeb na http://localhost:5081 odpalone przez dotnet run --no-launch-profile.
- Dwie wczesniejsze wpadki lokalne okazaly sie rozjazdem konfiguracji, nie regresja produktu: (a) test rostera dostawal HTTP 403 przy POST /api/sessions/{id}/invites, bo mintowal JWT domyslnym kluczem gdy serwer uzywal ApiAuth:Jwt:SigningKey; (b) start dyzuru na /game/ dawal TypeError: Failed to fetch, bo API stal na 127.0.0.1 a CSP AdminWeb dopuszcza connect-src tylko dla http://localhost:5080 i ws://localhost:5080.
- Znane ograniczenie: wspolny rownolegly przebieg projektow api i admin przeciw jednemu API przekracza global limiter 200 pozadan / 10 s per IP (src/Alarm112.Api/Program.cs:176-193) => HTTP 429; w CI problem nie wystepuje, bo joby e2e-api i e2e-admin maja osobne procesy API.

**Zmieniono (dokumentacja)**
- tests/e2e/README.md - nowa sekcja Uruchomienie stacku lokalnie (pelne srodowisko, --no-launch-profile, kolejnosc odpalenia) oraz Znane ograniczenia lokalne; tabela zmiennych o ADMIN_USERNAME, ADMIN_PASSWORD i JWT_SIGNING_KEY; struktura testow o admin/auth.spec.ts; stan przebiegu 124/124 -> 82+45 = 127/127.
- docs/PLAN-DOKONCZENIA-PROJEKTU.md - usunieto zaleglosc lokalnego odpalenia e2e; roadmapa pkt 4 zamknieta bez pozostalych zadan.

**Weryfikacja**
- playwright tests/admin/ = 45/45 (5.6 s); playwright tests/api/ = 82/82 (1.8 s); health API i AdminWeb = HTTP 200.
- Brak zmian kodu produkcyjnego: baseline Api.Tests 362/362 i UI.Tests 146/146 pozostaje bez regresji.

---

## [v45] - 2026-11-11 - Audyt roadmapy: weryfikacja stanu jakosci i trwalosci (docs)

**Zweryfikowano (stan faktyczny, korekta nieaktualnych notatek)**
- E2E Playwright: 9 specow (tests/e2e/tests/api/*, tests/e2e/tests/admin/*), 127 testow wykrytych przez playwright test --list; zintegrowane z CI (jobs e2e-api + e2e-admin w .github/workflows/ci.yml, npx playwright test tests/api|admin).
- Migracja na stabilny .NET 10: global.json sdk.version 10.0.302 (rollForward latestFeature, allowPrerelease false).
- Refaktor Program.cs: 534 linie (endpointy wydzielone do src/Alarm112.Api/Endpoints/*).
- CORS: default policy z Origins z config + walidacja originow produkcyjnych (HTTPS absolute); app.UseCors() w pipeline.
- PostgresSessionStore i pozostale store'y przez DI (src/Alarm112.Api/ServiceCollectionExtensions.cs:30); auth Redis; pagination w API (PaginatedListDto).

**Zmieniono (dokumentacja)**
- docs/PLAN-DOKONCZENIA-PROJEKTU.md - sekcja zaleglosci i roadmapa pkt 3/4 wyrownane ze stanem faktycznym (e2e nie jest pusty; .NET 10; refaktor; CORS; DI).

**Weryfikacja**
- playwright test --list = 127 tests in 9 files (kompilacja + wykrywalnosc specow); brak zmian kodu produkcyjnego (Api.Tests 362/362 i UI.Tests 146/146 bez regresji).

---

## [v44] - 2026-11-11 - Walidacja tresci odporna na nieczytelne pliki (precyzyjny catch)

**Dodano**
- `tests/Alarm112.Api.Tests/ContentValidationServiceTests.cs` - test `ValidateAsync_UnreadableFile_IsReportedInsteadOfThrowing` (plik trzymany z `FileShare.None` => IOException raportowany jako issue, brak wyjatkowania).

**Zmieniono**
- `src/Alarm112.Application/Services/ContentValidationService.cs` - `catch (JsonException)` rozszerzony o `catch (IOException)` i `catch (UnauthorizedAccessException)`; jeden zablokowany/nieczytelny plik-kandydat nie przerywa calego skanu `/api/content/validate` (wczesniej moglo dac HTTP 500).

**Weryfikacja**
- Api.Tests 361 -> 362/362 (nowy test); build `Alarm112.Windows` Release 0/0; Application layer, UI.Tests bez regresji.

**Pkt integracji**
- `/api/content/validate` zwraca pelna liste issues zamiast padac przy bledzie IO.

---

## [v43] - 2026-11-11 - SharedActionsPending liczony z otwartych incydentow krytycznych

**Dodano**
- `tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs` - nowy test `GetRoundStateAsync_CountsPendingSharedActions_FromOpenCriticalIncidents` (otwarte krytyczne liczone, resolved wykluczone).

**Zmieniono**
- `src/Alarm112.Application/Services/RoundRuntimeService.cs` - `GetRoundStateAsync` liczy `sharedActionsPending = Count(Incidents: IsOpenIncident && IsCritical)`; `RoundStateDto.SharedActionsPending` zamiast stale 0; regula zgodna z `OperationsBoardService.RequiresSharedAction` (Severity==critical) i docs gameplay (shared action dla krytycznego incydentu).
- `tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs` - LIVE-01: asercja `SharedActionsPending` 0 -> 1 (realna telemetria zamiast stuba MVP).

**Weryfikacja**
- Api.Tests 360 -> 361/361; UI.Tests 146/146; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- Klient podlaczony bez zmian: `GameSessionManager` mapuje `dto.SharedActionsPending`, `RoundWireBridge.SharedActionsRiseAndFall` reaguje na rise/fall; osobna kolejka potwierdzen coop (`SharedActionAck`) jako pending = przyszly krok (MVP = sygnal cisnienia z krytycznych otwartych incydentow).

---

## [v42] - 2026-11-11 - Klient subskrybuje push round.state (PULL jako fallback)

**Dodano**
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs` - event `OnRoundState` + handler SignalR `_connection.On<RoundStateDto>("round.state", ...)` marshallowany na `Script.Scheduler` (ten sam wzorzec co pozostale eventy); typ `round.state` = dokladnie to, co nadaje RoundStateBroadcastHostedService (v41).
- `client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs` - `RoundPullPlanner.ShouldPullRoundState(lastRoundStateAt, now, fallbackSeconds)` - czysta, testowalna decyzja fallbacku PULL (bootstrap = MinValue => pull; inaczej pull gdy stan starszy niz okno); const `RoundStateFallbackSeconds = 6.0`.

**Zmieniono**
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` - push round.state jako PRIMARY: subskrypcja `OnRoundState += HandleRoundStatePush` -> `ApplyRoundState`; `ApplyRoundState` odswieza `_lastRoundStateAt`; petla poll zamiast bezwarunkowego PULL co ~2 s robi PULL tylko gdy brak swiezego pusha (`ShouldPullRoundState`); nowy inspektor `RoundStateFallbackSeconds` (wartosc domyslna 6 s); reset `_lastRoundStateAt` przy JoinSession.

**Weryfikacja**
- UI.Tests 144 -> 146/146 (RoundWireBridgeTests: PullPlanner_RoundStateBootstrapPullsWithoutPriorState, PullPlanner_RoundStateFallbackOnlyWhenPushStale); Api.Tests 360/360; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- Push + PULL fallback razem = odporne na reconnect i utrate grupy; brak leader-locka (wzorzec BotTick) w rozgloszaniu = pkt dla multi-node; SharedActionsPending nadal 0 (roadmapa pkt 2).

---

## [v41] - 2026-11-11 - Push SignalR round.state (cykliczne rozglaszanie stanu rundy)

**Dodano**
- `src/Alarm112.Api/Services/RoundStateBroadcastHostedService.cs` - BackgroundService co 3 s (RoundTickSeconds) rozsyla RoundStateDto do grupy SignalR o id sesji (event `round.state`); filtruje sesje po `State == Active` (oba store nie filtruja stanu), try/catch per sesja (blad nie zabija petli), blad store => pominiety tick; reuse IRoundRuntimeService.GetRoundStateAsync (logika v40); publiczny `BroadcastAsync(sendAsync, ct)` rozdziela logike od wysylki SignalR (testowalnosc bez mockowania IHubContext).
- `tests/Alarm112.Api.Tests/RoundStateBroadcastHostedServiceTests.cs` - 3 testy (tylko Active rozglaszany; blad sesji izolowany, petla dziala dalej; store niedostepny => 0 bez wyjatkowania).

**Zmieniono**
- `src/Alarm112.Api/ServiceCollectionExtensions.cs:160` - rejestracja `AddHostedService<RoundStateBroadcastHostedService>()` obok istniejacych hostow; DI gotowe (IRoundRuntimeService + ISessionStore + IHubContext<SessionHub> + ILogger - wszystkie juz zarejestrowane).

**Weryfikacja**
- Api.Tests 357 -> 360/360 (nowe x3); UI.Tests 144/144; build src/Alarm112.Api 0/0; build Alarm112.Windows Release 0/0. Rejestracja hosta objeta bootem pelnego hosta (Alarm112ApiFactory / SignalRHubTests).

**Pkt integracji**
- Klient `SessionNetworkClient` / `GameSessionManager` nadal robi PULL /round-state co ~2 s (fallback). Nastepny krok: subskrypcja `round.state` w kliencie i rezygnacja z pull-only; opcjonalnie leader-lock (wzorzec BotTick) dla rozgloszania w multi-node (obecnie snapshot idempotentny, duplikat nie szkodzi).

---

## [v40] - 2026-11-11 - Stan rundy (GET /round-state) liczony z ISessionStore (koniec mocka)

**Dodano**
- `tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs` - 4 testy (faza i liczniki z aktywnego snapshotu; alert loaded gdy brak otwartych; Recovery->resolve-window; fallback demo gdy brak sesji).

**Zmieniono**
- `src/Alarm112.Application/Services/RoundRuntimeService.cs` - GetRoundStateAsync liczy faze, elapsed/tick, graczy human/bot, otwarte incydenty, stan alertu i panele rol z ISessionStore.TryGet; fallback BuildDemoRoundState gdy brak snapshotu; nowy ctor ISessionStore (DI singleton, bez zmian rejestracji); helpery PhaseFor/LayoutKeyFor/IsOpenIncident/IsCritical.

**Weryfikacja**
- RoundRuntimeServiceTests (4): faza dispatch/resolve, liczniki otwartych, alert critical/loaded, fallback demo; Api.Tests 353 -> 357/357. UI.Tests 144/144; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- SharedActionsPending zostaje 0 (brak telemetrii wspolnych akcji w HudAlertDto). Fazy serwera zgodne ze skladnia klienta RoundWireModel.PhaseFromKey. SignalR push session.phase.changed (v41) reuse te sama logike.

---

## [v39] — 2026-11-11 — Ocena raportu liczona po stronie serwera (telemetria snapshotu + progi configu)

**Dodano**
- `src/Alarm112.Application/Services/SessionReportGrader.cs` — serwer liczy litere, gwiazdki i wynik z telemetrii snapshotu (incydenty + jednostki) przy uzyciu progow z `round_grading.json`. Fail-safe: brak lub niespoójny config => defaults MVP (900/800/700/600, gwiazdki 900/700).
- `src/Alarm112.Application/Models/ContentJsonModels.cs` — `RoundGradingConfigJson` / `RoundGradeThresholdsJson` / `RoundStarThresholdsJson` (deserializacja progow ocen i gwiazdek).
- `tests/Alarm112.Api.Tests/SessionReportGraderTests.cs` — 9 testow (progi fallback/custom, gradacja S/A/F/otwarte/utraaty jednostek, config repo = defaults).

**Zmieniono**
- `src/Alarm112.Application/Services/QuickPlayService.cs` — `GetReportAsync` liczy ocene z `ISessionStore.TryGet` + `SessionReportGrader`, nadpisuje metryki incydentow wartościami telemetrii; fallback `VerticalSliceFactory.CreateReport` gdy brak snapshotu.
- `src/Alarm112.Api/Alarm112.Api.csproj` — `Microsoft.AspNetCore.SignalR.StackExchangeRedis` 10.0.13 -> 10.0.15 (fix NU1903).

**Weryfikacja**
- `SessionReportGraderTests` (9): progi fallback/custom, gradacja S/A/F/otwarte/utraaty jednostek; Api.Tests 344 -> 353/353 (bez flagi NuGetAudit; NU1903 usuniety). UI.Tests 144/144; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- Narracja i cisnienie raportu zostaja z vertical-slice (brak telemetrii czasowej rundy). Serwer nie pcha jeszcze realnego `RoundGrade` (gwiazdki) do klienta — `SessionReportDto` niesie tylko litere.

---

## [v38] — 2026-11-11 — Progi balansu raportu jako content (data/config/round_grading.json) + loader

**Dodano**
- `data/config/round_grading.json` — progi ocen S/A/B/C i prog gwiazdek 3/2 jako content (docs/gameplay/31, liveops).
- `client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs` — `RoundBalanceThresholds` + `RoundBalanceRules` (Parse/LoadOrDefault/LocateConfigPath). Fail-safe: brak pliku lub blad => defaults MVP (900/800/700/600, gwiazdki 900/700).

**Zmieniono**
- `client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs` — ctor przyjmuje `RoundBalanceThresholds`; progi liter i gwiazdek liczone z `_balance`; stare przeciazenie `ComputeGrade` deleguje do defaults.

- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — `_round = new(RoundBalanceRules.LoadOrDefault())` (progi klienta zgodne z configiem).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — Compile Include `RoundBalanceRules.cs`.

**Weryfikacja**
- Testy `RoundBalanceRulesTests` (7): config repo = defaults MVP, parse custom, fail-safe (malformed/niesopadne/brak gwiazdek), progi liter i gwiazdek w Rundzie. UI.Tests 137 -> 144/144.
- build Alarm112.Windows Release 0/0; Api.Tests 344/344 (walidacja contentu przechodzi dla nowego JSON).

**Pkt integracji**
- Serwer pozostaje autorytetem wyniku (`VerticalSliceFactory` zwraca stale ocene); config ujednolica progi fallbacku klienta. Docelowo grading backendowy (Application service + `IContentBundleLoader.LoadConfigAsync`) porzuci hardcoded "A".

---

## [v37] — 2026-11-11 — Raport w renderze Stride (bind z GameSessionManager.Round + klawisze CTA)

**Dodano**
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: `BindSessionRound()` leniwie rozwiazuje obiekt sesji w scenie (`GetService<SceneSystem>` + `SceneInstance.RootScene.Entities`) i binduje `GameSessionManager.Round` do `MenuFlowController`; helper `ReportAccent(outcomeLabel)` (kolor wyniku bez nowych literalow Color4).
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs`: `RefreshReport()` — odswieza raport, gdy runda zakonczyla sie pozniej niz otwarcie ekranu raportu; poza stanem Report i bez zbindowanej rundy to no-op.
- Klawisze ekranu raportu w renderze Stride: `R` menu (fallback `GoHome()`), `P` powtorz (`MissionCta.Retry`), `N` nastepna misja (`MissionCta.NextMission`).
- Testy `RefreshReport_PicksUpLateServerResolution` i `RefreshReport_OutsideReportState_IsNoOp` (MenuFlowControllerTests).

**Zmieniono**
- `DrawReport()` renderuje prawdziwe dane `ReportView`, gdy `IsReady` (ocena + gwiazdki + wynik, porada, linie przyczyn porazki, etykiety CTA, hint klawiszy); placeholder `KPI 03 • ETA 02` pozostaje fallbackiem bez rundy.

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` → 137/137 (135 + 2 nowe).
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` → 0 bledow / 0 ostrzezen.
- Naprawa API Stride 4.3: `IServiceRegistry` udostepnia `GetService<T>()` (null gdy brak), nie `TryGet`/`GetSafe`; `SceneInstance` nie ma `Entities` — encje sa w `RootScene.Entities`.

**Pkt integracji**
- Fazy rundy z serwera pozostaja w modelu PULL (`GET /api/sessions/{id}/round-state`, `/report`); push `session.phase.changed` (docs/server/00_SIGNALR_EVENT_CATALOG.md) do zrealizowania.
- `StrideHudRenderSystem.Text(...)` to nadal stub (docs/ui/20) — prawdziwy font/atlas do podpiecia.

## [v36] — 2026-11-11 — Raport z dyżuru spięty z flow menu (prezentacja + CTA)

**Dodano**
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` — `ReportView` (typ: `RoundReportModel`), `BindRound(RoundFlowModel)` jako punkt integracji prezentacji, `ChooseReportCta(MissionCta)` realizujący CTA raportu oraz helpery `BuildReportFromRound()` i `ResetReport()`.
- `tests/Alarm112.Game.UI.Tests/MenuFlowControllerTests.cs` — helpery `FinishedRound`/`ReportFlow` plus 6 testów: raport z prawdziwej oceny i wyniku, fallback placeholder, retry po porażce, odrzucenie `Retry` przy sukcesie, `ChangeRole`, odrzucenie CTA poza stanem raportu.

**Zmieniono**
- `FinishShift()` buduje raport z `RoundFlowModel` jeżeli pętla rundy jest zbindowana i model jest gotowy; placeholder `KPI 03 • ETA 02 - SUKCES.` pozostaje wyłącznie jako fallback (brak rundy albo runda poza `Summary`).
- `BeginShift()` i `GoHome()` resetują `ReportView`, dzięki czemu stare oceny i CTA nie przeżywają przejść menu.
- `MenuFlowController` zaczął korzystać z `Alarm112.Game.Scripts.Session` (jedno `using`, bez zależności silnikowych).

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 135/135 przechodzi (129 z v35 plus 6 nowych).
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów, 0 ostrzeżeń.

**Pkt integracji**
- Warstwa Stride (`GameSessionManager` i HUD) nadal nie woła `BindRound(GameSessionManager.Round)` ani `ChooseReportCta`; dopóki tego nie nastąpi, raport w grze pozostaje placeholderem fallbacku.
- Render wierszy `RoundReportModel` (ocena, gwiazdki, `FailureLines`, przyciski CTA) nie jest jeszcze rysowany w żadnym kontrolerze Stride.

## [v35] — 2026-11-11 — G3 raport: RoundReportModel (mapuje RoundFlowModel na wiersze ekranu raportu) + testy 129/129

**Dodano**
- client-stride/Alarm112.Game/Scripts/UI/RoundReportModel.cs — engine-free view model raportu: ocena, gwiazdki, etykieta wyniku, CTA wg wyniku, top 3 galazie porazki, porada; Build gotowy tylko w fazie Summary.
- tests/Alarm112.Game.UI.Tests/RoundReportModelTests.cs — 5 testow (sukces/czesciowy/porazka/poza-Summary/format gwiazdek i etykiet CTA).

**Zmieniono**
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj — Compile Include RoundReportModel.cs.

**Weryfikacja**
- dotnet test tests/Alarm112.Game.UI.Tests -c Release -> 129/129.
- dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release -> 0/0.

**Pkt integracji**
- Render raportu (Stride UI / SceneRouter) wywoluje RoundReportModel.Build; CTA z Ctas podpiac do MenuFlowController/SceneRouter.
- Progi balansu (GradeS/A/B/C) nadal jako stale w RoundFlowModel — do przeniesienia do data/config (liveops-TODO).

## [v34] — 2026-11-11 — G3 most klient<->serwer: RoundWireBridge + pull /round-state i /report (lifecycle rundy) + testy 124/124

**Dodano**
- `client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs` — silnikowo niezalezny most wire (bez zaleznosci od Alarm112.Contracts): `RoundWireSnapshot`/`RoundReportWire` (odpowiedniki `RoundStateDto`/`SessionReportDto`), `RoundWireMap` (kanoniczne klucze `round.phase.*` -> `RoundPhase`; litera oceny -> `RoundGrade` z gwiazdkami/outcome jako polityka prezentacji klienta — te pola nie ida drutem), `RoundWireBridge` (stanowy, idempotentny: `ApplyRoundState` forward-only + sygnal wspolnych akcji jako feed Critical; `ApplyReport` zamyka runde tylko z Active/Recovery; `report` z round-state trzyma Recovery), `RoundPullPlanner` (raport pullujemy w Recovery/Summary, jednorazowo).
- `tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs` (11 testow: kolejnosc faz z probe, dedup feedu, trzymanie Recovery bez oceny, warianty liter/gwiazdek, planner raportu) + jawny `Compile Include` `RoundWireModel.cs` w csproj testow.
- Pull HTTP w kliencie: `SessionNetworkClient.GetRoundStateAsync`/`GetSessionReportAsync` (GET `/api/sessions/{id}/round-state` i `/report`; `ResolveApiBase` z `HubUrl` `.../hubs/session` -> `.../api`; timeout 8s; null na blad HTTP/wyjmek).

**Zmieniono**
- `GameSessionManager.cs` — inicjalizuje `RoundWireBridge(_round,_objectives)`; publiczne `ApplyRoundState(RoundStateDto)`/`ApplyReport(SessionReportDto)`; petla `Execute` pulluje co `RoundPollSeconds` (domyslne 2s) stan rundy + raport i karmi most; `PullRoundSnapshotAsync`/`PullRoundReportAsync`; reset `_reportPulled` przy `JoinSession`.
- FIX wire: handler `session.state.changed` czyta `toState` (serwer wysyla `fromState/toState`, nie `state`) + `MapSessionState` mapuje `Draft/Lobby/Countdown/Active/Recovery/Summary/Archived` -> `ClientSessionState` (wczesniej `Lobby`/`Draft` nie mapowaly sie).

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 124/124 (113 z v33 + 11 nowych).
- HTTP/GUI smoke pominiety (brak zywego backendu w srodowisku). Autoryzacja odczytu `SessionReadAuthorizationFailureAsync` przepuszcza anonow (vertical slice), pull bez tokenu OK.

**Pkt integracji**
- HUD/raport (`StrideHudRenderSystem`/`RoleHudController`) nadal nie czyta `Round.Grade/AllowedCtas()/TopFailures()` ani `Objectives.VisibleFeed()`; `RoundWireBridge` jest gotowym zrodlem.
- Progi balansu `RoundFlowModel` (GradeS/A/B/C, Star3/Star2) + polityka gwiazdek `RoundWireMap` do przeniesienia do `data/config` (liveops, reg.5 AGENTS.md).
- Lifecycle rundy nie ma envelope w `docs/server/00_SIGNALR_EVENT_CATALOG.md` — klient pcha sie przez PULL GET; docelowo emisja `session.phase.changed`/`session.kpi.updated` po stronie serwera.

---
## [v33] — 2026-11-11 — G3 pętla „1 pełny dyżur" (RoundFlowModel: fazy + grading + gate fail/retry/next) + testy 113/113

### Dodano
- `client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs` — silnikowo niezależna orkiestracja pełnego dyżuru wg `docs/gameplay/18,31` i `docs/ui/47,51,54,31`: `RoundPhase` (Idle/Countdown/Active/Recovery/Summary) z wymuszoną kolejnością, `RoundOutcome` (Success/Partial/Fail), `FailReason` (6 gałęzi porażki z `docs/ui/47`), `MissionCta` (retry/retry z botami/zmiana roli/następna/briefing/home), `GradingInputs`/`RoundGrade` (ocena literowa S–F + gwiazdki 0–3 + porada retry wg `docs/gameplay/31`), `AllowedCtas()` zależne od wyniku, `Retry(seed, variant)` (ten sam seed lub wariant), `TopFailures`/`RetryHints`, `FinishWithServerGrade` (pkt integracji dla wyniku z serwera). MVP progi balansu jako stałe do przeniesienia do `data/config`.
- `tests/Alarm112.Game.UI.Tests/RoundFlowModelTests.cs` (11) — kolejność faz, Success/Partial/Fail, litery i gwiazdki, CTA wg wyniku, dedup+TopFailures, Retry z seedem/wariantem, ocena z serwera, wyjątek przy zamknięciu za wcześnie.

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — udostępnia `public RoundFlowModel Round` (hak dla HUD/ekranów raportu; wzorzec jak `BotFill`/`Objectives`). Przejścia fazy napędzane `session.state.changed`; gate z raportu = jawny punkt integracji.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `RoundFlowModel.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 113/113 (102 z v32 + 11 nowych). Brak regresji.
- Pkt integracji: `RoleHudController`/`StrideHudRenderSystem` + ekrany raportu (`docs/ui/35,38,42`) mają czytać `Round.AllowedCtas()/Grade/TopFailures()`; wynik/ocena z serwera przez `FinishWithServerGrade` lub liczone lokalnie `Finish(GradingInputs)`.

---

## [v32] — 2026-11-11 — G3 cele misji + strumień zdarzeń (ObjectiveTracker) + testy 102/102

### Dodano
- `client-stride/Alarm112.Game/Scripts/Session/ObjectiveTracker.cs` — silnikowo niezależny autorytet logiki celów + feedu wg `docs/ui/39` i `docs/ui/44`: `ObjectiveStatus` (Locked/Active/AtRisk/Completed/Failed), `ObjectivePriority`, `ObjectiveEntry`/`ObjectiveSnapshot`, `ObjectiveTracker` (Unlock/Advance/SetProgress/MarkAtRisk/Complete/Fail, bramka misji `IsMissionComplete`/`HasFailure`, `OnMissionGate`), `EventFeedEntry` + `FeedKind` (dispatch/success/delayed/route blocked/objective advanced/failed/team warning/mission gate), `VisibleFeed` (max 8, krytyczne przypięte 2 s), grupowanie niskiego priorytetu. Brak zależności od Stride.
- `tests/Alarm112.Game.UI.Tests/ObjectiveTrackerTests.cs` (10) — dodań/duplikat/pusta nazwa, Unlock→Advance→Completed, AtRisk→Advance, Fail (critical feed + `HasFailure`), bramka misji, grupowanie Low, limit feedu 8, przypięcie krytycznego, reset.

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — udostępnia `public ObjectiveTracker Objectives` (hak dla HUD, wzorzec jak `BotFill`). Napełnianie feedu/objektów z wire'a pozostaje jawnym punktem integracji (brak wymyślania kształtu zdarzeń — reg.5/7 AGENTS.md).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `ObjectiveTracker.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 102/102 (92 z v31 + 10 nowych). Brak regresji.
- Pkt integracji: `RoleHudController`/`StrideHudRenderSystem` mają czytać `Objectives.Snapshot()`/`VisibleFeed()`; przejścia celów napędzane zdarzeniami z serwera (`session.state.changed`, `incident.*`).

---

## [v31] — 2026-11-11 — G3 fallback AI bota po stronie klienta (BotFillTracker) + testy 92/92

### Dodano
- `client-stride/Alarm112.Game/Scripts/Session/BotFillTracker.cs` — silnikowo niezależny model fallbacku bota wg `docs/ai/06`: `BotFillReason` (EmptySlot/Disconnect/Afk/HighPing/ManualTest), `BotFill`, `BotAction`, klasa `BotFillTracker` (przejęcia, odzyski roli, licznik aktywnych botów, wskazanie stabilizacji, historia akcji z limitem 50/role). Brak zależności od Stride.
- `tests/Alarm112.Game.UI.Tests/BotFillTrackerTests.cs` (7) — pusty slot, rozłączenie zachowuje najwcześniejszy `SinceUtc`, odzysk roli zwalnia slot i zachowuje audyt, limit historii, progi stabilizacji 2/4 vs 3/4, `SetExpectedRoleCount`, walidacja pustej roli.

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — spinanie `BotFillTracker`: zdarzenie `OnBotFillChanged`, obsługa `session.player.disconnected` (badge/audyt przejęcia roli przez bota, `botTakeover`) i `session.player.joined` (odzysk roli przez gracza). Reconnect/heartbeat pozostaje w `SessionNetworkClient` (bez zmian).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `BotFillTracker.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 92/92 (85 z v30 + 7 nowych). Brak regresji.
- Pkt integracji (jawny, niezrealizowany): `BotFillTracker.RecordBotAction` nie jest jeszcze zasilany z wire'a (niepotwierdzony kształt envelope akcji bota); badge BOT w HUD czeka na podpięcie do `RoleHudController`/`StrideHudRenderSystem`.

---

## [v30] — 2026-11-11 — G1 grafika: pipeline assetów + design tokens + testy 85/85

### Dodano
- `client-stride/Alarm112.Game/Scripts/UI/DesignTokens.cs` — lustrzane odbicie `assets/ui/design-tokens.css` (tła, akcent alarmowy `#ff4b1f`, stany, tekst, bordy, typografia, motion, touch) oraz mapa `Roles` kluczowana stałymi `RoleType`; punkt integracji warstwy renderującej HUD. Bez zależności od silnika.
- `tools/render-svg.mjs` — rasterizer SVG→PNG przez `@resvg/resvg-js`; wycina komentarze XML, zwraca rzeczywiste wymiary PNG.
- `tools/generate-placeholder-assets.ps1` — pipeline G1: rasteryzuje ~95 SVG z `assets/` do nazw wg `docs/art/ASSET_NAMING.md`, kopiuje do `client-stride/Alarm112.Windows/Assets/Generated/` (zachowując 2 legacy kebab PNG), dokłada stuby presetów pogody (`docs/art/27`) i pisze `assets/art/generated/assets.manifest.json`.
- `assets/art/generated/*` — 98 PNG + 1 JPG + manifest (99 wpisów).
- `tests/Alarm112.Game.UI.Tests/DesignTokensTests.cs` (6) — pokrycie ról, format hex/rgba, kanoniczne akcenty.

### Zmieniono
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `DesignTokens.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 85/85 (79 + 6 nowych).
- `pwsh tools/generate-placeholder-assets.ps1` — manifest 99 wpisów; legacy PNG zachowane; status kamienia M1.

## [v29] — 2026-11-09 — G2 dokończenie: modele HUD + testy 79/79

### Dodano
- `client-stride/Alarm112.Game/Scripts/UI/ViewportScaleModel.cs` — skalowanie przestrzeni projektowej 1080x1800 do backbuffera (letterbox i offsety), przeliczanie minimalnego celu dotyku z DPI
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs` — stan HUD aktywnego dyżuru (statusy ról, licznik zdarzeń, toast 3000 ms, tekst połączenia), tick czasowy bez zależności od silnika
- `client-stride/Alarm112.Game/Scripts/UI/BottomSheetModel.cs` — placementy `Collapsed`/`Expanded`/`Full` (wysokości 120/480/850 px) i cykl stanów
- `client-stride/Alarm112.Game/Scripts/UI/FtueStepSequence.cs` — sekwencja 5 kroków FTUE oraz `FtueProgress` z `Start`/`Advance`/`Complete`
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` (11), `tests/Alarm112.Game.UI.Tests/ViewportScaleModelTests.cs` (8), `tests/Alarm112.Game.UI.Tests/BottomSheetModelTests.cs` (7), `tests/Alarm112.Game.UI.Tests/FtueStepSequenceTests.cs` (9) — łącznie 79 testów UI bez zależności od silnika

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/UI/UIScaleManager.cs` — deleguje skalowanie do `ViewportScaleModel` (bez duplikacji matematyki)
- `client-stride/Alarm112.Game/Scripts/UI/RoleHudController.cs` — HUD oparty na `ShiftHudModel`; wysokość projektowa 1920 → 1800 px; `HudTickMs` = 16 ms
- `client-stride/Alarm112.Game/Scripts/UI/BottomSheetController.cs` — geometria z `BottomSheetModel` (placementy zamiast własnych stałych)
- `client-stride/Alarm112.Game/Scripts/UI/FtueOnboardingController.cs` — kroki i postęp z `FtueStepSequence`/`FtueProgress`
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` — prezentacja code-native bez assetów `.scen`/`.ui`/`.sdf`; skróty `Enter`/`Esc`/`O`/`Down`/`Up`/`D`/`R` oraz `S` (bottom sheet)
- Prezentacja tekstu w rendererze to stub prostokąta (punkt integracji atlasu fontu: `docs/ui/20`); `GetScreenDpi` to stub warunkowy (320 dpi mobilny / 96 dpi desktop)

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release`: 0 błędów, 0 ostrzeżeń
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release`: 79/79
- `dotnet build Alarm112.sln`: 0 błędów, 0 ostrzeżeń
- `pwsh tools/client-contract-check.ps1`: passed
- `dotnet test tests/Alarm112.Api.Tests`: 344/344
- `dotnet build client-stride/Alarm112.Stride.sln -c Release`: `error MSB6006: java.exe exited with code 1` przy pakowaniu APK — ograniczenie środowiska (brak Android SDK/Java), nie regresja kodu

### Architektura
- Encje świata i `UIComponent` w `StrideLocalGame.cs` pozostają jako G3/M3; prezentacja HUD idzie przez `StrideHudRenderSystem` (AGENTS.md zasada 3: podział warstw)

## [v28] — 2026-11-09 — G2: flow menu → runtime (logika + testy)

### Dodano
- `tests/Alarm112.Game.UI.Tests/` — projekt testów UI (44 testy: 23 `MenuFlowControllerTests`, 21 `SceneRouterTests`), zarejestrowany w `Alarm112.sln`
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` — stany `Home` → `CampaignSelect`/`QuickPlay`/`CoopSelect` → `RoleSelection` → `Briefing` → `ActiveShift` → `Report`, nakładki (settings, FTUE), sloty ról, widgety home
- `client-stride/Alarm112.Game/Scripts/UI/SceneRouter.cs` — rejestr scen i przejścia (`None`, `OverlayFade`, `CardExpand`, `BottomSheetSlide`, `ParallaxShift`, `RouteToSessionWipe`, `QuickPlayFlash`), limit 0,25 s i tryb ograniczonego ruchu
- `client-stride/Alarm112.Game/Scripts/UI/RoleConstants.cs` — wspólne identyfikatory czterech ról dla kontrolerów UI

### Zmieniono
- `MenuFlowController` i `SceneRouter` podłączone do warstwy HUD w `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: `Enter`/`Space` → `Advance`, `Esc` → `GoHome`, `O` → `ToggleSettings`, `Down`/`Up` → `MoveSelection`, `D` w `ActiveShift`, `R` w `Report`
- `StrideHudRenderSystem.cs` renderuje przestrzeń projektową 1080x1800 skalowaną do backbuffera z letterboxem i clipem, więc flow pozostaje czytelny przy dowolnych proporcjach okna

### Architektura
- Flow Home → Briefing → Aktywny dyżur → Raport jest pokryty testami bez zależności od silnika: projekt testowy kompiluje źródła Stride przez `Compile Include` bez referencji do `Alarm112.Game.csproj`
- Flow `Home` → `Briefing` → `Aktywny dyżur` → `Raport` jest uruchamialny native w Stride przez `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`; `--fallback` WinForms pozostaje certyfikowaną ścieżką awaryjną PC. Pozostałość G3/M3 to encje i `UIComponent` (`FtueOnboardingController`, `BottomSheetController`, `RoleHudController`, `UIScaleManager`) w `client-stride/Alarm112.Windows/StrideLocalGame.cs`

### Weryfikacja
- `dotnet test tests/Alarm112.Game.UI.Tests`: 44/44; `dotnet test Alarm112.sln`: UI 44/44 i API 344/344
- `dotnet build client-stride/Alarm112.Stride.sln -c Release`: bez błędów, 19 ostrzeżeń platformowych
- Brak zmian w kodzie produkcyjnym backendu; żadne wdrożenie na serwer `gbcom2`

---

## [v27] — 2026-11-07 — Plan: grafika, pętla gry, menu

### Dodano
- `docs/PLAN-DOKONCZENIA-GRAFIKA-PETLA-MENU.md` — plan G1–G4 (grafika menu/keyart, flow menu→runtime w Stride, pętla rozgrywki + HUD, audio/polish/continuity) z kryteriami akceptacji, ryzykami i kamieniami milowymi
- Aktualizacja `docs/deployment/STATUS.md` — retest lokalnych buildów i testów
- `tools/smoke-pc-client.ps1` — smoke launchu klienta PC (wariant Stride i wariant `--fallback` WinForms)

### Architektura
- Wskazany brak routeru scen w Stride (`client-stride/Alarm112.Windows/StrideLocalGame.cs`) jako główny blocker UI-flow; flow istnieje dziś tylko w trybie `--fallback` (WinForms)

### Poprawki
- `src/Alarm112.Infrastructure/Persistence/PostgresSessionStore.cs` — `reader.Close()` przed `transaction.Commit()`, bez konfliktu odczytu z finalizacją transakcji
- `tests/Alarm112.Api.IntegrationTests/PostgresSessionMembershipStoreIntegrationTests.cs` — asercja przez ponowny odczyt `GetMember`, bo `timestamptz` w PostgreSQL zaokrągla do 1 mikrosekundy
- `client-stride/Alarm112.Web/Alarm112.Web.csproj` — jawne `PublishTrimmed=false` (trimer przerywał publish WASM)
- `.github/workflows/ci.yml` — healthcheck i E2E przez `http://127.0.0.1:5080` zamiast `localhost`

### Weryfikacja
- Testy jednostkowe API: 344/344; integracyjne z PostgreSQL: 3/3
- Smoke launchu PC: `stride` PASS (okno `Stride Game`, 134,5 MB, 9,1 s) oraz `winforms-fallback` PASS (okno `112: Centrum Alarmowe`, 85 MB, 6,5 s), oba z czystym zamknięciem procesu
- `Alarm112.sln`: build bez błędów i ostrzeżeń; `client-stride/Alarm112.Stride.sln`: bez błędów, 24 ostrzeżenia platformowe

---

## [v26] — 2026-03-29 — Real Android Build + Bugfix Freeze

### Dodano
- `RealAndroidBuildService` z endpointem `/api/real-android-build`
- `OperatorDispatcherShowcaseDto` — showcase przepływu operator/dispatcher
- Dokumentacja `48_V26_REAL_ANDROID_BUILD_AND_BUGFIX_FREEZE_SCOPE.md`
- E2E Playwright tests project (`tests/e2e/`)
- `DEMO_SCRIPT.md`, `DEMO_REPORT.md`, `CHANGELOG.md`
- `DEPLOY.md`, `ADMIN_GUIDE.md`, `USER_GUIDE.md`
- Artefakty katalogów (`artifacts/e2e/`, `artifacts/demo/`)

### Naprawiono
- Health endpoint pokazuje v26 (był v25)
- `verify.ps1` — pełny skrypt build+test+smoke (był placeholder)
- `docker-verify.ps1` — smoke po `docker compose up`
- Dockerfile kopiuje `data/` do `/app/data`
- Healthchecks i named volumes w docker-compose

### Architektura
- CORS, rate limiting i error handling (ProblemDetails) aktywowane w `Program.cs`
- `find-free-port.ps1` i `find-free-port.sh` dodane do `tools/`

---

## [v25] — 2026-03-15 — Final Handoff Android Build

### Dodano
- `FinalHandoffService` z `FinalHandoffPackDto`
- `ReleaseReadinessV25Dto`, `ReleaseNotesDraftDto`
- Dokumentacja `46_V25_FINAL_HANDOFF_ANDROID_BUILD_SCOPE.md`

---

## [v24] — 2026-03-01 — Internal Test + Liveops

### Dodano
- `InternalTestService` z `InternalTestPackDto`, `InternalTestBuildStepDto`
- `LiveopsReviewPanelDto`, `LiveopsReviewWidgetDto`
- `PlaytestReleaseLiveopsLoopDto`, `PlaytestFeedbackFormDto`
- Dokumentacja `44_V24_INTERNAL_TEST_AND_LIVEOPS_SCOPE.md`

---

## [v23] — 2026-02-15 — Android Preview + Release Readiness

### Dodano
- `AndroidPreviewService`, `AndroidRcPipelineDto`, `GooglePlayInternalTestingDto`
- `StoreComplianceDto`, `StoreShotMockDto`
- Dokumentacja `42_V23_ANDROID_PREVIEW_AND_RELEASE_READINESS_SCOPE.md`

---

## [v22] — 2026-02-01 — Release Candidate Showcase

### Dodano
- `ReleaseCandidateService`, `ReleaseCandidatePackageDto`
- `BugfixFreezeDto`, `BugBashChecklistItemDto`
- `ReviewFeedbackDashboardDto`, `ReviewFeedbackSummaryDto`
- Dokumentacja `40_V22_RELEASE_CANDIDATE_SHOWCASE_SCOPE.md`

---

## [v21] — 2026-01-15 — Quasi-Final Showcase Build

### Dodano
- `ReviewBuildService`, `ReviewBuildPackageDto`
- `FinalPromoMediaDto`, `FinalTrailerStoreDemoDto`
- Dokumentacja `38_V21_QUASI_FINAL_SHOWCASE_BUILD_SCOPE.md`

---

## [v20] — 2026-01-01 — Showcase Demo Package

### Dodano
- `ShowcaseDemoService`, `ShowcaseMissionDto`, `ShowcaseMissionStepDto`
- `OnboardingFlowDto`, `OnboardingHintDto`
- `DemoPresentationFlowDto`, `DemoCapturePlanDto`
- Dokumentacja `36_V20_SHOWCASE_DEMO_PACKAGE_SCOPE.md`

---

## [v19] — 2025-12-15 — Scoreboard + Rewards + Retry Prep

### Dodano
- `NearFinalSliceService`, `NearFinalSliceFlowDto`
- `MetaProgressionDto`, `ProfileCosmeticDto`
- `RetryPreparationDto`, `FailRetryNextFlowDto`
- Dokumentacja `34_V19_SCOREBOARD_REWARDS_RETRYPREP_SCOPE.md`

---

## [v18] — 2025-12-01 — Runtime UI Recovery

### Dodano
- `RuntimeUiFlowService`, `RecoveryHudTriggerDto`, `RecoveryDecisionCardDto`
- `ReportRoomPolishDto`, `ReportRoomVariantDto`
- Dokumentacja `32_V18_RUNTIME_UI_RECOVERY_SCOPE.md`

---

## [v17] — 2025-11-15 — Quasi-Production Demo

### Dodano
- `QuasiProductionDemoService`, `QuasiProductionDemoFlowDto`
- `RuntimeScoreboardDto`, `PostRoundReportDto`
- `MissionCompleteFlowDto`, `SessionReportDto`
- Dokumentacja `30_V17_QUASI_PRODUCTION_DEMO_SCOPE.md`

---

## [v16] — 2025-11-01 — Live Route + Objective Timer

### Dodano
- `RuntimePolishService`, `LiveRouteRuntimeDto`, `LiveRouteSegmentStateDto`
- `ObjectiveTrackerDto`, `ObjectiveStateTransitionDto`
- Dokumentacja `28_V16_LIVE_ROUTE_OBJECTIVE_TIMER_SCOPE.md`

---

## [v15] — 2025-10-15 — Playable Runtime Map

### Dodano
- `PlayableRuntimeService`, `PlayableRuntimeMapDto`
- `DispatcherLoopDto`, `RuntimeDispatchOutcomeDto`
- `VisualRuntimeRouteLayerDto`
- Dokumentacja `26_V15_PLAYABLE_RUNTIME_MAP_SCOPE.md`

---

## [Vertical Slice] — 2025-06-01 — Pierwsze grywalne

### Dodano
- `SessionService`, `BotDirector`, `BotTickHostedService`
- `InMemorySessionStore`
- `DemoFactory`, `VerticalSliceFactory`
- `SessionHub` (SignalR)
- Podstawowe endpointy: `/health`, `/api/sessions/demo`, `/api/reference-data`
- Domain enums: `RoleType`, `SessionState`, `IncidentCategory`, `IncidentSeverity`
