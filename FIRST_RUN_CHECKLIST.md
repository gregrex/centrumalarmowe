# FIRST_RUN_CHECKLIST.md

Use this checklist on a fresh machine.

1. Install prerequisites:
   - Stable .NET SDK selected by `global.json` (10.0.302 or an eligible later feature band)
   - Docker Desktop or Docker Engine with Compose v2
   - PowerShell 7 recommended
2. Clone the repository.
3. Create configuration:

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
```

4. Run preflight:

```powershell
.\tools\check-prerequisites.ps1
```

5. Start locally:

```powershell
.\tools\run-local.ps1
.\tools\verify-running.ps1
# Check the URLs and admin login listed below while the stack is running.
.\tools\stop-local.ps1
```

6. Start with Docker:

```powershell
.\tools\run-docker.ps1
.\tools\verify-running.ps1
# Check the URLs and admin login listed below while the stack is running.
.\tools\stop-docker.ps1
```

7. Optional PostgreSQL local mode:

```powershell
notepad .env
# set USE_POSTGRES_LOCAL=true
.\tools\db-init.ps1
.\tools\run-local.ps1
.\tools\verify-running.ps1
.\tools\stop-local.ps1
```

8. While either stack is running, confirm these URLs work (adjust ports if configured differently):
   - http://localhost:5080/health/live
   - http://localhost:5080/health/ready
   - http://localhost:5080/swagger
   - http://localhost:5081/app
   - http://localhost:5081/admin

9. Confirm admin login uses `ADMIN_USERNAME` and `ADMIN_PASSWORD` from `.env`.
