#!/usr/bin/env pwsh
param([switch]$Force)
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

if (-not (Test-Path (Join-Path $RepoRoot ".env"))) {
    Copy-Item (Join-Path $RepoRoot ".env.example") (Join-Path $RepoRoot ".env")
    Write-WarnLine "Created .env from .env.example."
}
Import-DotEnv
if (-not $Force) {
    $answer = Read-Host "This removes local Docker database and Redis volumes. Type RESET to continue"
    if ($answer -ne "RESET") {
        Write-WarnLine "Reset cancelled."
        exit 0
    }
}

Write-Step "Removing Docker stack volumes"
$code = Invoke-Compose -Arguments @("down", "-v", "--remove-orphans")
if ($code -ne 0) { throw "docker compose down -v failed" }
Write-Ok "Database and Redis volumes removed"

Write-Step "Reinitializing database"
& "$PSScriptRoot/db-init.ps1"
