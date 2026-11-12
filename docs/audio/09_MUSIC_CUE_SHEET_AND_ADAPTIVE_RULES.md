# Music Cue Sheet and Adaptive Rules

## Cue sheet
1. menu_calm_loop
2. menu_tension_loop
3. coop_lobby_loop
4. reward_reveal_sting
5. debrief_loop
6. escalation_preview_sting

## Adaptive rules
- jeśli gracz jest w menu i ma 0 aktywnych nagród -> calm
- jeśli pojawia się quick play streak / daily urgency -> tension
- jeśli lobby ma 2+ real players -> coop_lobby
- jeśli koniec rundy i success high -> debrief positive layer
- jeśli koniec rundy i fail -> debrief heavy layer

## Audio implementation rule
Music state switching ma mieć:
- fade out 200–500 ms,
- fade in 250–600 ms,
- optional pre-roll sting,
- brak nagłego cięcia.


## Implementacja klienta (v52, stan 2026-11-12)
- Logika warstwy audio klienta jest gotowa i testowalna bez silnika (engine-free) w `client-stride/Alarm112.Game/Scripts/Audio`:
  - `AudioCueTable.MusicCue` odwzorowuje wszystkie id z cue sheetu powyzej (menu_calm_loop, menu_tension_loop, coop_lobby_loop, reward_reveal_sting, debrief_loop, escalation_preview_sting).
- `MenuMusicDirector` realizuje reguly adaptacyjne menu (w tym `coop_lobby_loop` tylko przy 2+ realnych graczach) i `AdaptiveMusicDirector` realizuje progi runtime (docs/audio/03).
  - Fade'y z "Audio implementation rule" zrealizowane w `AudioCue` (Loop: fade in 450 ms, fade out 350 ms; miesciscie sie w przedziale fade in 250-600 / fade out 200-500; brak naglego ciecia przez dedup + `StopAll`).
- `AudioCoordinator` to punkt wejscia UI/prezentacji; pilnuje dedup biezacej pety (`CurrentMusicCueId`), wiec petla nie przełącza sie dwa razy.
- Mostek Stride.Audio jest podlaczony (v57): client-stride/Alarm112.Windows/StrideAudioBridge.cs + wpiecie w client-stride/Alarm112.Windows/StrideHudRenderSystem.cs (mostek + AudioMixController + AudioCoordinator). Mikser trzyma rampy czasowe i ducking w client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs, a brakujace pliki raportuje client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs. Zgodnie z AGENTS.md pkt 7, dopoki nie ma assetow wav/mp3/ogg, mostek gra status zamiast dzwieku. Pozostale punkty integracji i weryfikacja: docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md.
