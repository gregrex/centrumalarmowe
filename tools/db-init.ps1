#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

Initialize-RuntimeDirectories
if (-not (Test-Path (Join-Path $RepoRoot ".env"))) {
    Copy-Item (Join-Path $RepoRoot ".env.example") (Join-Path $RepoRoot ".env")
    Write-WarnLine "Created .env from .env.example."
}
$cfg = Set-Alarm112RuntimeEnvironment
Write-Step "Restoring API into .runtime"
$restoreArgs = @("restore", "src/Alarm112.Api/Alarm112.Api.csproj", "--ignore-failed-sources") + (Get-DotnetBuildArguments)
& dotnet @restoreArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed" }

Write-Step "Starting PostgreSQL and Redis"
$code = Invoke-Compose -Arguments @("up", "-d", "db", "redis")
if ($code -ne 0) { throw "docker compose failed while starting db/redis" }

Write-Step "Applying migrations and demo seeds through API startup"
[Environment]::SetEnvironmentVariable("ConnectionStrings__Main", "Host=localhost;Port=$($cfg.DbPort);Database=$(Get-EnvValue 'POSTGRES_DB' 'alarm112');Username=$(Get-EnvValue 'POSTGRES_USER' 'alarm112app');Password=$(Get-EnvValue 'POSTGRES_PASSWORD' 'Alarm112LocalDb_12345')", "Process")
[Environment]::SetEnvironmentVariable("Redis__Url", "localhost:$($cfg.RedisPort),password=$(Get-EnvValue 'REDIS_PASSWORD' 'Alarm112LocalRedis_12345')", "Process")
[Environment]::SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:5089", "Process")

$out = Join-Path $LogDir "db-init-api.out.log"
$err = Join-Path $LogDir "db-init-api.err.log"
$procArgs = @("run", "--no-restore", "--project", "src/Alarm112.Api/Alarm112.Api.csproj") + (Get-DotnetBuildArguments)
$proc = Start-Process dotnet -ArgumentList $procArgs -WorkingDirectory $RepoRoot -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -WindowStyle Hidden
try {
    if (-not (Wait-HttpOk "http://localhost:5089/health/ready" 120)) {
        throw "Migration API did not become ready. See $out and $err"
    }
    Write-Ok "Database schema migrations and seeds are applied"
} finally {
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
}
