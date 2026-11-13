[CmdletBinding()]
param(
    [string]$OutputPath = "artifacts/ci/release-manifest.json"
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$inputsPath = Join-Path $repositoryRoot "docs/deployment/release-inputs.json"

if (-not (Test-Path -LiteralPath $inputsPath -PathType Leaf)) {
    throw "Release inputs manifest not found: $inputsPath"
}

$revision = (& git -C $repositoryRoot rev-parse --verify HEAD 2>&1 | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $revision -notmatch "^[0-9a-f]{40}$") {
    throw "Could not resolve the checked out source revision."
}

$status = @(& git -C $repositoryRoot status --porcelain --untracked-files=all 2>&1)
if ($LASTEXITCODE -ne 0) {
    throw "Could not inspect the worktree status."
}
if ($status.Count -gt 0) {
    throw "Release manifest requires a clean worktree; found: $($status -join '; ')"
}

$releaseInputs = Get-Content -LiteralPath $inputsPath -Raw | ConvertFrom-Json
$manifest = [ordered]@{
    schemaVersion = 1
    sourceRevision = $revision
    worktreeClean = $true
    inputs = $releaseInputs
}

if ([System.IO.Path]::IsPathRooted($OutputPath)) {
    $outputFullPath = [System.IO.Path]::GetFullPath($OutputPath)
} else {
    $outputFullPath = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot $OutputPath))
}

$outputDirectory = Split-Path -Parent $outputFullPath
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$manifestJson = $manifest | ConvertTo-Json -Depth 32
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($outputFullPath, ($manifestJson + [Environment]::NewLine), $utf8NoBom)
Write-Output "Release manifest written for ${revision}: $outputFullPath"
