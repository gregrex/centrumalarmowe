<#
.SYNOPSIS
  Placeholder asset pipeline for the Stride client (G1 / milestone M1).
  Rasterizes source SVGs from assets/ into convention-named PNGs, copies them
  into the client resource package, and emits assets/art/generated/assets.manifest.json.

.DESCRIPTION
  Naming follows docs/art/ASSET_NAMING.md: <domain>_<subsystem>_<variant>_<size>_<state>.png
  The two legacy kebab-case PNGs already consumed by Program.cs
  (operations-center-background.png, city-map-background.png) are preserved.
  All six weather/time presets from docs/art/27 are rendered from real
  procedural source SVGs; no *_STUB copies are emitted any more.
#>
[CmdletBinding()]
param(
    [switch]$CopyOnly,
    [string]$SourceRoot
)

$ErrorActionPreference = 'Stop'

if (-not $SourceRoot) { $SourceRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }

$assets        = Join-Path $SourceRoot 'assets'
$canonDir      = Join-Path $assets 'art/generated'
$destDir       = Join-Path $SourceRoot 'client-stride/Alarm112.Windows/Assets/Generated'
$manifestPath  = Join-Path $canonDir 'assets.manifest.json'
$renderScript  = Join-Path $PSScriptRoot 'render-svg.mjs'
$jobsPath      = Join-Path $env:TEMP 'alarm112_render_jobs.json'

New-Item -ItemType Directory -Force -Path $canonDir | Out-Null
if (-not (Test-Path $destDir)) { New-Item -ItemType Directory -Force -Path $destDir | Out-Null }

$named = @(
    @{ src='assets/ui/menu/background_main_menu.svg';    name='art_menu_main_1080x1920_default.png';           w=1080; state='default'; kind='art'; size='1080x1920' }
    @{ src='assets/ui/menu/card_campaign.svg';           name='ui_menu_card_campaign_512x768_default.png';      w=512;  state='default'; kind='ui';  size='512x768'   }
    @{ src='assets/ui/menu/card_coop.svg';               name='ui_menu_card_coop_512x768_default.png';          w=512;  state='default'; kind='ui';  size='512x768'   }
    @{ src='assets/ui/menu/card_quickplay.svg';          name='ui_menu_card_quickplay_512x768_default.png';     w=512;  state='default'; kind='ui';  size='512x768'   }
    @{ src='assets/art/placeholders/scene_city_day.svg'; name='art_scene_city_day_1080x1920_clear.png';         w=1080; state='clear';   kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/scene_city_night.svg'; name='art_scene_city_night_1080x1920_calm.png';      w=1080; state='calm';    kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/scene_blackout.svg'; name='art_scene_city_blackout_1080x1920_storm.png';    w=1080; state='storm';   kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/scene_city_evening.svg'; name='art_scene_city_evening_1080x1920_amber.png';    w=1080; state='amber';   kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/scene_city_rain.svg';    name='art_scene_city_rain_1080x1920_heavy.png';       w=1080; state='heavy';   kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/scene_city_winter.svg';  name='art_scene_city_winter_1080x1920_fog.png';       w=1080; state='fog';     kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/hero_ambulance_alpha.svg'; name='art_hero_ambulance_1080x1920_default.png'; w=1080; state='default'; kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/hero_dispatch_console_wall.svg'; name='art_hero_dispatch_console_1080x1920_default.png'; w=1080; state='default'; kind='art'; size='1080x1920' }
    @{ src='assets/art/placeholders/report_room_success.svg'; name='art_report_room_success_1080x1920_success.png'; w=1080; state='success'; kind='art'; size='1080x1920' }
    @{ src='assets/ui/scene_mission_briefing.svg';       name='ui_scene_briefing_1080x1920_default.png';        w=1080; state='default'; kind='ui';  size='1080x1920' }
    @{ src='assets/ui/scene_report_room.svg';            name='ui_scene_report_1080x1920_default.png';          w=1080; state='default'; kind='ui';  size='1080x1920' }
    @{ src='assets/ui/hud_background_template.svg';      name='ui_hud_background_1080x1920_default.png';        w=1080; state='default'; kind='ui';  size='1080x1920' }
    @{ src='assets/ui/incident_card_template.svg';       name='ui_incident_card_512x768_default.png';           w=512;  state='default'; kind='ui';  size='512x768'   }
)

$iconFiles = @()
$iconsRoot = Join-Path $assets 'ui/icons'
if (Test-Path $iconsRoot) {
    $iconFiles = Get-ChildItem -LiteralPath $iconsRoot -Recurse -Filter '*.svg' | ForEach-Object { $_.FullName }
}

$manifest = @()
$baseCanons = @{}

if ($CopyOnly) {
    foreach ($n in $named) {
        $src = Join-Path $SourceRoot ($n.src -replace '/', [IO.Path]::DirectorySeparatorChar)
        if (-not (Test-Path -LiteralPath $src)) { continue }
        $svgName = [IO.Path]::ChangeExtension($n.name, '.svg')
        Copy-Item -LiteralPath $src -Destination (Join-Path $destDir $svgName) -Force
        $rel = $n.src
        $manifest += @{ id=[IO.Path]::GetFileNameWithoutExtension($n.name); name=$svgName; sourcePath=$rel; copiedTo=$svgName; stub=$false; stubKind=$null }
    }
    foreach ($f in $iconFiles) {
        $stem = [IO.Path]::GetFileNameWithoutExtension($f) -replace '^icon_',''
        $svgName = "ui_icon_${stem}_256x256_default.svg"
        Copy-Item -LiteralPath $f -Destination (Join-Path $destDir $svgName) -Force
        $rel = $f.Substring($assets.Length).TrimStart('\','/').Replace('\','/')
        $manifest += @{ id="ui_icon_$stem"; name=$svgName; sourcePath=$rel; copiedTo=$svgName; stub=$false; stubKind=$null }
    }
}
else {
    $jobs = @()
    foreach ($n in $named) {
        $src = Join-Path $SourceRoot ($n.src -replace '/', [IO.Path]::DirectorySeparatorChar)
        if (-not (Test-Path -LiteralPath $src)) { continue }
        $out = Join-Path $canonDir $n.name
        $jobs += @{ in=$src; out=$out; width=$n.w }
        $baseCanons[$n.name] = $out
    }
    foreach ($f in $iconFiles) {
        $stem = [IO.Path]::GetFileNameWithoutExtension($f) -replace '^icon_',''
        $out = Join-Path $canonDir "ui_icon_${stem}_256x256_default.png"
        $jobs += @{ in=$f; out=$out; width=256 }
    }

    $jobs | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $jobsPath -Encoding UTF8

    Write-Host "Rasterizing $($jobs.Count) SVG source(s) via @resvg/resvg-js ..."
    $raw = (& node $renderScript $jobsPath) -join ''
    if ($LASTEXITCODE -ne 0) { throw "render-svg.mjs failed (exit $LASTEXITCODE)" }
    $results = $raw | ConvertFrom-Json
    $dimsByOut = @{}
    foreach ($r in $results) { $dimsByOut[$r.out] = $r }

    foreach ($n in $named) {
        $out = $baseCanons[$n.name]
        if (-not $out -or -not (Test-Path -LiteralPath $out)) { continue }
        Copy-Item -LiteralPath $out -Destination (Join-Path $destDir $n.name) -Force
        $dim = $dimsByOut[$out]
        $manifest += @{
            id=$n.name; name=$n.name; sourcePath=$n.src; copiedTo=$n.name
            width=$dim.width; height=$dim.height; size=$n.size; state=$n.state; domain=$n.kind
            stub=$false; stubKind=$null
        }
    }
    foreach ($f in $iconFiles) {
        $stem = [IO.Path]::GetFileNameWithoutExtension($f) -replace '^icon_',''
        $name = "ui_icon_${stem}_256x256_default.png"
        $out  = Join-Path $canonDir $name
        if (-not (Test-Path -LiteralPath $out)) { continue }
        Copy-Item -LiteralPath $out -Destination (Join-Path $destDir $name) -Force
        $dim = $dimsByOut[$out]
        $rel = $f.Substring($assets.Length).TrimStart('\','/').Replace('\','/')
        $manifest += @{
            id=$name; name=$name; sourcePath=$rel; copiedTo=$name
            width=$dim.width; height=$dim.height; size='256x256'; state='default'; domain='ui'
            stub=$false; stubKind=$null
        }
    }

    $tactical = Join-Path $assets 'ui/tactical_city_map.jpg'
    if (Test-Path -LiteralPath $tactical) {
        $jpg = 'ui_map_tactical_1080x1920_default.jpg'
        Copy-Item -LiteralPath $tactical -Destination (Join-Path $destDir $jpg) -Force
        $manifest += @{ id=$jpg; name=$jpg; sourcePath='assets/ui/tactical_city_map.jpg'; copiedTo=$jpg; size='nominal'; state='default'; domain='ui'; stub=$false; stubKind=$null }
    }
}

$manifestDoc = @{
    version        = 'v26'
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    generator      = 'tools/generate-placeholder-assets.ps1'
    naming         = '<domain>_<subsystem>_<variant>_<size>_<state>.png (docs/art/ASSET_NAMING.md)'
    preserved      = @('operations-center-background.png','city-map-background.png')
    count          = $manifest.Count
    items          = $manifest
}
$manifestDoc | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

Write-Host "Manifest: $manifestPath ($($manifest.Count) entries)"
Write-Host "Resource package: $destDir"
Write-Host 'Done.'
