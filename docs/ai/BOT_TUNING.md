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

Wymuszane przez `BotDirector` po każdej przyjętej akcji roli: klucz `bot:cooldown:{sessionId}:{role}`
w cache (TTL = `cooldownMs`), wzorzec identyczny jak okno ochronne po reconnect. Rola w cooldownie
jest pomijana w kolejnym ticku, więc parameter realnie rozkłada reakcje w czasie.

Zasady (v56):
- cooldown ustawiamy **tylko po przyjętej akcji**; akcja odrzucona przez `SessionService` nie karze roli czekaniem
- klucz jest per sesja i per rola → cooldown CallTakera nie blokuje Dispatchera ani innej sesji (`docs/business-rules.md` BR-DISPATCH-002)
- `cooldownMs: 0` lub wartość ujemna → **brak pacingu**, rola działa w każdym ticku
- wartości spoza zakresu walidacji admina (`AdminOperationsCatalogService`: 100–60000 ms) są clampowane do tego zakresu, a nie ignorowane
- minimalny odstęp między tickami wyznacza okno hosta `BotTickHostedService.TickInterval` (2 s):
  realny odstęp akcji = najmniejsza wielokrotność okna nie mniejsza niż `cooldownMs`,
  więc `cooldownMs` krótsze niż okno nie skraca reakcji, a jedynie chroni przed podwójną akcją w szybkich tickach (API, reaper, wiele węzłów)

Zalecane przedziały:
```
conservative: 2000–3000 ms
balanced:     1500–2000 ms
aggressive:   800–1500 ms
```

Przy oknie 2 s daje to odstęp akcji: conservative 4 s, balanced 2 s, aggressive 2 s.
Aby trzy style różniły się wyraźnie, trzeba skrócić okno hosta poniżej 1100 ms albo podnieść
`cooldownMs` ponad kolejną wielokrotność okna (np. conservative 4000 ms daje odstęp 4–6 s).

### `riskTolerance` — tolerancja na eskalację bez pewności

Wartość `0.0–1.0`. Od v55 używana przez OpsBot i CrisisBot — pasma wyznaczają progi i **zastępują** próg stylu profilu:
- `< 0.3` → pasmo ostrożne: CrisisBot czeka na ≥3 krytyczne incydenty, OpsBot koordynuje od 3
- `0.3–0.7` → pasmo standardowe: zostaje próg stylu profilu (CrisisBot: aggressive 1, balanced 2, conservative 3), OpsBot od 2
- `> 0.7` → pasmo agresywne: CrisisBot i OpsBot reagują już przy 1 krytycznym incydencie
- brak pola lub wartość spoza `0.0–1.0` → pasmo standardowe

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
4. **Hot-reload** — po opublikowaniu wersji `Released` w CMS runtime wczytuje politykę bota z CMS zamiast pliku (R2.4 DONE, brak trwałego cache)

Uwaga: zmianę w `data/config/bot_profiles.json` można wprowadzić restartem, ale po opublikowaniu wersji `Released` w CMS polityka wchodzi na żywo, bez restartu.

Powiązane (R2.2): encję `bots` można edytować i publikować przez workflow CMS (`bot_profiles.json` jako bundle `config/bot_profiles.json`), z walidacją `style`, `riskTolerance` i `cooldownMs` w `ContentBundleSchemaRules`. Publikacja zmienia odczyt w panelu admina i katalogu operacji ORAZ politykę bota w runtime (R2.4 DONE): `JsonContentBundleLoader` odczytuje wersję `Released` z workflow store zamiast pliku i odświeża cache przy zmianie wersji, a `BotDirector`/`SharedActionCoordinator` nie trzymają już trwałego cache profili. Straznik: `tests/Alarm112.Api.Tests/BotPolicyHotReloadTests.cs`.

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
- `CrisisBot_LowRiskTolerance_RequiresMoreCriticalBeforeProtocol`, `CrisisBot_HighRiskTolerance_ActivatesOnSingleCritical`, `CrisisBot_MissingRiskTolerance_FallsBackToStyleThreshold`
- `OpsBot_LowRiskTolerance_WaitsForMoreCriticalBeforeCoordinating`, `OpsBot_HighRiskTolerance_CoordinatesOnSingleCritical`

---

## Ograniczenia

- Nie można różnicować profilu per **rolę** (tylko per sesja). Jeśli potrzebne — refaktoryzuj `CreateBotAction` do per-role profile lookup.
- `riskTolerance` jest używane przez OpsBot i CrisisBot od v55: pasma `<0.3` / `0.3–0.7` / `>0.7` dają progi 3 / próg stylu / 1 dla procedur CrisisBot i koordynacji `multi_critical` OpsBot. Mapowanie pasma zastępuje próg stylu, więc CrisisBot na domyślnych profilach (0.25/0.5/0.8) działa jak wcześniej, a OpsBot świadomie zmienia progi (conservative 3, aggressive 1).
- Tryb stabilizacji (od v54) nie jest konfigurowalny parametrem profilu — próg wyznacza `BotDirector.IsStabilizationMode` (≥2 role offline i ≥ połowa ról); w stabilizacji CrisisBot podnosi próg procedur o 1 oraz emituje marker `coordinate(signal='stabilization_hold')` zamiast eskalacyjnego `high_bot_backfill_alert`.
