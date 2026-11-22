@echo off 
cd /d D:\projekty_start\centrumalarmowe\client-stride\Alarm112.Web 
set ASPNETCORE_URLS=http://0.0.0.0:5099 
set ASPNETCORE_ENVIRONMENT=Development 
C:\PROGRA~1\dotnet\dotnet.exe run --no-launch-profile -c Debug 
