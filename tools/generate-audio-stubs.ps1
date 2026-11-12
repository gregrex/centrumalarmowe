<#
.SYNOPSIS
  Deterministic WAV stubs for every audio cue id of the Stride client (R1.5, AGENTS.md rule 7).

.DESCRIPTION
  Cue ids are parsed from client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs, so the C#
  cue table stays the only source of truth. Every cue gets exactly one stub in
  client-stride/Alarm112.Windows/Assets/Audio/<cue id>.wav, which is the folder
  AudioAssetManifest.ResolveExisting probes for .wav/.ogg/.mp3 (docs/audio/55, docs/implementation/50).
  Output is byte-stable: the same cue id always produces the same bytes, so stubs can be committed,
  diffed and re-generated without churn.

  Stubs are placeholders, not the final pack. The licensed wav/ogg/mp3 pack and the Stride asset
  pipeline registration (Content.Load<Sound> needs an asset pack entry) remain separate production
  steps, exactly as marked in client-stride/Alarm112.Windows/StrideAudioBridge.cs.

.PARAMETER Verify
  Only audit the folder: report cue ids without a stub and stubs that are not valid 16-bit PCM WAV.

.PARAMETER Force
  Rewrite every stub even when a file already exists.
#>
[CmdletBinding()]
param(
    [switch]$Verify,
    [switch]$Force,
    [string]$SourceRoot
)

$ErrorActionPreference = 'Stop'

if (-not $SourceRoot) { $SourceRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }

$cueTablePath = Join-Path $SourceRoot 'client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs'
$stubDir      = Join-Path $SourceRoot 'client-stride/Alarm112.Windows/Assets/Audio'
$sampleRate   = 16000
$extensions   = @('.wav', '.ogg', '.mp3')
$scales       = @(196.0, 220.0, 247.0, 294.0, 330.0, 392.0, 440.0, 494.0, 587.0, 659.0, 698.0, 784.0)

if (-not (Test-Path -LiteralPath $cueTablePath)) { throw "Cue table not found: $cueTablePath" }

$cueTable = [System.IO.File]::ReadAllText($cueTablePath)

$musicStart = $cueTable.IndexOf('public static class MusicCue')
$sfxStart   = $cueTable.IndexOf('public static class SfxCueTable')
if ($musicStart -lt 0 -or $sfxStart -lt 0 -or $sfxStart -le $musicStart) {
    throw 'Cue table is missing the MusicCue or SfxCueTable section.'
}

$cueIds = New-Object System.Collections.Generic.List[string]

$musicSection = $cueTable.Substring($musicStart, $sfxStart - $musicStart)
foreach ($match in [regex]::Matches($musicSection, 'public const string \w+ = "([^"]+)";')) {
    $cueId = $match.Groups[1].Value
    if (-not $cueIds.Contains($cueId)) { $cueIds.Add($cueId) }
}

$sfxSection = $cueTable.Substring($sfxStart)
foreach ($match in [regex]::Matches($sfxSection, 'new AudioCue\("([^"]+)"')) {
    $cueId = $match.Groups[1].Value
    if (-not $cueIds.Contains($cueId)) { $cueIds.Add($cueId) }
}

if ($cueIds.Count -eq 0) { throw 'No cue ids parsed from the cue table.' }

function Get-StableHash([string]$value) {
    $digest = [System.Security.Cryptography.SHA256]::Create().ComputeHash([System.Text.Encoding]::UTF8.GetBytes($value))
    return [uint64][System.BitConverter]::ToUInt32($digest, 0)
}

function Get-StubKind([string]$cueId) {
    if ($cueId -like 'music_*' -or $cueId -like '*_loop') { return 'loop' }
    if ($cueId -like '*_sting') { return 'sting' }
    return 'sfx'
}

function Get-StubSeconds([string]$kind) {
    switch ($kind) {
        'loop'  { return 1.0 }
        'sting' { return 0.6 }
        default { return 0.35 }
    }
}

function Test-AlertShape([string]$cueId) {
    return $cueId -match 'alarm|blackout|sla|role_lost|last_minute|critical|breach'
}

function New-StubSamples([string]$cueId) {
    $hash      = Get-StableHash $cueId
    $kind      = Get-StubKind $cueId
    $baseFreq  = $scales[([int]($hash % [uint64]$scales.Length))]
    $seconds   = Get-StubSeconds $kind
    $total     = [int][Math]::Round($seconds * $sampleRate)
    $samples   = New-Object double[] $total
    $alert     = Test-AlertShape $cueId
    $fadeIn    = [int][Math]::Round(0.02 * $sampleRate)
    $fadeOut   = if ($kind -eq 'loop') { [int][Math]::Round(0.02 * $sampleRate) } else { [int][Math]::Round(0.06 * $sampleRate) }
    $multipliers = @(1.0, 1.25, 1.5)

    for ($index = 0; $index -lt $total; $index++) {
        $time = $index / $sampleRate
        $freq = if ($alert) { $baseFreq * $multipliers[[int](($time * 9.0) % 3.0)] } else { $baseFreq }
        $value = [Math]::Sin(2.0 * [Math]::PI * $freq * $time)
        if ($kind -eq 'loop') {
            $value = $value * (0.85 + 0.15 * [Math]::Sin(2.0 * [Math]::PI * 0.5 * $time))
            $value += 0.3 * [Math]::Sin(2.0 * [Math]::PI * $freq * 2.0 * $time)
        }
        $envelope = 1.0
        if ($index -lt $fadeIn) { $envelope = $index / [double]$fadeIn }
        $fromEnd = $total - $index
        if ($fromEnd -le $fadeOut) { $envelope = [Math]::Min($envelope, $fromEnd / [double]$fadeOut) }
        $samples[$index] = $value * $envelope * 0.35
    }

    return $samples
}

function Write-StubWav([string]$path, [string]$cueId, [double[]]$samples) {
    $comment = 'alarm112 stub cue=' + $cueId
    $commentBytes = [System.Text.Encoding]::ASCII.GetBytes($comment)
    $pad = if ($commentBytes.Length % 2 -eq 1) { 1 } else { 0 }
    $dataLength = $samples.Length * 2
    $listLength = 4 + 8 + $commentBytes.Length + $pad
    $riffLength = 4 + (8 + 16) + (8 + $listLength) + (8 + $dataLength)

    $stream = [System.IO.File]::Create($path)
    try {
        $writer = New-Object System.IO.BinaryWriter($stream)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('RIFF'))
        $writer.Write([int]$riffLength)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('WAVE'))
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('fmt '))
        $writer.Write([int]16)
        $writer.Write([int16]1)
        $writer.Write([int16]1)
        $writer.Write([int32]$sampleRate)
        $writer.Write([int32]($sampleRate * 2))
        $writer.Write([int16]2)
        $writer.Write([int16]16)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('LIST'))
        $writer.Write([int32]$listLength)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('INFO'))
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('ICMT'))
        $writer.Write([int32]$commentBytes.Length)
        $writer.Write($commentBytes)
        if ($pad -eq 1) { $writer.Write([byte]0) }
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('data'))
        $writer.Write([int32]$dataLength)
        foreach ($sample in $samples) {
            $writer.Write([int16][Math]::Round($sample * 32767.0))
        }
        $writer.Flush()
    } finally {
        $stream.Dispose()
    }
}

function Test-StubWav([string]$path) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    if ($bytes.Length -lt 44) { return $false }
    if ([System.Text.Encoding]::ASCII.GetString($bytes, 0, 4) -ne 'RIFF') { return $false }
    if ([System.Text.Encoding]::ASCII.GetString($bytes, 8, 4) -ne 'WAVE') { return $false }
    $audioFormat = [System.BitConverter]::ToInt16($bytes, 20)
    $channels = [System.BitConverter]::ToInt16($bytes, 22)
    $rate = [System.BitConverter]::ToInt32($bytes, 24)
    $bits = [System.BitConverter]::ToInt16($bytes, 34)
    return $audioFormat -eq 1 -and $channels -eq 1 -and $rate -eq $sampleRate -and $bits -eq 16
}

function Find-Stub([string]$cueId) {
    foreach ($extension in $extensions) {
        $candidate = Join-Path $stubDir ($cueId + $extension)
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return $null
}

if ($Verify) {
    $missing = 0
    $invalid = 0
    foreach ($cueId in $cueIds) {
        $stub = Find-Stub $cueId
        if (-not $stub) { Write-Host "MISSING  $cueId"; $missing++; continue }
        if ($stub.EndsWith('.wav') -and -not (Test-StubWav $stub)) { Write-Host "INVALID  $stub"; $invalid++ }
    }
    $orphans = 0
    if (Test-Path -LiteralPath $stubDir) {
        foreach ($file in Get-ChildItem -LiteralPath $stubDir -File) {
            if ($cueIds -notcontains $file.BaseName) { Write-Host "ORPHAN   $($file.Name)"; $orphans++ }
        }
    }
    Write-Host "Cues: $($cueIds.Count), missing: $missing, invalid: $invalid, orphans: $orphans"
    if ($missing -gt 0 -or $invalid -gt 0 -or $orphans -gt 0) { exit 1 }
    exit 0
}

if (-not (Test-Path -LiteralPath $stubDir)) { New-Item -ItemType Directory -Force -Path $stubDir | Out-Null }

$written = 0
$skipped = 0
foreach ($cueId in $cueIds) {
    $path = Join-Path $stubDir ($cueId + '.wav')
    if ((Test-Path -LiteralPath $path) -and -not $Force) { $skipped++; continue }
    Write-StubWav $path $cueId (New-StubSamples $cueId)
    $written++
}

Write-Host "Stub folder: $stubDir"
Write-Host "Cues: $($cueIds.Count), written: $written, skipped: $skipped"
Write-Host 'Done.'