@echo off
setlocal EnableExtensions
cd /d "%~dp0"
title Download Release 'r' Assets (resources.assets / UnityPlayer.dll)

set "REL_BASE=https://github.com/BT-Studio-dev/spaceflight-simulator-1.6.0.0-date/releases/download/r"
set "RES_DEST=Spaceflight Simulator_Data\resources.assets"

if not exist "Spaceflight Simulator_Data" (
    echo [ERROR] "Spaceflight Simulator_Data" directory not found!
    if /I not "%~1"=="--no-pause" pause
    exit /b 1
)

if exist "resources.assets" (
    if not exist "%RES_DEST%" (
        echo Moving "resources.assets" from root into "Spaceflight Simulator_Data\resources.assets"...
        move /y "resources.assets" "%RES_DEST%" >nul
    )
)

if exist "%RES_DEST%" (
    echo [OK] "%RES_DEST%" is already present.
) else (
    echo Downloading resources.assets ^(37.3 MB^) from GitHub Release 'r'...
    where curl.exe >nul 2>&1
    if not errorlevel 1 (
        curl.exe -L --fail -o "%RES_DEST%.tmp" "%REL_BASE%/resources.assets"
        if not errorlevel 1 move /y "%RES_DEST%.tmp" "%RES_DEST%" >nul
    )
    if not exist "%RES_DEST%" (
        powershell -NoProfile -ExecutionPolicy Bypass -Command ^
          "try { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]3072; " ^
          "  $wc = New-Object System.Net.WebClient; " ^
          "  $wc.DownloadFile('%REL_BASE%/resources.assets', '%RES_DEST%.tmp'); " ^
          "  Move-Item -Force '%RES_DEST%.tmp' '%RES_DEST%'; " ^
          "  exit 0 " ^
          "} catch { Write-Host $_.Exception.Message; exit 1 }"
    )
    if exist "%RES_DEST%.tmp" del /f /q "%RES_DEST%.tmp" >nul 2>&1
)

if not exist "%RES_DEST%" (
    echo.
    echo [ACTION NEEDED] Automatic download requires TLS 1.2 ^(.NET 4.5+ or curl^) on Windows 7.
    echo Please download "resources.assets" ^(37.3 MB^) in your browser from:
    echo   https://github.com/BT-Studio-dev/spaceflight-simulator-1.6.0.0-date/releases/tag/r
    echo and place it inside:
    echo   "%~dp0Spaceflight Simulator_Data\resources.assets"
    if /I not "%~1"=="--no-pause" pause
    exit /b 1
)

echo [OK] Release 'r' assets verified!
if /I not "%~1"=="--no-pause" pause
exit /b 0
