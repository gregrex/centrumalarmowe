#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

Initialize-RuntimeDirectories
$cfg = Set-Alarm112RuntimeEnvironment
Write-Step "Restoring projects into .runtime"
foreach ($project in @("src/Alarm112.Api/Alarm112.Api.csproj", "src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj")) {
    $restoreArgs = @("restore", $project, "--ignore-failed-sources") + (Get-DotnetBuildArguments)
    & dotnet @restoreArgs
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed for $project" }
}

Write-Step "Building projects"
foreach ($project in @("src/Alarm112.Api/Alarm112.Api.csproj", "src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj")) {
    & dotnet build $project -c Debug --no-restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed for $project" }
}

if ($cfg.UsePostgresLocal) {
    Write-Step "Starting local dependencies through Docker"
    $code = Invoke-Compose -Arguments @("up", "-d", "db", "redis")
    if ($code -ne 0) { throw "docker compose failed while starting db/redis" }
}

Write-Step "Starting API on http://localhost:$($cfg.ApiPort)"
[Environment]::SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:$($cfg.ApiPort)", "Process")
 [Environment]::SetEnvironmentVariable("DOTNET_ENVIRONMENT", (Get-EnvValue "ASPNETCORE_ENVIRONMENT" "Development"), "Process")
$apiOut = Join-Path $LogDir "api.out.log"
$apiErr = Join-Path $LogDir "api.err.log"
$apiDll = Join-Path $RepoRoot "artifacts/bin/Alarm112.Api/Debug/net10.0/Alarm112.Api.dll"
$api = Start-Process dotnet -ArgumentList @("`"$apiDll`"") -WorkingDirectory $RepoRoot -RedirectStandardOutput $apiOut -RedirectStandardError $apiErr -PassThru -WindowStyle Hidden
$api.Id | Set-Content (Join-Path $RuntimeDir "api.pid")

if (-not (Wait-HttpOk "http://localhost:$($cfg.ApiPort)/health/live" 90)) {
    throw "API did not become healthy. See $apiOut and $apiErr"
}
Write-Ok "API is healthy"

Write-Step "Starting AdminWeb on http://localhost:$($cfg.AdminPort)"
[Environment]::SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:$($cfg.AdminPort)", "Process")
[Environment]::SetEnvironmentVariable("ApiBaseUrl", "http://localhost:$($cfg.ApiPort)", "Process")
 [Environment]::SetEnvironmentVariable("DOTNET_ENVIRONMENT", (Get-EnvValue "ASPNETCORE_ENVIRONMENT" "Development"), "Process")
$adminOut = Join-Path $LogDir "admin.out.log"
$adminErr = Join-Path $LogDir "admin.err.log"
$adminDll = Join-Path $RepoRoot "artifacts/bin/Alarm112.AdminWeb/Debug/net10.0/Alarm112.AdminWeb.dll"
$admin = Start-Process dotnet -ArgumentList @("`"$adminDll`"") -WorkingDirectory $RepoRoot -RedirectStandardOutput $adminOut -RedirectStandardError $adminErr -PassThru -WindowStyle Hidden
$admin.Id | Set-Content (Join-Path $RuntimeDir "admin.pid")

if (-not (Wait-HttpOk "http://localhost:$($cfg.AdminPort)/health" 60)) {
    throw "AdminWeb did not become healthy. See $adminOut and $adminErr"
}
Write-Ok "AdminWeb is healthy"

Write-Host "`nLocal stack is running:"
Write-Host "  API:      http://localhost:$($cfg.ApiPort)"
Write-Host "  Swagger:  http://localhost:$($cfg.ApiPort)/swagger"
Write-Host "  App:      http://localhost:$($cfg.AdminPort)/app"
Write-Host "  Admin:    http://localhost:$($cfg.AdminPort)/admin"
Write-Host "  Logs:     $LogDir"
