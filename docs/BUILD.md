# BUILD.md — Instrukcja budowania

## Wymagania wstępne

| Narzędzie | Wersja | Link |
|---|---|---|
| .NET SDK | 10.0.302 lub zgodny stabilny feature band zgodnie z `global.json` | https://dotnet.microsoft.com/download/dotnet/10.0 |
| Docker Desktop | 4.x+ | https://www.docker.com/products/docker-desktop |
| Node.js (opcjonalnie, testy E2E) | 20 LTS | https://nodejs.org |

Sprawdź zainstalowaną wersję:
```powershell
dotnet --version   # sprawdź wybrany SDK zgodnie z global.json
docker --version
```

---

## Build lokalny (.NET)

### Restore + kompilacja całego solution

```powershell
cd c:\projekty\centrumalarmowe
dotnet restore Alarm112.sln
dotnet build Alarm112.sln --no-restore
```

Oczekiwany wynik: `Build succeeded. 0 Warning(s). 0 Error(s).`

Lokalny gate `tools/verify.ps1` obejmuje restore, build Debug, testy projektu API,
walidację contentu, kontrolę kontraktów klienta i smoke test. Wynik zależy od bieżącego
stanu źródeł i środowiska; zweryfikuj go przez uruchomienie skryptu.

### Build pojedynczego projektu

```powershell
dotnet build src/Alarm112.Api/Alarm112.Api.csproj
```

---

## Testy

### Testy integracyjne API

```powershell
dotnet test tests/Alarm112.Api.Tests/Alarm112.Api.Tests.csproj --logger "console;verbosity=normal"
```

Liczba testów zależy od wersji źródeł. Sprawdź wynik bieżącego uruchomienia;
przebieg `tools/verify.ps1` powinien zakończyć się komunikatem `RESULT: ALL GATES PASS`.

### Build klienta Stride

```powershell
dotnet build client-stride/Alarm112.Stride.sln --no-restore -c Release
```

Wynik buildu zależy od dostępnych SDK, workloadów i środowiska platformowego.
Status poszczególnych platform i wymagane bramki wydania opisuje
`docs/deployment/release-inputs.json`; Android pozostaje wstrzymany z powodu ostrzeżeń
16 KB i wymaganej akceptacji sklepu, a iOS wymaga weryfikacji.

### Wszystkie testy w solution

```powershell
dotnet test Alarm112.sln
```

### Pełny smoke Docker

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\docker-verify.ps1
```

Gate sprawdza build/up, zdrowie API/AdminWeb, sesję z dispatch, trwałą telemetrię,
kolejkę LiveOps i chroniony panel. Zatrzymuje kontenery po teście, ale nie usuwa
wolumenów PostgreSQL (`down`, bez `-v`). Aby pozostawić środowisko uruchomione:

```powershell
docker compose --env-file .env -f infra/docker-compose.yml up -d
```

---

## Build obrazów Docker

```powershell
cd infra
docker compose build
# lub tylko API:
docker compose build api
```

Build context dla Docker to katalog główny repo (`..` względem `infra/`). W obrazie umieszczane są:
- skompilowane dll-e aplikacji
- katalog `data/` z bundlami JSON

---

## Skrypt pełnej weryfikacji

```powershell
.\tools\verify.ps1
```

Skrypt wykonuje kolejno:
1. `dotnet restore`
2. `dotnet build` (no-restore)
3. `dotnet test`
4. `.\tools\smoke-v26.ps1` — walidacja plików
5. `.\tools\content-verify.ps1` — walidacja JSON bundli
6. `.\tools\client-contract-check.ps1` — kontrola powiązań kontraktów klienta

Zwraca `exit 0`, gdy wszystkie bramki przeszły, a `exit 1`, gdy zarejestrowano błędy.
Skrypt podsumowuje błędy po wykonaniu kroków; nie należy zakładać, że kończy się przy pierwszym błędzie.

---

## Projekty w solution

| Projekt | Cel |
|---|---|
| `Alarm112.Domain` | Enumeracje i modele domenowe |
| `Alarm112.Contracts` | DTOs — jedyne obiekty przesyłane między warstwami |
| `Alarm112.Application` | Interfejsy i serwisy (logika biznesowa) |
| `Alarm112.Infrastructure` | Persistence (`InMemorySessionStore`) |
| `Alarm112.Api` | Minimal API endpoints + SignalR Hub |
| `Alarm112.AdminWeb` | Panel admina (Blazor/Minimal API) |

Zależności: `Api → Application → Domain`. `Contracts` jest współdzielone.

---

## Znane problemy

- Jeśli build kończy się błędem `CS2012 (plik zajęty)`, ustal, który proces korzysta z pliku,
  i zamknij go tylko po upewnieniu się, że nie przerwie innej pracy.
- Przy pierwszym uruchomieniu restore może pobrać ~300 MB pakietów NuGet.
