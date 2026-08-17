# STARTUP_AUDIT.md

Date: 2026-06-02

## Scope

Audit and remediation for first-run onboarding, local run, Docker run, environment configuration, database initialization, smoke verification, and troubleshooting.

## Findings

| Area | Finding | Status |
|---|---|---|
| `.env` | Root `.env.example` only listed ports and did not document secrets, auth, DB, Redis, or local mode. | Fixed |
| Docker Redis | Compose used `Redis__Connection`, but the API reads `Redis__Url` or `REDIS_URL`; Redis/backplane could be silently disabled. | Fixed |
| Local run | Existing `boot-local.ps1` printed hints but did not start API/AdminWeb. | Fixed with `tools/run-local.ps1` |
| Docker run | Existing instructions mixed `infra/.env` and root paths. | Fixed with root `.env` and `run-docker.ps1` |
| Stop flow | No predictable stop command for local background processes. | Fixed with `tools/stop-local.ps1` |
| DB lifecycle | Migrations/seeds existed and API ran them, but there was no explicit db init/reset flow. | Fixed with `tools/db-init.ps1` and `tools/db-reset.ps1` |
| Smoke test | Existing smoke scripts were version-specific and partly static. | Fixed with `tools/verify-running.ps1` |
| Documentation | First-run docs were fragmented. | Fixed with RUN/ENV/checklist/troubleshooting docs |

## Implemented Scripts

- `tools/check-prerequisites.ps1`
- `tools/run-local.ps1`
- `tools/run-docker.ps1`
- `tools/verify-running.ps1`
- `tools/stop-local.ps1`
- `tools/stop-docker.ps1`
- `tools/db-init.ps1`
- `tools/db-reset.ps1`

## Startup Paths

### Local In-Memory

```powershell
Copy-Item .env.example .env
.\tools\check-prerequisites.ps1
.\tools\run-local.ps1
.\tools\verify-running.ps1
.\tools\stop-local.ps1
```

### Local PostgreSQL/Redis

```powershell
Copy-Item .env.example .env
# set USE_POSTGRES_LOCAL=true
.\tools\db-init.ps1
.\tools\run-local.ps1
.\tools\verify-running.ps1
.\tools\stop-local.ps1
```

### Docker

```powershell
Copy-Item .env.example .env
.\tools\run-docker.ps1
.\tools\verify-running.ps1
.\tools\stop-docker.ps1
```

## Migration And Seed Strategy

The API uses DbUp at startup when `ConnectionStrings__Main` is configured:

- schema scripts: `db/schema`
- demo seed scripts: `db/seeds`
- schema journal table: `public.schema_migrations`
- seed journal table: `public.seed_migrations`

`db-init.ps1` starts PostgreSQL/Redis and launches the API once to apply migrations and seeds.

## Verification Performed

- `tools/check-prerequisites.ps1` passes with development defaults.

Further full local/Docker startup verification should be run after dependency restore/build is available on the target machine:

```powershell
.\tools\run-local.ps1
.\tools\verify-running.ps1
.\tools\stop-local.ps1
.\tools\run-docker.ps1
.\tools\verify-running.ps1
.\tools\stop-docker.ps1
```

## Remaining Operational Notes

- `.env.example` contains local demo secrets only. Production must override passwords and JWT signing key.
- The project targets `net10.0`; first-run users must install .NET SDK 10.x.
- Docker images use stable `mcr.microsoft.com/dotnet/*:10.0`, PostgreSQL 16, and Redis 7.
