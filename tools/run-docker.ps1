#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

Initialize-RuntimeDirectories
if (-not (Test-Path (Join-Path $RepoRoot ".env"))) {
    Copy-Item (Join-Path $RepoRoot ".env.example") (Join-Path $RepoRoot ".env")
    Write-WarnLine "Created .env from .env.example. Review secrets before production use."
}
$cfg = Set-Alarm112RuntimeEnvironment

Write-Step "Building and starting Docker stack"
$code = Invoke-Compose -Arguments @("up", "-d", "--build")
if ($code -ne 0) { throw "docker compose up failed" }

if (-not (Wait-HttpOk "http://localhost:$($cfg.ApiPort)/health" 120)) {
    throw "API container did not become healthy."
}
if (-not (Wait-HttpOk "http://localhost:$($cfg.AdminPort)/health" 90)) {
    throw "AdminWeb container did not become healthy."
}

Write-Host "`nDocker stack is running:"
Write-Host "  API:     http://localhost:$($cfg.ApiPort)"
Write-Host "  App:     http://localhost:$($cfg.AdminPort)/app"
Write-Host "  Admin:   http://localhost:$($cfg.AdminPort)/admin"
Write-Host "  Compose: docker compose --env-file .env -f infra/docker-compose.yml ps"
