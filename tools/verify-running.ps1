#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

Initialize-RuntimeDirectories
$cfg = Set-Alarm112RuntimeEnvironment
$failures = [System.Collections.Generic.List[string]]::new()
function Add-Failure([string]$Message) { $failures.Add($Message); Write-FailLine $Message }

$api = "http://localhost:$($cfg.ApiPort)"
$admin = "http://localhost:$($cfg.AdminPort)"

Write-Step "Checking API health"
try {
    $live = Invoke-RestMethod "$api/health/live" -TimeoutSec 5
    $ready = Invoke-RestMethod "$api/health/ready" -TimeoutSec 10
    if ($live.ok -eq $true) { Write-Ok "API live" } else { Add-Failure "API live returned ok=false" }
    if ($ready.ok -eq $true) { Write-Ok "API ready ($($ready.status))" } else { Add-Failure "API ready returned ok=false" }
} catch { Add-Failure "API health failed: $_" }

Write-Step "Checking content and demo endpoints"
foreach ($path in @("/api/v1/content/validate", "/api/v1/home-hub", "/api/v1/quickplay/bootstrap", "/api/v1/showcase-mission/demo")) {
    try {
        $response = Invoke-WebRequest "$api$path" -UseBasicParsing -TimeoutSec 10
        if ($response.StatusCode -eq 200) { Write-Ok "GET $path" } else { Add-Failure "GET $path returned $($response.StatusCode)" }
    } catch { Add-Failure "GET $path failed: $_" }
}

Write-Step "Checking session smoke flow"
try {
    $created = Invoke-RestMethod -Method POST -Uri "$api/api/v1/sessions/demo" -ContentType "application/json" -Body "{}" -TimeoutSec 10
    $sid = [string]$created.sessionId
    if ([string]::IsNullOrWhiteSpace($sid)) { throw "missing sessionId" }
    $snapshot = Invoke-RestMethod "$api/api/v1/sessions/$sid" -TimeoutSec 10
    if (($snapshot.roles | Measure-Object).Count -lt 4) { throw "expected four role slots" }
    Write-Ok "demo session created: $sid"
} catch { Add-Failure "session smoke flow failed: $_" }

Write-Step "Checking AdminWeb"
try {
    $health = Invoke-RestMethod "$admin/health" -TimeoutSec 5
    if ($health.ok -eq $true) { Write-Ok "AdminWeb health" } else { Add-Failure "AdminWeb health returned ok=false" }
} catch { Add-Failure "AdminWeb health failed: $_" }

foreach ($path in @("/", "/app")) {
    try {
        $response = Invoke-WebRequest "$admin$path" -UseBasicParsing -TimeoutSec 10
        if ($response.StatusCode -eq 200) { Write-Ok "GET AdminWeb $path" } else { Add-Failure "GET AdminWeb $path returned $($response.StatusCode)" }
    } catch { Add-Failure "GET AdminWeb $path failed: $_" }
}

try {
    $headers = @{ Authorization = Get-BasicAuthHeader $cfg.AdminUsername $cfg.AdminPassword }
    $response = Invoke-WebRequest "$admin/admin" -Headers $headers -UseBasicParsing -TimeoutSec 10
    if ($response.StatusCode -eq 200) { Write-Ok "GET /admin with Basic Auth" } else { Add-Failure "GET /admin returned $($response.StatusCode)" }
} catch { Add-Failure "GET /admin failed: $_" }

if ($failures.Count -gt 0) {
    Write-Host "`nRunning verification failed ($($failures.Count) issue(s))." -ForegroundColor Red
    exit 1
}

Write-Host "`nRunning verification passed." -ForegroundColor Green
