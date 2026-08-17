#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

if (-not (Test-Path (Join-Path $RepoRoot ".env"))) {
    Copy-Item (Join-Path $RepoRoot ".env.example") (Join-Path $RepoRoot ".env")
    Write-WarnLine "Created .env from .env.example."
}
Import-DotEnv
Write-Step "Stopping Docker stack"
$code = Invoke-Compose -Arguments @("down")
if ($code -ne 0) { throw "docker compose down failed" }
Write-Ok "Docker stack stopped"
