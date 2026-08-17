#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/startup-common.ps1"

Initialize-RuntimeDirectories
foreach ($name in @("admin", "api")) {
    $pidPath = Join-Path $RuntimeDir "$name.pid"
    if (-not (Test-Path $pidPath)) {
        Write-WarnLine "No $name pid file found."
        continue
    }

    $pidValue = (Get-Content $pidPath | Select-Object -First 1)
    $process = Get-Process -Id $pidValue -ErrorAction SilentlyContinue
    if ($null -ne $process) {
        Write-Step "Stopping $name (PID $pidValue)"
        Stop-Process -Id $pidValue -Force
        Write-Ok "$name stopped"
    } else {
        Write-WarnLine "$name process $pidValue is not running."
    }

    Remove-Item -LiteralPath $pidPath -Force
}
