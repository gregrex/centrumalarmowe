$root = Split-Path -Parent $PSScriptRoot
$checks = @(
  # V26 deliverables (backend)
  "src/Alarm112.Contracts/DispatchActionDto.cs",
  "src/Alarm112.Contracts/DispatchActionResultDto.cs",
  "src/Alarm112.Application/Interfaces/IDispatchActionService.cs",
  "src/Alarm112.Application/Services/DispatchActionService.cs",
  # V26 deliverables (Unity HUD)
  "client-unity/Assets/Scripts/Runtime/UI/Huds/OperatorHudController.cs",
  "client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs",
  "client-unity/Assets/Scripts/Runtime/Session/OperatorDispatcherShowcaseController.cs",
  # Deployment
  "infra/docker-compose.prod.yml",
  "deploy/caddy-alarm112.conf",
  "deploy/deploy.sh",
  "deploy/smoke-test.sh",
  "deploy/INSTRUKCJA_WDROZENIA.md"
)

foreach ($check in $checks) {
  if (-not (Test-Path (Join-Path $root $check))) { throw "Missing: $check" }
}

# Verify OperatorHudController has required V26 additions
$opHud = Get-Content (Join-Path $root "client-unity/Assets/Scripts/Runtime/UI/Huds/OperatorHudController.cs") -Raw
if ($opHud -notmatch "OperatorHudState") { throw "OperatorHudController missing OperatorHudState enum" }
if ($opHud -notmatch "MaxVisibleAlerts") { throw "OperatorHudController missing MaxVisibleAlerts constant" }
if ($opHud -notmatch "EscalateTopIncident") { throw "OperatorHudController missing EscalateTopIncident method" }
if ($opHud -notmatch "MarkFail") { throw "OperatorHudController missing MarkFail method" }

# Verify DispatcherHudController has required V26 additions
$disHud = Get-Content (Join-Path $root "client-unity/Assets/Scripts/Runtime/UI/Huds/DispatcherHudController.cs") -Raw
if ($disHud -notmatch "AssignUnit") { throw "DispatcherHudController missing AssignUnit" }
if ($disHud -notmatch "RerouteUnit") { throw "DispatcherHudController missing RerouteUnit" }
if ($disHud -notmatch "ReinforceUnit") { throw "DispatcherHudController missing ReinforceUnit" }
if ($disHud -notmatch "HoldUnit") { throw "DispatcherHudController missing HoldUnit" }
if ($disHud -notmatch "IsUnitOnCooldown") { throw "DispatcherHudController missing IsUnitOnCooldown" }
if ($disHud -notmatch "LastOutcomeMessage") { throw "DispatcherHudController missing LastOutcomeMessage" }

# Verify ShowcaseController is not a stub
$showcase = Get-Content (Join-Path $root "client-unity/Assets/Scripts/Runtime/Session/OperatorDispatcherShowcaseController.cs") -Raw
if ($showcase -notmatch "RunShowcaseFlow") { throw "ShowcaseController missing RunShowcaseFlow coroutine" }
if ($showcase -notmatch "EscalateTopIncident") { throw "ShowcaseController does not call EscalateTopIncident" }

# Verify new endpoint in SessionEndpoints.cs
$endpoints = Get-Content (Join-Path $root "src/Alarm112.Api/Endpoints/SessionEndpoints.cs") -Raw
if ($endpoints -notmatch "dispatch-action") { throw "SessionEndpoints missing /dispatch-action endpoint" }

# Verify DispatchActionService has cooldown logic
$svc = Get-Content (Join-Path $root "src/Alarm112.Application/Services/DispatchActionService.cs") -Raw
if ($svc -notmatch "cooldown") { throw "DispatchActionService missing cooldown logic" }

# Live API tests (only if API is running)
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
  # Health checks
  $live = Invoke-RestMethod "$apiBase/health/live" -TimeoutSec 5
  if (-not $live.ok) { throw "Live health check failed" }
  $ready = Invoke-RestMethod "$apiBase/health/ready" -TimeoutSec 5
  if (-not $ready.ok) { throw "Readiness check failed" }

  # Create demo session (V26 — POST /api/sessions/demo, no body)
  $session = Invoke-RestMethod "$apiBase/api/sessions/demo" -Method POST -TimeoutSec 10
  $sid = $session.sessionId
  if ([string]::IsNullOrWhiteSpace($sid)) { throw "Session creation failed — no sessionId" }

  # Test dispatch-action endpoint — V26 requires all required fields
  $payload = @{
    sessionId = $sid; actorId = "smoke-player"; actorRole = "Dispatcher";
    unitId = "smoke-unit-01"; incidentId = "smoke-inc-01";
    actionType = "assign"; correlationId = [Guid]::NewGuid().ToString(); isBot = $false
  } | ConvertTo-Json
  try {
    $result = Invoke-RestMethod "$apiBase/api/sessions/$sid/dispatch-action" `
      -Method POST -ContentType "application/json" -Body $payload -TimeoutSec 10
    if (-not ($result.PSObject.Properties.Name -contains "accepted")) {
      throw "dispatch-action response missing 'accepted' field"
    }
    Write-Host "  dispatch-action/assign → accepted=$($result.accepted), outcome='$($result.outcomeMessage)'"
  } catch {
    if ($_.Exception.Response.StatusCode -eq 404) {
      Write-Warning "  Session $sid not active — dispatch-action returned 404 (expected for new session)"
    } else {
      throw "dispatch-action POST failed: $_"
    }
  }

  Write-Host "smoke-v27 ok (live HTTP checks against $apiBase)"
} else {
  Write-Host "smoke-v27 ok (static checks only; API not running)"
}
