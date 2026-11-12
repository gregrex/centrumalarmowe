
# Adaptive music and mix states

## Stany muzyczne
- calm,
- rising,
- overload,
- crisis,
- end_report.

## Reguły przejść
- pressure < 20 -> calm,
- pressure 20-45 -> rising,
- pressure 45-70 -> overload,
- pressure > 70 lub incident critical overdue -> crisis,
- koniec rundy -> end_report.

## Priorytet miksu
1. alert krytyczny,
2. dispatch confirm / reject,
3. reconnect / bot takeover,
4. tło muzyczne,
5. ambience.

## Alarmy i polifonia
- alarm naruszenia SLA (termin najpilniejszego zgłoszenia minął) to priorytet 1: alert krytyczny + wibracja, tło muzyczne ustępuje mu o -5 dB (docs/audio/22_FULL_MISSION_RUNTIME_AUDIO_STACK.md),
- powrót w termin SLA oraz wezwanie wspólnej akcji to priorytet 2 (dispatch confirm), więc nie mogą zagłuszyć alertu krytycznego (docs/audio/05),
- źródłem zdarzeń dźwiękowych jest wpis feedu rundy, a nie analiza stanu incydentów: serwer orzeka, feed wypycha, router mapuje (docs/implementation/55_SLA_FEED_AUDIO.md),
- pula sygnaliów SFX: 6 jednocześnie, cooldown tego samego sygnału 900 ms, żywotność głosu 700 ms (`client-stride/Alarm112.Game/Scripts/Audio/SfxVoiceBudget.cs`) - te liczby nie występowały wcześniej w dokumentach, ich źródłem prawdy jest docs/implementation/55_SLA_FEED_AUDIO.md,
- miękki sygnał (ambience) nigdy nie wypiera alarmu krytycznego; alarm krytyczny może zwolnić głos ambientu.
