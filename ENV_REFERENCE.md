# ENV_REFERENCE.md

All first-run settings live in `.env`. Start from `.env.example`.

| Variable | Default | Required | Used By | Description |
|---|---:|---|---|---|
| `COMPOSE_PROJECT_NAME` | `centrumalarmowe` | No | Docker | Compose project name and volume prefix. |
| `ASPNETCORE_ENVIRONMENT` | `Development` | No | API/Admin | Enables dev config and Swagger. |
| `API_PORT` | `5080` | No | Scripts/Docker | Host port for API. |
| `ADMIN_PORT` | `5081` | No | Scripts/Docker | Host port for AdminWeb. |
| `DB_PORT` | `5432` | No | Scripts/Docker | Host port for PostgreSQL. |
| `REDIS_PORT` | `6379` | No | Scripts/Docker | Host port for Redis. |
| `GATEWAY_PORT` | `5090` | No | Optional proxy | Reserved for gateway/proxy. |
| `POSTGRES_DB` | `alarm112` | Yes for Docker/Postgres | API/db | Database name. |
| `POSTGRES_USER` | `alarm112app` | Yes for Docker/Postgres | API/db | Database user. |
| `POSTGRES_PASSWORD` | demo value | Yes for Docker/Postgres | API/db | Database password. Change outside local dev. |
| `REDIS_PASSWORD` | demo value | Yes for Docker/Postgres | API/redis | Redis password. Change outside local dev. |
| `REQUIRE_AUTH` | `false` | No | API | Enforces JWT for API and SignalR when `true`. |
| `JWT_SIGNING_KEY` | demo value | Yes | API/Admin | JWT signing key. Must be at least 32 characters. |
| `JWT_ISSUER` | `Alarm112.Api` | No | API/Admin | JWT issuer. |
| `JWT_AUDIENCE` | `Alarm112.Client` | No | API/Admin | JWT audience. |
| `ADMIN_USERNAME` | `admin` | Yes | AdminWeb | Basic Auth username for `/admin`. |
| `ADMIN_PASSWORD` | demo value | Yes | AdminWeb | Basic Auth password for `/admin`; minimum 12 characters. |
| `USE_POSTGRES_LOCAL` | `false` | No | Scripts | When `true`, local dotnet run uses Docker PostgreSQL and Redis. |
| `API_BASE_URL` | `http://localhost:5080` | No | AdminWeb | API URL used by AdminWeb outside Docker. |
| `CORS_ALLOWED_ORIGINS` | local dev origins | No | API | Comma-separated allowed browser origins. |

## Derived Runtime Variables

The scripts convert `.env` into ASP.NET Core keys:

- `Security__Jwt__SigningKey`
- `Security__Jwt__Issuer`
- `Security__Jwt__Audience`
- `Security__RequireAuth`
- `AdminAuth__Username`
- `AdminAuth__Password`
- `ApiAuth__Jwt__SigningKey`
- `ApiAuth__Jwt__Issuer`
- `ApiAuth__Jwt__Audience`
- `ApiAuth__Role` (must be `Admin` for protected administrative API proxy calls)
- `DataProtection__KeysPath`
- `ApiBaseUrl`
- `ContentBundles__DataRoot`
- `ConnectionStrings__Main` when `USE_POSTGRES_LOCAL=true`
- `Redis__Url` when Redis is used
