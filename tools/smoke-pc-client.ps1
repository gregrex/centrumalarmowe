param(
  [string]$ExePath = "",
  [int]$WaitSeconds = 30,
  [int]$ObserveSeconds = 6
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not $ExePath) {
  $ExePath = Join-Path $root "client-stride/Alarm112.Windows/bin/Release/net10.0-windows7.0/Alarm112.Windows.exe"
}
if (-not (Test-Path -LiteralPath $ExePath)) {
  throw "Missing client executable: $ExePath (build client-stride/Alarm112.Stride.sln -c Release first)"
}
$ExePath = (Resolve-Path -LiteralPath $ExePath).Path
$workingDir = Split-Path -Parent $ExePath

function Stop-ClientProcess {
  param([int]$ProcessId)

  Stop-Process -Id $ProcessId -Force -ErrorAction SilentlyContinue
  $deadline = (Get-Date).AddSeconds(10)
  while ((Get-Date) -lt $deadline) {
    if (-not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) {
      return $true
    }
    Start-Sleep -Milliseconds 250
  }
  return $false
}

function Invoke-ClientSmoke {
  param([string]$Label, [string[]]$Arguments)

  $started = $null
  try {
    $startParams = @{ FilePath = $ExePath; WorkingDirectory = $workingDir; PassThru = $true }; if ($null -ne $Arguments -and @($Arguments).Count -gt 0) { $startParams['ArgumentList'] = $Arguments }; $started = Start-Process @startParams
  } catch {
    return [pscustomobject]@{ Label = $Label; Result = "FAIL"; Title = ""; Responding = ""; WorkingSetMb = 0; ThreadCount = 0; UptimeSec = 0; Detail = "start failed: " + $_.Exception.Message }
  }

  $deadline = (Get-Date).AddSeconds($WaitSeconds)
  $observed = $null
  while ((Get-Date) -lt $deadline) {
    $candidate = Get-Process -Id $started.Id -ErrorAction SilentlyContinue
    if ($null -eq $candidate) {
      $exitCode = "unknown"
      try { $exitCode = $started.ExitCode } catch {}
      return [pscustomobject]@{ Label = $Label; Result = "FAIL"; Title = ""; Responding = ""; WorkingSetMb = 0; ThreadCount = 0; UptimeSec = 0; Detail = "exited before main window appeared (exit code $exitCode)" }
    }
    if ($candidate.MainWindowTitle) {
      $observed = $candidate
      break
    }
    Start-Sleep -Milliseconds 500
  }

  if ($null -eq $observed) {
    $stopped = Stop-ClientProcess -ProcessId $started.Id
    return [pscustomobject]@{ Label = $Label; Result = "FAIL"; Title = ""; Responding = ""; WorkingSetMb = 0; ThreadCount = 0; UptimeSec = 0; Detail = "no main window within ${WaitSeconds}s (terminated: $stopped)" }
  }

  Start-Sleep -Seconds $ObserveSeconds

  $alive = Get-Process -Id $started.Id -ErrorAction SilentlyContinue
  if ($null -eq $alive) {
    return [pscustomobject]@{ Label = $Label; Result = "FAIL"; Title = $observed.MainWindowTitle; Responding = ""; WorkingSetMb = 0; ThreadCount = 0; UptimeSec = 0; Detail = "process died during ${ObserveSeconds}s observation" }
  }

  $uptimeSec = [math]::Round(((Get-Date) - $alive.StartTime).TotalSeconds, 1)
  $workingSetMb = [math]::Round($alive.WorkingSet64 / 1MB, 1)
  $threadCount = $alive.Threads.Count
  $title = $alive.MainWindowTitle
  $responding = $alive.Responding
  $stopped = Stop-ClientProcess -ProcessId $alive.Id

  $detail = "main window ok, alive after ${ObserveSeconds}s, clean termination: $stopped"
  $result = "PASS"
  if (-not $responding) { $result = "WARN" }
  if (-not $stopped) { $result = "FAIL"; $detail += " | termination failed" }

  return [pscustomobject]@{ Label = $Label; Result = $result; Title = $title; Responding = $responding; WorkingSetMb = $workingSetMb; ThreadCount = $threadCount; UptimeSec = $uptimeSec; Detail = $detail }
}

Write-Output "PC client smoke: $ExePath"
$results = @()
$results += Invoke-ClientSmoke -Label "stride" -Arguments @()
$results += Invoke-ClientSmoke -Label "winforms-fallback" -Arguments @("--fallback")

foreach ($item in $results) {
  Write-Output ($item.Label + " | " + $item.Result + " | title=" + $item.Title + " | responding=" + $item.Responding + " | workingSetMB=" + $item.WorkingSetMb + " | threads=" + $item.ThreadCount + " | uptime=" + $item.UptimeSec + "s | " + $item.Detail)
}

$failed = @($results | Where-Object { $_.Result -eq "FAIL" })
if ($failed.Count -gt 0) {
  throw "PC client smoke FAILED: " + (($failed | ForEach-Object { $_.Label }) -join ", ")
}

Write-Output "PC client smoke PASS ($($results.Count) launch variants)"