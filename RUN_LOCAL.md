# RUN_LOCAL.md

Local run starts the API and AdminWeb from source. By default it uses an in-memory session store, so it does not require PostgreSQL or Redis.

## Quick Start

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
.\tools\check-prerequisites.ps1
.\tools\run-local.ps1
.\tools\verify-running.ps1
```

Open:

- API: http://localhost:5080
- Swagger: http://localhost:5080/swagger
- App dashboard: http://localhost:5081/app
- Admin panel: http://localhost:5081/admin

Demo admin credentials are read from `.env`:

- username: `ADMIN_USERNAME`
- password: `ADMIN_PASSWORD`

Stop local processes:

```powershell
.\tools\stop-local.ps1
```

## Local With PostgreSQL And Redis

Set this in `.env`:

```env
USE_POSTGRES_LOCAL=true
```

Then run:

```powershell
.\tools\db-init.ps1
.\tools\run-local.ps1
.\tools\verify-running.ps1
```

When `USE_POSTGRES_LOCAL=true`, `run-local.ps1` starts `db` and `redis` from Docker Compose, then runs the API with:

- `ConnectionStrings__Main=Host=localhost;Port=$DB_PORT;...`
- `Redis__Url=localhost:$REDIS_PORT,password=$REDIS_PASSWORD`

The API applies all SQL files from `db/schema` and `db/seeds` during startup through DbUp.

## Logs And PID Files

Runtime files are created under `.runtime/`:

- `.runtime/api.pid`
- `.runtime/admin.pid`
- `.runtime/logs/api.out.log`
- `.runtime/logs/api.err.log`
- `.runtime/logs/admin.out.log`
- `.runtime/logs/admin.err.log`

If a service does not start, inspect the matching `.err.log` first.

## Useful Commands

```powershell
.\tools\check-prerequisites.ps1
.\tools\run-local.ps1
.\tools\verify-running.ps1
.\tools\stop-local.ps1
.\tools\db-init.ps1
```

The reset command `./tools/db-reset.ps1` removes the PostgreSQL and Redis Docker volumes before reinitializing them; use it only when the local data can be discarded. It asks for confirmation unless `-Force` is supplied.
