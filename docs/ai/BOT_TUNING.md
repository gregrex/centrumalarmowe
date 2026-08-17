# BOT_TUNING.md — Przewodnik dostrajania botów

> Jak modyfikować zachowanie botów przez konfigurację w `data/config/bot_profiles.json`,
> bez zmiany kodu `BotDirector.cs`.

---

## Struktura bot_profiles.json

```json
{
  "profiles": [
    {
      "id": "bot-alpha",
      "style": "conservative",
      "cooldownMs": 2500,
      "riskTolerance": 0.25
    },
    {
      "id": "bot-beta",
      "style": "balanced",
      "cooldownMs": 1800,
      "riskTolerance": 0.5
    },
    {
      "id": "bot-gamma",
      "style": "aggressive",
      "cooldownMs": 1100,
      "riskTolerance": 0.8
    }
  ]
}
```

Profil przypisywany per sesja: `profiles[sessionId.GetHashCode() % profiles.Length]`

---

## Parametry i efekty

### `style` — tryb decyzyjny

| Wartość | Efekt globalny |
|---|---|
| `conservative` | CallBot: eskaluje tylko `critical`; CrisisBot: próg 3 krytycznych; wolniejszy, mniej agresywny |
| `balanced` | CallBot: eskaluje wg severity desc; CrisisBot: próg 2 krytycznych; standardowy |
| `aggressive` | CallBot: eskaluje natychmiast wszystko; CrisisBot: próg 1 krytyczny; szybki i ryzykowny |

### `cooldownMs` — opóźnienie między tickami roli

Obsługiwane przez `BotTickHostedService` (nie przez `BotDirector`).
Zmniejszenie → bot działa częściej → szybsza reakcja, ale większe zużycie CPU.

Zalecane przedziały:
```
conservative: 2000–3000 ms
balanced:     1500–2000 ms
aggressive:   800–1500 ms
```

### `riskTolerance` — tolerancja na eskalację bez pewności

Wartość `0.0–1.0`. Używana przez OpsBot i CrisisBot:
- `< 0.3` → bot wymaga wysokiej pewności przed eskalacją
- `0.3–0.7` → standardowy próg
- `> 0.7` → bot eskaluje agresywnie przy małej ilości danych

---

## Przykłady dostrajania

### Przypadek: za dużo eskalacji w sesji

Objawy: wszyscy gracze widzą „ESCALATED" na każdym incydencie zaraz po starcie.

Rozwiązanie:
```json
{ "style": "conservative", "cooldownMs": 2500, "riskTolerance": 0.2 }
```

### Przypadek: boty reagują za wolno w stress teście

Objawy: 10+ pending incydentów, bot wysyła 1 akcję na 5 sekund.

Rozwiązanie:
```json
{ "style": "aggressive", "cooldownMs": 1000, "riskTolerance": 0.8 }
```

### Przypadek: CrisisBot aktywuje protokoły zbyt rzadko

Objawy: sesja z 5 krytycznymi incydentami, `mass_fire_protocol` nigdy nie aktywowany.

Sprawdź: profil `conservative` ma próg `3`. Zmień na `balanced` lub `aggressive`.

---

## Dodawanie nowego profilu

1. Dodaj obiekt do tablicy `profiles` w `data/config/bot_profiles.json`
2. Ustaw unikalne `id` (np. `"bot-delta"`)
3. Wybierz `style` z: `conservative`, `balanced`, `aggressive`
4. **Restart API** — profile są ładowane raz przy pierwszym tiku (lazy cache w `_profiles`)

Uwaga: zmiana profilu nie wymaga przebudowy aplikacji. Wystarczy restart serwera.

---

## Testy weryfikujące zachowanie po tuningu

Po zmianie `bot_profiles.json` uruchom:
```powershell
dotnet test tests/Alarm112.Api.Tests --filter "BotDirector" --no-build
```

Kluczowe przypadki testowe:
- `DispatchBot_PendingIncident_WithAvailableUnit_DispatchesIt`
- `CrisisBot_TwoCriticalIncidents_ActivatesCrisisProtocol`
- `OpsBot_TwoCriticalIncidents_CreatesCoordinateAction`

---

## Ograniczenia

- Nie można różnicować profilu per **rolę** (tylko per sesja). Jeśli potrzebne — refaktoryzuj `CreateBotAction` do per-role profile lookup.
- `riskTolerance` jest zdefiniowany w profilu, ale **nie jest jeszcze używany** przez OpsBot/CrisisBot w V26 (zarezerwowany na V27+).
