# V57 — mostek Stride.Audio i mikser muzyki

## Cel
Warstwa audio klienta zbudowana w V52 byla engine-free i testowalna, ale nie podlaczona do renderu.
V57 domyka ten krok: mostek na `Stride.Audio`, mikser z crossfade'ami i duckingiem w czasie
oraz manifest assetow z raportem brakow. Zgodnie z AGENTS.md pkt 7 dopoki nie ma finalnych
plikow dzwiekowych gra status, a brakujace assety sa jawnie odnotowywane.

## Zaimplementowane
### Mikser (warstwa klienta, engine-free)
- `client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs` — dwa beds (biezacy i
  przechodzacy), rampy w czasie przez `Advance(elapsedMs)` zgodnie z `AudioCue.FadeInMs` i
  `AudioCue.FadeOutMs` (docs/audio/09: fade in 250-600 ms, fade out 200-500 ms; `Loop` = 450/350,
  `Sting` = 0/300). Ducking liczy sie od priorytetu cue (docs/audio/03: 1 alert, 2 dispatch,
  3 reconnect, 4 muzyka, 5 ambience): priorytety 1-3 latchuja duck, 4-5 nie przeszkadzaja miksowi.
  Glebokosc ma tylko pasmo krytycznego alarmu = -5 dB = 0,5623 liniowo (docs/audio/22 to jedyne
  miejsce z liczba), pozostale pasma latchuja sie bez glebokosci do czasu realnych assetow mixu.
  `DefaultDuckHoldMs = 1200` i `MaxStepMs = 250` sa parametrami do balainsu, `SetMasterGain`
  klampuje do 0-1 (mute = 0 zgodnie z docs/audio/47), `StopAll` kasuje beds, gainy i duck.
- `client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs` — 11 id muzyki i 12 id SFX
  (dokladnie `MusicCue` i `SfxCueTable` z V52), kandydaci `.wav`, `.ogg`, `.mp3` w katalogu
  `Assets/Audio`. `ResolveExisting`, `IsMissing` i `MissingCueIds` to raport brakow: dokumentuje
  ktore cue nie maja zadnego pliku.

### Mostek Stride (warstwa prezentacji)
- `client-stride/Alarm112.Windows/StrideAudioBridge.cs` — implementacja `IAudioBridge` na
  `Stride.Audio`: laczy `SoundSystem`/`AudioEngine` z `AudioMixController`. Bedy trzymane sa jako
  `SoundInstance` w slowniku `_voices` per cue id. `SwitchMusic` odpala nowy bed, `Advance(ms)`
  przepisuje gainy z miksera i wygasa skonczone bedy, `PlaySfx` na razie ustawia duck i status
  (polyphony SFX to osobny krok), `StopAll` zatrzymuje wszystko. `Content.Load<Sound>` jest
  strzezone przez `AudioAssetManifest.ResolveExisting`: jezeli pliku nie ma, sciezka jest cicha,
  a stan trafia do logu zamiast rzucac wyjatek w renderze.
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` — wpiecie zycia audio w render:
  `AudioMixController` + `StrideAudioBridge` + `AudioCoordinator` tworzone w `LoadContent`,
  w `Update` najpierw `ApplyMusicForState()`, potem `Advance(elapsedMs)` miksera, potem `Tick` HUD;
  `UnloadContent` zatrzymuje i zeruje mostek. Menu dostaje cue z `MenuMusicDirector`
  (w tym coop lobby i raport koncowy), wejscie w aktywny dyzur grze `SystemLoadRise`, a
  `ApplyRuntime` jest na razie wywolywane z `cityPressure: 0`.

## Zrodla specyfikacji
- `docs/audio/03` — priorytety miksu 1-5 i progi cisnienia: ponizej 20 calm, 20-45 rising,
  45-70 overload, powyzej 70 lub krytyczny incydent po terminie = crisis, zakonczenie = end_report.
- `docs/audio/09` — tabelka cue muzycznych, czas ramp i zasady muzyki adaptacyjnej.
- `docs/audio/22` — obnizenie ambience o 5 dB pod krytycznym alarmem.
- `docs/audio/47` — glosnosc startowa i mute jako master gain.
- `docs/audio/55` i `docs/audio/60` — fallback dla kazdego cue, muzyka nie moze przykrywac decyzji.

## Punkty integracji (AGENTS.md pkt 7)
- Assety: w `client-stride/Alarm112.Windows/Assets/Audio` nie ma zadnych plikow dzwiekowych,
  dlatego `AudioAssetManifest.MissingCueIds` zwraca wszystkie 23 id, a mostek gra status bez
  dzwieku. Finalne wav/ogg/mp3 to osobny krok produkcyjny.
- Pipeline Stride: plik na dysku to nie to samo co asset w pakiecie Stride. `Content.Load<Sound>`
  zadaje wpis w asset packu, dlatego do dopiecia zostaje budowanie pakietu audio (profile buildu
  Android/Windows) obok assetow graficznych i VFX.
- Cisnienie miasta: `PlayableRuntimeMapDto.CityPressure` i `CityStatusDto.Pressure` ida juz
  drutem przez `RoundStateDto` i `RoundFlowModel`, ale `ApplyRuntime` dostaje stale zero. To
  glowny nastepny kamien dla muzyki adaptacyjnej w aktywnej rundzie.
- Polyphony SFX: `PlaySfx` nie odpala jeszcze glosu — potrzebny jest pool `SoundInstance`,
  mapa `SfxCueTable` na assety i reguly limitu jednoczesnych bodzcow.
- Mute i glosnosc master: API miksera jest gotowe (`SetMasterGain`), panel ustawien
  (`docs/ui/25`, docs/audio/47) jeszcze go nie wystawia.
- Wibracje (`AudioCue.Vibrate`) bez mostka na Androidzie — wiaze sie z blokerem testow na
  fizycznych urzadzeniach.

## Testy
- `tests/Alarm112.Game.UI.Tests/AudioMixControllerTests.cs` — 19 faktow: dwa beds i flaga
  transition, gainy 0/1 w fazach rampy, crossfade po `Advance`, duck -5 dB dla krytycznego
  alarmu, priorytety 2-3 latchuja duck bez glebokosci, 4-5 zostawiaja miks nietkniety,
  stop marker, `StopAll`, clamp kroku czasu, `SetMasterGain` z mute, kontrakt `IAudioBridge`,
  `HasCriticalRoute`, manifest (11 id muzyki, 12 id SFX, `ResolveExisting`, `MissingCueIds`,
  kolejnosc fallbacku formatow).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dwa nowe wpisy `Compile Include`
  dla `AudioMixController.cs` i `AudioAssetManifest.cs`.

## Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow / 0 ostrzezen;
  to samo w `-c Release`.
- `dotnet build Alarm112.sln -c Debug` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests` = 194/194 (baza UI 175 -> 194).
- `dotnet test tests/Alarm112.Api.Tests` = 405/405 bez regresji.
