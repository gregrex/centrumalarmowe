# ADR-005: DbUp dla migracji schematu bazy danych

**Status:** Zaakceptowany  
**Data:** 2025-Q1  
**Autor:** Prezes / Główny Architekt

---

## Kontekst

Projekt wymaga zarządzania ewolucją schematu PostgreSQL. Wymagania:
- Migracje muszą być deterministyczne i powtarzalne (idempotentne)
- Historia migracji musi być audytowalna w repozytorium
- Uruchamianie migracji powinno być możliwe zarówno przy starcie aplikacji jak i w CI/CD
- Brak zależności od ORM (projekt używa czystego Npgsql)

---

## Decyzja

Wybraliśmy **DbUp** jako framework migracji schematu.

**Konfiguracja:**
- Skrypty SQL w `db/schema/` numerowane: `001_init.sql`, `002_sessions.sql`, …, `021_v26_*.sql`
- DbUp uruchamia się przy starcie `Alarm112.Api` przez `DatabaseMigrator.MigrateAsync()`
- Tabela `schemaversions` w PostgreSQL śledzi zastosowane migracje
- Skrypty są idempotentne — każdy skrypt uruchamiany dokładnie raz

---

## Uzasadnienie

- **Brak ORM:** Projekt celowo używa Npgsql bez EF Core — DbUp nie wymaga modelu domenowego jako źródła migracji
- **SQL-native:** Migracje pisane w czystym PostgreSQL SQL → pełna kontrola nad typami, indeksami, constraints
- **Prostota:** DbUp to minimalistyczna biblioteka (~50KB), bez reflection, bez code-gen
- **Audytowalność:** Każdy plik SQL w repozytorium to jednoznaczna historia zmian schematu
- **Rollback strategy:** Projekt stosuje forward-only migrations — rollback przez nowy skrypt SQL (bezpieczniejsze niż automatyczny rollback)

---

## Konwencja numeracji skryptów

```
db/schema/
  001_init.sql                    — tabele bazowe
  002_sessions.sql                — tabela sesji
  003_incidents.sql               — tabela incydentów
  ...
  021_v26_realtime_events.sql     — migracje dla wersji v26
```

Nowy skrypt = nowy numer. Nigdy nie modyfikuj istniejącego skryptu.

---

## Konsekwencje

**Pozytywne:**
- Prosta historia schematu jako pliki SQL w repo — code review działa normalnie
- Aplikacja zawsze startuje z aktualnym schematem (self-migrating)
- CI/CD nie wymaga osobnego kroku migracji — aplikacja migruje się sama

**Negatywne:**
- Forward-only: rollback wymaga napisania nowego skryptu SQL (nie automatyczny)
- Przy błędzie w skrypcie SQL aplikacja nie startuje — potrzebne testy migracji przed deployem
- Brak wsparcia dla branch-based migracji — równoległe gałęzie muszą koordynować numery

---

## Alternatywy odrzucone

- **EF Core Migrations** — odrzucony: wymaga model-first podejścia, niezgodne z Npgsql-native projektem
- **Flyway** — odrzucony: wymaga JVM, brak natywnej integracji z .NET lifecycle
- **Ręczne skrypty SQL** — odrzucony: brak trackingu co zostało zastosowane, błędy przy wielokrotnym uruchomieniu
- **Liquibase** — odrzucony: XML/YAML format jest mniej czytelny niż czysty SQL, wymaga Java

---

## Procedura dodawania migracji

1. Utwórz plik `db/schema/NNN_description.sql` (NNN = następny numer)
2. Napisz idempotentny SQL (np. `CREATE TABLE IF NOT EXISTS`, `ALTER TABLE ... ADD COLUMN IF NOT EXISTS`)
3. Przetestuj lokalnie: `dotnet run --project src/Alarm112.Api` z lokalnym PostgreSQL
4. Commit + PR — DbUp zastosuje migrację automatycznie przy następnym deploy
