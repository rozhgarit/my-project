@echo off
setlocal
cd /d "%~dp0"
title Strike Bowling - سترایک باوڵنگ
echo.
echo   ===========================================
echo     Strike Bowling Server (8 Lanes / 5,000 IQD)
echo     URL: http://localhost:5055
echo     Admin PIN: 1234
echo   ===========================================
echo.
echo   Starting the connected website and database...

REM The frontend uses /api/... routes, so it must be opened through ASP.NET,
REM not by double-clicking wwwroot\index.html.
REM Wait for the server in the background, then open the browser.
start "Strike Bowling Browser" /b powershell -NoProfile -ExecutionPolicy Bypass -Command "$ProgressPreference='SilentlyContinue'; $ready = $false; foreach ($i in 1..40) { try { if ((Invoke-WebRequest -UseBasicParsing 'http://localhost:5055/health' -TimeoutSec 1).StatusCode -eq 200) { $ready = $true; break } } catch {}; Start-Sleep -Milliseconds 500 }; if ($ready) { Start-Process 'http://localhost:5055' } else { Write-Host 'Server did not start. Check that .NET 10 is installed and port 5055 is free.' -ForegroundColor Red }"

REM Keep the server in this window. Press Ctrl+C to stop it.
dotnet run --urls "http://localhost:5055"
