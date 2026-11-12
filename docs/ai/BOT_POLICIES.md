# BOT_POLICIES.md — Zasady bezpiecznego działania botów

> Dokument operacyjny dla V26. Opisuje reguły, które kod `BotDirector.cs` musi przestrzegać.

---

## 1. Priorytety bezpieczeństwa

Boty działają wyłącznie jako **fallback** — nigdy nie zastępują gracza, jeśli gracz jest w sesji.

| Zasada | Implementacja |
|---|---|
| Bot nie ingeruje gdy gracz jest obecny | `HasHuman=true` → rola pomijana w pętli `ExecuteBotTickAsync` |
| Okno ochronne po reconnect | 10 s po `ClaimRole` — klucz `bot:protected:{sessionId}:{role}` w cache (TTL 10s) |
| Pacing ról (cooldown) | Po przyjętej akcji `BotDirector` stawia klucz `bot:cooldown:{sessionId}:{role}` z TTL równym `cooldownMs` profilu; rola w cooldownie jest pomijana w kolejnym ticku |
| Bot nie blokuje reconnect | `HandlePlayerReconnectAsync` ustawia `HasHuman=true, HasBot=false` **przed** botem |
| Boty nie widzą stanu innych botów | Każda rola przetwarza swój wycinek snapshot niezależnie |

---

## 2. Eskalacja per rola

### CallOperator Bot (CallBot)
- **Conservative**: eskaluje tylko `severity=critical`; pozostałe — odczekuje
- **Balanced/Aggressive**: eskaluje wszystko — najwyższy severity pierwsze
- Nigdy nie tworzy nowych incydentów — tylko eskaluje istniejące `pending`

### Dispatcher Bot (DispatchBot)
Priorytety (w kolejności):
1. `pending` + brak wolnych jednostek → `escalate` z powodem `no_units_available`
2. `pending` + dostępna jednostka → `dispatch` (preferuje kategoriowo dopasowaną)
3. Brak `pending` + istnieje `dispatched` incydent i jednostka → `resolve`

Dopasowanie kategorii:
```
fire     → FireTruck
medical  → Ambulance
police   → Police
rescue   → RescueTeam
inne     → pierwsza dostępna jednostka
```

### OperationsCoordinator Bot (OpsBot)
- `≥2 critical` jednocześnie → sygnał `multi_critical`; od v55 próg zależy od pasma `riskTolerance`: ostrożne `< 0.3` → 3, standardowe `0.3–0.7` → 2, agresywne `> 0.7` → 1
- incydent `escalated` → sygnał `escalation_ack`
- brak wolnych jednostek + pending → sygnał `resource_exhausted`
- Akcja `coordinate` przechodzi przez `SessionService` i wymaga payloadu z polem `signal`;
  zapisuje alert koordynacyjny bez sztucznej zmiany statusu incydentu

### CrisisOfficer Bot (CrisisBot)
Próg aktywacji procedur (od pasma riskTolerance; w paśmie standardowym od stylu profilu):
```
aggressive   → ≥1 critical
balanced     → ≥2 critical
conservative → ≥3 critical
(W trybie stabilizacji — co najmniej połowa ról bez gracza i min. 2 role offline —
próg rośnie o 1: aggressive 2, balanced 3, conservative 4.)
Pasma riskTolerance (v55) zastępują próg stylu: ostrożne <0.3 → 3, standardowe 0.3-0.7 → próg stylu,
agresywne >0.7 → 1; brak wartości w profilu = pasmo standardowe.
```
Procedury per dominująca kategoria:
```
fire    → mass_fire_protocol
medical → mass_casualty_protocol
rescue  → search_rescue_protocol
inne    → general_crisis_protocol
```
- Akcja `crisis_activate` przechodzi przez `SessionService` i wymaga `procedureType`;
  eskaluje nierozwiązane incydenty krytyczne oraz zapisuje alert procedury.
Dodatkowy trigger: `≥3` ról obsadzonych botami → `high_bot_backfill_alert`;
w trybie stabilizacji (patrz wyżej) ten trigger zamiast eskalacyjnego alertu zapisuje
koordynacyjny marker `coordinate(signal='stabilization_hold')` — alert informacyjny,
bez zmiany statusów incydentów; marker trafia do logu audytu (§5).

---

## 3. Tryb bezpieczny (safe mode)

Boty automatycznie wchodzą w tryb safe gdy:
- Profil bota nie istnieje w `bot_profiles.json` (InMemory fallback — zwraca `null`)
- Session snapshot nie istnieje w `ISessionStore`
- Cancellation token jest anulowany

W trybie safe: boty **nie wykonują żadnych akcji** i nie logują błędów (silent skip).

---

## 4. Graceful degradation

| Scenariusz | Zachowanie |
|---|---|
| `bot_profiles.json` brakuje lub pusty | `GetProfilesAsync` zwraca `[]` → pętla się nie uruchamia |
| Snapshot usunięty przez GC podczas ticku | `TryGet` zwraca `null` → skip bez wyjątku |
| SessionService zwraca error na `ApplyActionAsync` | Log entry nie jest dodawany; następna rola jest przetwarzana normalnie |
| Redis niedostępny (InMemory fallback) | Cache żyje w obrębie jednego procesu: `bot:protected:*` i `bot:cooldown:*` działają, ale nie są współdzielone między węzłami → przy dwóch węzłach ta rola może zagrać dwa razy. Podwójną akcję i tak odcina `dispatch:cooldown:{sessionId}:{unitId}` (TTL 25 s) oraz `SharedActionCoordinator`; tick zawsze przechodzi. |

---

## 5. Logi i audyt

Każda akcja bota jest zapisywana przez `IBotActionLog.AppendAsync`:
- Ring-buffer: ostatnie **10** wpisów per sesja
- Endpoint: `GET /api/v26/bot-activity/{sessionId}`
- Format: `{ sessionId, role, actionType, reason, timestamp }`
- wpis powstaje dopiero po zaakceptowaniu i wykonaniu akcji przez `SessionService`;
  odrzucone akcje nie są przedstawiane jako wykonane

---

## 6. Zasady niedozwolone

- ❌ Bot NIE modyfikuje `SessionCode`, `State`, `Roles[]` (tylko `Incidents[]` i `Units[]` przez `ApplyActionAsync`)
- ❌ Bot NIE wywołuje `HandlePlayerDisconnectAsync` ani `HandlePlayerReconnectAsync`
- ❌ Bot NIE powinien tworzyć nowych sesji
- ❌ Bot NIE powinien działać na sesji w stanie `Archived` lub `Summary`
