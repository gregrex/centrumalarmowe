# RUN_DOCKER.md

Docker run starts the full stack:

- `api`
- `admin`
- `db` PostgreSQL 16
- `redis` Redis 7

The API container applies database migrations and demo seeds at startup.

## Quick Start

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
.\tools\check-prerequisites.ps1
.\tools\run-docker.ps1
.\tools\verify-running.ps1
```

Open:

- API: http://localhost:5080
- Swagger: http://localhost:5080/swagger
- App dashboard: http://localhost:5081/app
- Admin panel: http://localhost:5081/admin

Stop containers:

```powershell
.\tools\stop-docker.ps1
```

## Compose Command

The scripts use:

```powershell
docker compose --env-file .env -f infra\docker-compose.yml up -d --build
```

Use the same form for manual inspection:

```powershell
docker compose --env-file .env -f infra\docker-compose.yml ps
docker compose --env-file .env -f infra\docker-compose.yml logs api
docker compose --env-file .env -f infra\docker-compose.yml logs admin
```

## Reset Database

This removes Docker volumes for PostgreSQL and Redis, then applies migrations and seeds again:

```powershell
.\tools\db-reset.ps1
```

For non-interactive use:

```powershell
.\tools\db-reset.ps1 -Force
```

## Port Changes

Change ports in `.env`:

```env
API_PORT=5080
ADMIN_PORT=5081
DB_PORT=5432
REDIS_PORT=6379
```

Then restart:

```powershell
.\tools\stop-docker.ps1
.\tools\run-docker.ps1
```
