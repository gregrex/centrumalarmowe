# Contributing to 112: Centrum Alarmowe

Dziękujemy za zainteresowanie projektem! Ten dokument opisuje, jak uruchomić projekt lokalnie, jak pisać kod zgodnie z konwencjami i jak przesyłać zmiany.

---

## Spis treści

1. [Wymagania wstępne](#wymagania-wstępne)
2. [Szybki start (Quick Start)](#szybki-start)
3. [Architektura projektu](#architektura-projektu)
4. [Uruchamianie testów](#uruchamianie-testów)
5. [Konwencje i standardy kodu](#konwencje-i-standardy-kodu)
6. [Proces przesyłania zmian (PR Process)](#proces-przesyłania-zmian)
7. [Zmienne środowiskowe](#zmienne-środowiskowe)

---

## Wymagania wstępne

| Narzędzie | Wersja minimalna | Link |
|---|---|---|
| .NET SDK | 10.0 | https://dotnet.microsoft.com/download |
| Docker Desktop | 4.x | https://www.docker.com/products/docker-desktop |
| Git | 2.x | https://git-scm.com |
| Stride (opcjonalnie) | 2023.x LTS | https://stride.com/releases/lts |

---

## Szybki start

### 1. Sklonuj repozytorium

```bash
git clone https://github.com/gregrex/centrumalarmowe.git
cd centrumalarmowe
```

### 2. Uruchom infrastrukturę (PostgreSQL + Redis)

```bash
docker compose -f infra/docker-compose.yml up -d
```

Weryfikacja:
```bash
docker compose -f infra/docker-compose.yml ps
# Oczekiwany status: postgres (healthy), redis (running)
```

### 3. Zbuduj solution

```bash
dotnet build Alarm112.sln
# Oczekiwany wynik: "Błędów: 0, Ostrzeżeń: 0"
```

### 4. Uruchom testy

```bash
dotnet test Alarm112.sln
# Oczekiwany wynik: wszystkie testy zielone
```

### 5. Uruchom API lokalnie

```bash
dotnet run --project src/Alarm112.Api
```

### 6. Otwórz Swagger UI

```
http://localhost:5080/swagger
```

### 7. Uruchom panel admina (opcjonalnie)

```bash
dotnet run --project src/Alarm112.AdminWeb
# http://localhost:5081
```

---

## Architektura projektu

```
Alarm112.sln
├── src/
│   ├── Alarm112.Domain          # Enumeracje domeny (SessionState, RoleType, ...)
│   ├── Alarm112.Contracts       # DTOs — obiekty wymieniane między warstwami
│   ├── Alarm112.Application     # Interfejsy serwisów + implementacje logiki biznesowej
│   ├── Alarm112.Infrastructure  # Persistence (PostgreSQL, InMemory) + Cache (Redis, InMemory)
│   ├── Alarm112.Api             # Minimal API endpoints + SignalR Hub + Middleware
│   └── Alarm112.AdminWeb        # Panel admina (Blazor Server)
├── tests/
│   └── Alarm112.Api.Tests       # Testy integracyjne + jednostkowe (xUnit)
├── data/
│   ├── config/                  # Konfiguracja runtime (role, boty, HUD, incydenty)
│   ├── content/                 # Katalogi misji, jednostek, scenariuszy
│   └── reference/               # Reference data bundles ładowane przez IReferenceDataService
├── db/schema/                   # Migracje SQL (001_init.sql … 022_v27.sql)
├── infra/                       # Docker Compose, Caddy, zmienne środowiskowe
├── client-stride/                # Klient Stride 2D (Android/iOS/PC) — w fazie implementacji
└── docs/                        # Dokumentacja techniczna, architektura, ADR
```

### Kierunek zależności (ścisły — nie naruszać!)

```
Domain ← Contracts ← Application ← Infrastructure ← Api
```

Nigdy nie importuj `Alarm112.Api` ani `Alarm112.Infrastructure` z warstwy `Application`.

---

## Uruchamianie testów

### Wszystkie testy

```bash
dotnet test Alarm112.sln
```

### Tylko testy API

```bash
dotnet test tests/Alarm112.Api.Tests/
```

### Z verbose output (podgląd nazw testów)

```bash
dotnet test Alarm112.sln --logger "console;verbosity=normal"
```

### Testy wymagające PostgreSQL

Testy `PostgresSessionStoreTests` pomijają się automatycznie gdy brak zmiennej `TEST_POSTGRES_CONNECTION_STRING`. Aby uruchomić:

```bash
$env:TEST_POSTGRES_CONNECTION_STRING = "Host=localhost;Database=alarm112_test;Username=postgres;Password=postgres"
dotnet test tests/Alarm112.Api.Tests/ --filter "FullyQualifiedName~Postgres"
```

---

## Konwencje i standardy kodu

### Nazewnictwo

| Element | Konwencja | Przykład |
|---|---|---|
| Interfejs | `I` + PascalCase | `ISessionService` |
| Serwis | PascalCase + `Service` | `SessionService` |
| DTO | PascalCase + `Dto` | `SessionSnapshotDto` |
| Endpoint file | PascalCase + `Endpoints` | `SessionEndpoints.cs` |
| Cache key | `{domain}:{action}:{id}` | `dispatch:cooldown:unit.amb.01` |

### Obowiązki warstw

- **Domain** — tylko enumeracje i czyste modele. Zero logiki, zero DTO, zero frameworków.
- **Contracts** — tylko rekordy DTO (`record`). Zero metod poza auto-properties.
- **Application** — logika biznesowa + interfejsy. Nie może zależeć od `Microsoft.AspNetCore.*`.
- **Infrastructure** — implementacje `ISessionStore`, `IDistributedCacheService`. Może używać Npgsql, StackExchange.Redis.
- **Api** — routing, middleware, DI. Wywołuje serwisy z Application, nigdy nie zawiera logiki biznesowej.

### Content pipeline

Nigdy nie hardkoduj danych scenariuszy, tekstów ani konfiguracji ról bezpośrednio w kodzie C#.  
Dane ładuj z JSON bundli przez `IReferenceDataService` lub `IContentBundleLoader`.

### Dokumentacja kodu

Każda publiczna klasa i metoda w `Application` i `Infrastructure` musi mieć `/// <summary>`.  
`Directory.Build.props` ma `TreatWarningsAsErrors=true` — brak kompilacji bez czystego build.

### Testy

- Każda nowa funkcja publiczna musi mieć co najmniej 1 test integracyjny lub jednostkowy.
- Używaj `Alarm112ApiFactory` (WebApplicationFactory) dla testów integracyjnych endpointów.
- Unikaj `Thread.Sleep` — używaj `Task.Delay` z `CancellationToken`.

---

## Proces przesyłania zmian (PR Process)

1. **Utwórz branch** od `main`:
   ```bash
   git checkout -b feature/nazwa-funkcji
   ```

2. **Napisz testy** przed lub razem z implementacją.

3. **Uruchom build i testy lokalnie**:
   ```bash
   dotnet build Alarm112.sln && dotnet test Alarm112.sln
   # Musi być: 0 błędów, 0 ostrzeżeń, wszystkie testy zielone
   ```

4. **Zaktualizuj dokumentację** jeśli zmieniasz architekturę, API endpointy lub strukturę danych.

5. **Utwórz Pull Request** z opisem: co zmienia, dlaczego, jak testować.

6. PR wymaga: zielonego CI + review od 1 osoby.

---

## Zmienne środowiskowe

Plik `.env.example` w `infra/` zawiera pełną listę. Kluczowe:

| Zmienna | Opis | Wymagana w prod |
|---|---|---|
| `ConnectionStrings__Main` | PostgreSQL connection string | ✅ TAK |
| `Security__Jwt__SigningKey` | Klucz JWT (min. 32 znaki) | ✅ TAK |
| `REDIS_URL` lub `Redis__Url` | Redis connection string | Zalecana |
| `ASPNETCORE_ENVIRONMENT` | `Development` / `Production` | ✅ TAK |
| `Swagger__Enabled` | `true` aby włączyć Swagger w non-dev | Opcjonalna |

> **WAŻNE:** Nigdy nie commituj prawdziwych credentials. Użyj `.env.local` (zignorowany przez `.gitignore`).

---

*Pytania? Otwórz [Issue](https://github.com/gregrex/centrumalarmowe/issues) lub napisz do zespołu.*
