$ErrorActionPreference = 'Stop'
$repo = 'D:\projekty_start\centrumalarmowe'
Set-Location $repo
. "$repo\tools\startup-common.ps1"
Initialize-RuntimeDirectories
$cfg = Set-Alarm112RuntimeEnvironment
$logs = Join-Path $repo '.runtime\logs'
[Environment]::SetEnvironmentVariable('ASPNETCORE_URLS', ('http://localhost:' + $cfg.ApiPort), 'Process')
$apiArg = '"' + (Join-Path $repo 'artifacts\bin\Alarm112.Api\Release\net10.0\Alarm112.Api.dll') + '"'
$api = Start-Process -FilePath 'C:\Program Files\dotnet\dotnet.exe' -ArgumentList $apiArg -WorkingDirectory $repo -RedirectStandardOutput (Join-Path $logs 'api.out.log') -RedirectStandardError (Join-Path $logs 'api.err.log') -PassThru -WindowStyle Hidden
Write-Output ('API_PID=' + $api.Id)
[Environment]::SetEnvironmentVariable('ASPNETCORE_URLS', ('http://localhost:' + $cfg.AdminPort), 'Process')
$adminArg = '"' + (Join-Path $repo 'artifacts\bin\Alarm112.AdminWeb\Release\net10.0\Alarm112.AdminWeb.dll') + '"'
$admin = Start-Process -FilePath 'C:\Program Files\dotnet\dotnet.exe' -ArgumentList $adminArg -WorkingDirectory $repo -RedirectStandardOutput (Join-Path $logs 'admin.out.log') -RedirectStandardError (Join-Path $logs 'admin.err.log') -PassThru -WindowStyle Hidden
Write-Output ('ADMIN_PID=' + $admin.Id)
