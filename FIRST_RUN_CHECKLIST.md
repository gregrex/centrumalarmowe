# FIRST_RUN_CHECKLIST.md

Use this checklist on a fresh machine.

1. Install prerequisites:
   - .NET SDK 10.x
   - Docker Desktop or Docker Engine with Compose v2
   - PowerShell 7 recommended
2. Clone the repository.
3. Create configuration:

```powershell
Copy-Item .env.example .env
```

4. Run preflight:

```powershell
.\tools\check-prerequisites.ps1
```

5. Start locally:

```powershell
.\tools\run-local.ps1
.\tools\verify-running.ps1
.\tools\stop-local.ps1
```

6. Start with Docker:

```powershell
.\tools\run-docker.ps1
.\tools\verify-running.ps1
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

8. Confirm these URLs work:
   - http://localhost:5080/health/live
   - http://localhost:5080/health/ready
   - http://localhost:5080/swagger
   - http://localhost:5081/app
   - http://localhost:5081/admin

9. Confirm admin login uses `ADMIN_USERNAME` and `ADMIN_PASSWORD` from `.env`.
