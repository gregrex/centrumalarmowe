# TROUBLESHOOTING.md

## `dotnet SDK 10.x is required`

Install a stable .NET SDK compatible with `global.json`: 10.0.302 or an eligible later feature band. Prerelease SDKs are disabled there.

Check installed SDKs:

```powershell
dotnet --list-sdks
```

## Port Is Already In Use

`check-prerequisites.ps1` reports busy ports. Change ports in `.env`:

```env
API_PORT=5082
ADMIN_PORT=5083
DB_PORT=55432
REDIS_PORT=56379
```

Then restart the stack.

## Admin Panel Returns 401

Use Basic Auth credentials from `.env`:

```env
ADMIN_USERNAME=admin
ADMIN_PASSWORD=AdminDemoPass_12345
```

The password must be at least 12 characters.

## Docker API Container Fails On Startup

Inspect logs:

```powershell
docker compose --env-file .env -f infra\docker-compose.yml logs api
```

Common causes:

- `POSTGRES_PASSWORD` missing
- `REDIS_PASSWORD` missing
- `JWT_SIGNING_KEY` shorter than 32 characters
- database volume contains old incompatible state

If the local data can be discarded, the following reset removes the PostgreSQL and Redis Docker volumes and reinitializes the database. It asks for confirmation unless `-Force` is supplied:

```powershell
.\tools\db-reset.ps1
```

## Redis Appears Unused

The expected app configuration key is `Redis__Url`. Docker Compose maps it from `.env` as:

```env
REDIS_PASSWORD=...
```

and passes:

```text
Redis__Url=redis:6379,password=...
```

Do not use `Redis__Connection`; the API does not read that key.

## Local Logs

`run-local.ps1` writes logs to:

- `.runtime/logs/api.out.log`
- `.runtime/logs/api.err.log`
- `.runtime/logs/admin.out.log`
- `.runtime/logs/admin.err.log`

If a PID file remains after a crash, run:

```powershell
.\tools\stop-local.ps1
```

## API Ready Returns 503

Check content and database:

```powershell
.\tools\content-verify.ps1
.\tools\db-init.ps1
```

For in-memory local mode, the ready endpoint should not require PostgreSQL.

## Docker Build Cannot Pull Images

Confirm Docker has network access and can pull:

```powershell
docker pull mcr.microsoft.com/dotnet/aspnet:10.0
docker pull postgres:16
docker pull redis:7
```

If this fails, fix Docker/network access before running the project scripts again.
