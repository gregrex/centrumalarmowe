[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('AMD','RTX')]
    [string]$Worker,
    [string]$Resume
)
$ErrorActionPreference = 'Stop'
& 'D:\AI-Management\kierownik\Start-Local-Worker.ps1' -ProjectRoot $PSScriptRoot -Worker $Worker -Resume $Resume
if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
