#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

$failures = [System.Collections.Generic.List[string]]::new()
function Add-Failure([string]$Message) { $failures.Add($Message); Write-FailLine $Message }

Initialize-RuntimeDirectories
$cfg = Set-Alarm112RuntimeEnvironment

Write-Step "Checking required tools"
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($null -eq $dotnet) {
    Add-Failure "dotnet SDK is not installed or not on PATH."
} else {
    $sdks = @(dotnet --list-sdks)
    if ($sdks -match "^10\.") { Write-Ok "dotnet SDK 10.x found" }
    else { Add-Failure "dotnet SDK 10.x is required. Installed SDKs: $($sdks -join ', ')" }
}

$docker = Get-Command docker -ErrorAction SilentlyContinue
if ($null -eq $docker) {
    Write-WarnLine "Docker CLI not found. Local in-memory run can still work; Docker run cannot."
} else {
    Write-Ok "docker CLI found"
    docker compose version | Out-Null
    if ($LASTEXITCODE -eq 0) { Write-Ok "docker compose found" }
    else { Add-Failure "docker compose is not available." }
}

Write-Step "Checking configuration"
$envPath = Join-Path $RepoRoot ".env"
if (Test-Path $envPath) {
    Write-Ok ".env exists"
} else {
    Write-WarnLine ".env does not exist. Copy .env.example to .env before Docker or PostgreSQL runs."
}

$jwt = Get-EnvValue "JWT_SIGNING_KEY" ""
if ($jwt.Length -ge 32) { Write-Ok "JWT_SIGNING_KEY length OK" }
else { Add-Failure "JWT_SIGNING_KEY must be at least 32 characters." }

$adminPass = Get-EnvValue "ADMIN_PASSWORD" ""
if ($adminPass.Length -ge 12) { Write-Ok "ADMIN_PASSWORD length OK" }
else { Add-Failure "ADMIN_PASSWORD must be at least 12 characters." }

Write-Step "Checking host ports"
foreach ($port in @($cfg.ApiPort, $cfg.AdminPort, $cfg.DbPort, $cfg.RedisPort)) {
    if (Test-TcpPortFree ([int]$port)) { Write-Ok "localhost:$port is free" }
    else { Write-WarnLine "localhost:$port is already in use; change it in .env if this is not expected." }
}

Write-Step "Checking repository content"
foreach ($path in @("Alarm112.sln", "src/Alarm112.Api", "src/Alarm112.AdminWeb", "db/schema", "db/seeds", "data")) {
    if (Test-Path (Join-Path $RepoRoot $path)) { Write-Ok $path }
    else { Add-Failure "Missing $path" }
}

if ($failures.Count -gt 0) {
    Write-Host "`nPrerequisite check failed ($($failures.Count) issue(s))." -ForegroundColor Red
    exit 1
}

Write-Host "`nPrerequisite check passed." -ForegroundColor Green
