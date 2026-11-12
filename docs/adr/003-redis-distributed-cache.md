# ADR-003: Redis jako distributed cache dla idempotentności i cooldownów

**Status:** Zaakceptowany  
**Data:** 2025-Q2  
**Autor:** Prezes / Główny Architekt

---

## Kontekst

Dwa krytyczne mechzanizmy gry wymagają współdzielonego stanu między węzłami:

1. **Idempotentność akcji gracza** — ta sama akcja (ten sam `CorrelationId`) nie może być zastosowana dwa razy, nawet jeśli gracz wyśle ją dwukrotnie przez niestabilne połączenie mobilne.

2. **Cooldowny jednostek** — jednostka dyspozytorska po użyciu musi być niedostępna przez określony czas (np. 25 sekund). W środowisku multi-node ten stan musi być współdzielony.

Wcześniejsza implementacja używała `ConcurrentDictionary` in-process — nie skalowała się poza jeden węzeł.

---

## Decyzja

Zaimplementowano `IDistributedCacheService` z dwoma implementacjami:
- `InMemoryDistributedCacheService` — `ConcurrentDictionary` z TTL, dla dev/test
- `RedisDistributedCacheService` — StackExchange.Redis z JSON serialization, dla produkcji

Selekcja: jeśli `Redis:Url` lub `REDIS_URL` skonfigurowane → Redis, w przeciwnym razie InMemory.

**Klucze cache:**
```
dispatch:idem:{sessionId}:{correlationId}  TTL: 5 minut
dispatch:cooldown:{sessionId}:{unitId}     TTL: 25 sekund
session:idem:{sessionId}:{actionId}  TTL: 5 minut
bot:takeover:{sessionId}:{role}      TTL: 2 godziny (flaga przejęcia roli przez bota)
bot:protected:{sessionId}:{role}     TTL: 10 sekund (okno ochronne po reconnect gracza)
bot:cooldown:{sessionId}:{role}      TTL: = cooldownMs profilu bota (V56 — pacing akcji bota per rola, 0 = brak klucza)
```

---

## Uzasadnienie

- **Multi-node safety:** Redis jako single source of truth dla stanu współdzielonego
- **TTL natywnie:** Redis obsługuje automatyczne wygasanie kluczy — brak konieczności czyszczenia
- **Testability:** `InMemoryDistributedCacheService` pozwala testować bez Redisa
- **StackExchange.Redis:** de-facto standard dla .NET, dojrzała biblioteka, dobra dokumentacja

---

## Konsekwencje

**Pozytywne:**
- Idempotentność akcji działa w środowisku multi-node
- Cooldowny jednostek są widoczne dla wszystkich węzłów API
- TTL automatycznie czyści stare dane — brak memory leaks

**Negatywne:**
- Zależność od Redis w produkcji — serwer musi być dostępny
- Latencja sieciowa Redis (typowo 0.5–2ms) na każdą operację cache
- Serializacja/deserializacja JSON — drobny overhead vs native types

---

## Alternatywy odrzucone

- **Tylko ConcurrentDictionary** — odrzucony: nie działa multi-node, memory leak przy długich sesjach
- **IMemoryCache (.NET)** — odrzucony: in-process, brak TTL dla multi-node
- **IDistributedCache (.NET)** — rozważany, odrzucony na rzecz własnego interfejsu: brak generics, brak `GetOrSetAsync<T>`
