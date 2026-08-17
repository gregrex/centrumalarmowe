$root = Split-Path -Parent $PSScriptRoot
$checks = @(
  "docs/implementation/48_V26_REAL_ANDROID_BUILD_AND_BUGFIX_FREEZE_SCOPE.md",
  "src/Alarm112.Application/Services/RealAndroidBuildService.cs",
  "src/Alarm112.Contracts/RealAndroidBuildDto.cs",
  "data/content/real-android-build.v1.json",
  "data/reference/reference-data.v26.realandroid.json",
  "src/Alarm112.Application/Factories/ShowcaseSessionFactory.cs",
  "src/Alarm112.Contracts/BugfixFreezeDto.cs"
)
foreach ($check in $checks) {
  if (-not (Test-Path (Join-Path $root $check))) { throw "Missing $check" }
}

$apiBase = $env:SMOKE_API_BASE
if ([string]::IsNullOrWhiteSpace($apiBase)) {
  $defaultApi = "http://localhost:5080"
  try {
    Invoke-RestMethod "$defaultApi/health/live" -TimeoutSec 2 -ErrorAction Stop | Out-Null
    $apiBase = $defaultApi
  } catch {
    $apiBase = $null
  }
}

if (-not [string]::IsNullOrWhiteSpace($apiBase)) {
  $live    = Invoke-RestMethod "$apiBase/health/live"  -TimeoutSec 5
  $ready   = Invoke-RestMethod "$apiBase/health/ready" -TimeoutSec 5
  $content = Invoke-RestMethod "$apiBase/api/content/validate" -TimeoutSec 10

  if (-not $live.ok)  { throw "Live health check failed at $apiBase/health/live" }
  if (-not $ready.ok) { throw "Readiness health check failed at $apiBase/health/ready" }
  if (-not ($content.PSObject.Properties.Name -contains "isValid")) { throw "Content validation payload missing isValid." }

  # V26: showcase session start
  $showcase = Invoke-RestMethod "$apiBase/api/v26/showcase/start" -Method POST -TimeoutSec 10
  if ([string]::IsNullOrWhiteSpace($showcase.sessionId)) { throw "POST /api/v26/showcase/start returned no sessionId" }
  $sid = $showcase.sessionId

  # V26: operator intake (live)
  $opIntake = Invoke-RestMethod "$apiBase/api/v26/operator-intake/$sid" -TimeoutSec 5
  if ($null -eq $opIntake) { throw "GET /api/v26/operator-intake/$sid returned null" }

  # V26: dispatcher status (live)
  $dispStatus = Invoke-RestMethod "$apiBase/api/v26/dispatcher-status/$sid" -TimeoutSec 5
  if ($null -eq $dispStatus) { throw "GET /api/v26/dispatcher-status/$sid returned null" }

  # V26: coordinator status (live)
  $coordStatus = Invoke-RestMethod "$apiBase/api/v26/coordinator-status/$sid" -TimeoutSec 5
  if ($null -eq $coordStatus) { throw "GET /api/v26/coordinator-status/$sid returned null" }

  # V26: crisis status (live)
  $crisisStatus = Invoke-RestMethod "$apiBase/api/v26/crisis-status/$sid" -TimeoutSec 5
  if ($null -eq $crisisStatus) { throw "GET /api/v26/crisis-status/$sid returned null" }

  # V26: bot activity log (live)
  $botActivity = Invoke-RestMethod "$apiBase/api/v26/bot-activity/$sid" -TimeoutSec 5
  if ($botActivity.sessionId -ne $sid) { throw "GET /api/v26/bot-activity/$sid returned wrong sessionId" }

  # V26: bugfix freeze
  $freeze = Invoke-RestMethod "$apiBase/api/v26/bugfix-freeze" -TimeoutSec 5
  if ([string]::IsNullOrWhiteSpace($freeze.freezeLabel)) { throw "GET /api/v26/bugfix-freeze returned no freezeLabel" }

  # Content verify (bypass execution policy)
  $contentVerifyPath = Join-Path $root "tools\content-verify.ps1"
  if (Test-Path $contentVerifyPath) {
    powershell -ExecutionPolicy Bypass -File $contentVerifyPath
  }

  Write-Host "smoke-v26 ok (live HTTP checks against $apiBase, showcaseSession=$sid)"
} else {
  Write-Host "smoke-v26 ok (static checks only; API not running)"
}
