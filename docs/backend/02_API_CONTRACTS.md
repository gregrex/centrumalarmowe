# Kontrakty API

## Bootstrap
Zwraca:
- wersję klienta,
- aktywny bundle contentu,
- config UI,
- role,
- event categories,
- director presets,
- audio presets,
- bot presets.

## SessionAction
Przyjmuje:
- sessionId,
- actorId,
- role,
- actionType,
- payload,
- clientTime,
- correlationId.

## SessionState
Zwraca:
- summary,
- active incidents,
- available units,
- role panels,
- alerts,
- bot status,
- KPI.

Zmiana cyklu życia odbywa się przez `POST /api/sessions/{sessionId}/state`:

```json
{
  "targetState": "Recovery",
  "reason": "gracz utracił połączenie"
}
```

Serwer odrzuca przejścia spoza domenowej allow-listy i emituje envelope
`session.state.changed` po zaakceptowaniu zmiany.

## Admin content catalog

Chronione endpointy read-only dla AdminWeb:

- `GET /api/admin/content/scenarios` — walidowany katalog rozdziałów i misji,
  z revision oraz stanem lifecycle;
- `GET /api/admin/content/operations` — walidowane typy zdarzeń, akcje,
  role i profile botów;
- `GET /api/admin/sessions?page=1&pageSize=20&state=Active` — chroniona,
  stronicowana lista aktywnych snapshotów sesji z opcjonalnym filtrem stanu;
- `POST /api/admin/sessions/{sessionId}/end` — kontrolowane zakończenie sesji
  przejściem do `Summary` i broadcastem `session.state.changed`;
- `POST /api/admin/sessions/{sessionId}/disconnect?role=...` — kontrolowany
  bot takeover roli, przejście sesji do `Recovery` i zapis markera takeoveru.
- `GET /api/admin/telemetry/runtime` — ograniczone agregaty bieżących snapshotów
  sesji: stany, role human/bot, incydenty i dostępne jednostki.
- `GET /api/admin/telemetry/dashboard` — trwałe agregaty zdarzeń z ograniczonego okna
  czasowego (domyślnie 24 h), najczęstsze eventy, ekrany, ostatnie wpisy i feedback.
- `GET/POST /api/admin/liveops/feedback` oraz `PUT /api/admin/liveops/feedback/{id}` —
  kolejka feedbacku z buildów z priorytetem, właścicielem, rekomendowaną akcją i statusem.

Endpointy katalogów nie zapisują plików i nie udają workflow publikacji. Edycja,
review i rollback bundle wymagają osobnego modułu CMS.

## TelemetryEvent
Przyjmuje:
- eventName,
- playerId,
- role,
- screen,
- actionContext,
- success/failure,
- durationMs.

Zapis trwały odbywa się przez `POST /api/telemetry/events`. Pole `consentGranted` jest
wymagane i musi być `true`; przy braku zgody endpoint zwraca `202` z `accepted=false` i
nie zapisuje zdarzenia. Niepusty `payloadJson` również zwraca `202` z `accepted=false`
i nie jest zapisywany do czasu zatwierdzenia allowlisty pól telemetrycznych; obecne klienty
wysyłają `null`. Klienci wysyłają telemetrykę dopiero po zgodzie; serwis sesji nie generuje autonomicznych zdarzeń analytics przy
tworzeniu sesji, akcjach lub zmianach state machine, ponieważ nie otrzymuje wiarygodnego
stanu zgody dla tych operacji. Brak telemetryki nie blokuje gameplayu.

Trwały zapis telemetryki jest domyślnie wyłączony (`Telemetry:RetentionDays=0`).
Wartość dodatnia włącza zapis i codzienne usuwanie zdarzeń starszych niż skonfigurowana
liczba dni; wartość ujemna blokuje start konfiguracji. W produkcji okres wymaga decyzji
właściciela i przeglądu prywatności. Przy wyłączonej retencji endpoint zwraca
`accepted=false` i nie zapisuje zdarzenia.
