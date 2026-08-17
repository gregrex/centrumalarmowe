Set-StrictMode -Version Latest

$script:RepoRoot = Split-Path -Parent $PSScriptRoot
$script:RuntimeDir = Join-Path $script:RepoRoot ".runtime"
$script:LogDir = Join-Path $script:RuntimeDir "logs"

function Write-Step([string]$Message) { Write-Host "`n==> $Message" -ForegroundColor Cyan }
function Write-Ok([string]$Message) { Write-Host "  OK: $Message" -ForegroundColor Green }
function Write-WarnLine([string]$Message) { Write-Host "  WARN: $Message" -ForegroundColor Yellow }
function Write-FailLine([string]$Message) { Write-Host "  FAIL: $Message" -ForegroundColor Red }

function Initialize-RuntimeDirectories {
    New-Item -ItemType Directory -Force -Path $script:RuntimeDir | Out-Null
    New-Item -ItemType Directory -Force -Path $script:LogDir | Out-Null
}

function Import-DotEnv {
    param([string]$Path = (Join-Path $script:RepoRoot ".env"))

    if (-not (Test-Path $Path)) {
        Write-WarnLine "No .env found at $Path. Defaults and current process environment will be used."
        return
    }

    Get-Content $Path | ForEach-Object {
        $line = $_.Trim()
        if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith("#")) { return }
        $parts = $line.Split("=", 2)
        if ($parts.Count -ne 2) { return }
        $name = $parts[0].Trim()
        $value = $parts[1].Trim().Trim('"').Trim("'")
        if (-not [string]::IsNullOrWhiteSpace($name)) {
            [Environment]::SetEnvironmentVariable($name, $value, "Process")
        }
    }
}

function Get-EnvValue {
    param(
        [Parameter(Mandatory = $true)][string]$Name,
        [string]$Default = ""
    )

    $value = [Environment]::GetEnvironmentVariable($Name, "Process")
    if ([string]::IsNullOrWhiteSpace($value)) { return $Default }
    return $value
}

function Set-EnvIfMissing {
    param(
        [Parameter(Mandatory = $true)][string]$Name,
        [Parameter(Mandatory = $true)][string]$Value
    )

    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($Name, "Process"))) {
        [Environment]::SetEnvironmentVariable($Name, $Value, "Process")
    }
}

function Set-Alarm112RuntimeEnvironment {
    Import-DotEnv
    $nugetPackages = Resolve-NuGetPackagesPath
    if ($null -ne $nugetPackages) {
        [Environment]::SetEnvironmentVariable("NUGET_PACKAGES", $nugetPackages, "Process")
    }

    $apiPort = Get-EnvValue "API_PORT" "5080"
    $adminPort = Get-EnvValue "ADMIN_PORT" "5081"
    $dbPort = Get-EnvValue "DB_PORT" "5432"
    $redisPort = Get-EnvValue "REDIS_PORT" "6379"
    $postgresDb = Get-EnvValue "POSTGRES_DB" "alarm112"
    $postgresUser = Get-EnvValue "POSTGRES_USER" "alarm112app"
    $postgresPassword = Get-EnvValue "POSTGRES_PASSWORD" "Alarm112LocalDb_12345"
    $redisPassword = Get-EnvValue "REDIS_PASSWORD" "Alarm112LocalRedis_12345"
    $jwtKey = Get-EnvValue "JWT_SIGNING_KEY" "local-demo-signing-key-32-chars!!"
    $jwtIssuer = Get-EnvValue "JWT_ISSUER" "Alarm112.Api"
    $jwtAudience = Get-EnvValue "JWT_AUDIENCE" "Alarm112.Client"
    $dataProtectionKeysPath = Get-EnvValue "DATA_PROTECTION_KEYS_PATH" (Join-Path $script:RepoRoot "artifacts\data-protection")
    $apiBaseUrl = Get-EnvValue "API_BASE_URL" "http://localhost:$apiPort"

    Set-EnvIfMissing "ASPNETCORE_ENVIRONMENT" (Get-EnvValue "ASPNETCORE_ENVIRONMENT" "Development")
    Set-EnvIfMissing "JWT_SIGNING_KEY" $jwtKey
    Set-EnvIfMissing "ADMIN_USERNAME" (Get-EnvValue "ADMIN_USERNAME" "admin")
    Set-EnvIfMissing "ADMIN_PASSWORD" (Get-EnvValue "ADMIN_PASSWORD" "AdminDemoPass_12345")
    Set-EnvIfMissing "POSTGRES_DB" $postgresDb
    Set-EnvIfMissing "POSTGRES_USER" $postgresUser
    Set-EnvIfMissing "POSTGRES_PASSWORD" $postgresPassword
    Set-EnvIfMissing "REDIS_PASSWORD" $redisPassword
    [Environment]::SetEnvironmentVariable("Security__Jwt__SigningKey", $jwtKey, "Process")
    [Environment]::SetEnvironmentVariable("Security__Jwt__Issuer", $jwtIssuer, "Process")
    [Environment]::SetEnvironmentVariable("Security__Jwt__Audience", $jwtAudience, "Process")
    [Environment]::SetEnvironmentVariable("Security__RequireAuth", (Get-EnvValue "REQUIRE_AUTH" "false"), "Process")
    [Environment]::SetEnvironmentVariable("AdminAuth__Username", (Get-EnvValue "ADMIN_USERNAME" "admin"), "Process")
    [Environment]::SetEnvironmentVariable("AdminAuth__Password", (Get-EnvValue "ADMIN_PASSWORD" "AdminDemoPass_12345"), "Process")
    [Environment]::SetEnvironmentVariable("ApiAuth__Jwt__SigningKey", $jwtKey, "Process")
    [Environment]::SetEnvironmentVariable("ApiAuth__Jwt__Issuer", $jwtIssuer, "Process")
    [Environment]::SetEnvironmentVariable("ApiAuth__Jwt__Audience", $jwtAudience, "Process")
    [Environment]::SetEnvironmentVariable("DataProtection__KeysPath", $dataProtectionKeysPath, "Process")
    [Environment]::SetEnvironmentVariable("ApiBaseUrl", $apiBaseUrl, "Process")
    [Environment]::SetEnvironmentVariable("ContentBundles__DataRoot", (Join-Path $script:RepoRoot "data"), "Process")
    [Environment]::SetEnvironmentVariable("Cors__AllowedOrigins", (Get-EnvValue "CORS_ALLOWED_ORIGINS" "http://localhost:3000,http://localhost:$adminPort,http://localhost:5090"), "Process")

    if ((Get-EnvValue "USE_POSTGRES_LOCAL" "false").ToLowerInvariant() -eq "true") {
        [Environment]::SetEnvironmentVariable(
            "ConnectionStrings__Main",
            "Host=localhost;Port=$dbPort;Database=$postgresDb;Username=$postgresUser;Password=$postgresPassword",
            "Process")
        [Environment]::SetEnvironmentVariable("Redis__Url", "localhost:$redisPort,password=$redisPassword", "Process")
    }

    return [pscustomobject]@{
        ApiPort = $apiPort
        AdminPort = $adminPort
        DbPort = $dbPort
        RedisPort = $redisPort
        ApiBaseUrl = $apiBaseUrl
        AdminUsername = Get-EnvValue "ADMIN_USERNAME" "admin"
        AdminPassword = Get-EnvValue "ADMIN_PASSWORD" "AdminDemoPass_12345"
        UsePostgresLocal = (Get-EnvValue "USE_POSTGRES_LOCAL" "false").ToLowerInvariant() -eq "true"
    }
}

function Resolve-NuGetPackagesPath {
    $explicit = [Environment]::GetEnvironmentVariable("NUGET_PACKAGES", "Process")
    if (-not [string]::IsNullOrWhiteSpace($explicit) -and (Test-Path $explicit)) {
        return $explicit
    }

    $candidateRoots = @(
        $env:USERPROFILE,
        $env:HOMEDRIVE + $env:HOMEPATH,
        "C:\Users\dockerssh",
        "C:\Users\CodexSandboxOffline"
    ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique

    foreach ($root in $candidateRoots) {
        $candidate = Join-Path $root ".nuget\packages"
        if (Test-Path $candidate) {
            return $candidate
        }
    }

    return $null
}

function Test-TcpPortFree {
    param([Parameter(Mandatory = $true)][int]$Port)

    $listener = $null
    try {
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Port)
        $listener.Start()
        return $true
    } catch {
        return $false
    } finally {
        if ($null -ne $listener) { $listener.Stop() }
    }
}

function Wait-HttpOk {
    param(
        [Parameter(Mandatory = $true)][string]$Url,
        [int]$TimeoutSeconds = 60
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3 -ErrorAction Stop
            if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 300) { return $true }
        } catch {
            Start-Sleep -Seconds 2
        }
    }

    return $false
}

function Invoke-Compose {
    param([Parameter(Mandatory = $true)][string[]]$Arguments)

    Push-Location $script:RepoRoot
    try {
        Ensure-ComposeNetwork
        $composeArgs = @()
        if (Test-Path (Join-Path $script:RepoRoot ".env")) {
            $composeArgs += @("--env-file", ".env")
        }
        $composeArgs += @("-f", "infra/docker-compose.yml")
        $composeArgs += $Arguments
        & docker compose @composeArgs
        return $LASTEXITCODE
    } finally {
        Pop-Location
    }
}

function Ensure-ComposeNetwork {
    $networkName = "centrumalarmowe_internal"
    $inspect = & docker network inspect $networkName 2>$null
    if ($LASTEXITCODE -eq 0) {
        return
    }

    & docker network create --driver bridge --subnet 10.250.0.0/24 --gateway 10.250.0.1 $networkName | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to create Docker network '$networkName'."
    }
}

function Get-BasicAuthHeader {
    param(
        [Parameter(Mandatory = $true)][string]$Username,
        [Parameter(Mandatory = $true)][string]$Password
    )

    return "Basic " + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("$Username`:$Password"))
}

function Get-DotnetBuildArguments {
    return @()
}
