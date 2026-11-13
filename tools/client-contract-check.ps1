#!/usr/bin/env pwsh
# Static contract gate for the cross-platform game clients.
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$checks = @(
    @{ Path = "client-stride/Alarm112.Game/Scripts/Telemetry/ClientTelemetryClient.cs"; Pattern = "ConsentGranted"; Name = "Stride telemetry client is consent-gated" },
    @{ Path = "client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs"; Pattern = "TelemetryUrl|SetTelemetryConsent|ClaimRoleAsync|client.action.sent"; Name = "Stride network client wires telemetry and role claim" },
    @{ Path = "client-stride/Alarm112.Web/AlarmApiClient.cs"; Pattern = "TelemetryConsentGranted|/api/v1/telemetry/events"; Name = "Blazor client wires telemetry endpoint" },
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

$bundleConfigurations = @(@("Debug", "Release") | Where-Object {
    Test-Path -LiteralPath (Join-Path $root "artifacts/bin/Alarm112.AdminWeb/$_/net10.0/wwwroot/game/index.html")
})
if ($bundleConfigurations.Count -eq 0) {
    Write-Host "FAIL: no built AdminWeb /game bundle found under artifacts/bin" -ForegroundColor Red
    $failed++
} else {
    foreach ($configuration in $bundleConfigurations) {
        $frameworkPath = Join-Path $root "artifacts/bin/Alarm112.AdminWeb/$configuration/net10.0/wwwroot/game/_framework"
        $dotnetJsPath = Join-Path $frameworkPath "dotnet.js"
        if (-not (Test-Path -LiteralPath $dotnetJsPath)) {
            Write-Host "FAIL: $configuration /game bundle is missing _framework/dotnet.js" -ForegroundColor Red
            $failed++
            continue
        }

        $dotnetJs = Get-Content -LiteralPath $dotnetJsPath -Raw
        $icuAssets = @([regex]::Matches($dotnetJs, '"name"\s*:\s*"(icudt_[^"]+\.dat)"') |
            ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        if ($icuAssets.Count -eq 0) {
            Write-Host "FAIL: $configuration dotnet.js does not declare any ICU assets" -ForegroundColor Red
            $failed++
            continue
        }

        foreach ($asset in $icuAssets) {
            $assetPath = Join-Path $frameworkPath $asset
            if (-not (Test-Path -LiteralPath $assetPath -PathType Leaf) -or (Get-Item -LiteralPath $assetPath).Length -le 0) {
                Write-Host "FAIL: $configuration /game bundle is missing runtime asset $asset" -ForegroundColor Red
                $failed++
            } else {
                Write-Host "OK: $configuration /game runtime asset $asset" -ForegroundColor Green
            }
        }
    }
}
if ($failed -gt 0) { throw "$failed client contract check(s) failed." }
Write-Host "Client contract checks passed." -ForegroundColor Green
