#!/usr/bin/env pwsh
# Static contract gate for the cross-platform game clients.
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$checks = @(
    @{ Path = "client-stride/Alarm112.Game/Scripts/Telemetry/ClientTelemetryClient.cs"; Pattern = "ConsentGranted"; Name = "Stride telemetry client is consent-gated" },
    @{ Path = "client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs"; Pattern = "TelemetryUrl|SetTelemetryConsent|ClaimRoleAsync|client.action.sent"; Name = "Stride network client wires telemetry and role claim" },
    @{ Path = "client-stride/Alarm112.Web/AlarmApiClient.cs"; Pattern = "TelemetryConsentGranted|/api/telemetry/events"; Name = "Blazor client wires telemetry endpoint" },
    @{ Path = "client-stride/Alarm112.Web/Pages/Index.razor"; Pattern = "telemetryConsent|Zgoda na anonimową telemetrię"; Name = "Blazor client exposes consent control" },
    @{ Path = "client-stride/Alarm112.Android/Properties/AndroidManifest.xml"; Pattern = "android.permission.INTERNET"; Name = "Mobile client can reach API" }
)
$failed = 0
foreach ($check in $checks) {
    $file = Join-Path $root $check.Path
    if (-not (Test-Path -LiteralPath $file) -or -not (Select-String -LiteralPath $file -Pattern $check.Pattern -Quiet)) {
        Write-Host "FAIL: $($check.Name)" -ForegroundColor Red
        $failed++
    } else {
        Write-Host "OK: $($check.Name)" -ForegroundColor Green
    }
}
if ($failed -gt 0) { throw "$failed client contract check(s) failed." }
Write-Host "Client contract checks passed." -ForegroundColor Green
