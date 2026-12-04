@echo off
setlocal enabledelayedexpansion
title SFS NEW WORLD - LAN host
cd /d "%~dp0"

rem ---- find the game: this folder first, then up to four parents ----
set "GAME="
set "DIR=%~dp0"
for /l %%i in (1,1,4) do (
  if not defined GAME (
    if exist "!DIR!SFS_Win7_FPS_Booster.exe" set "GAME=!DIR!SFS_Win7_FPS_Booster.exe"
    if not defined GAME if exist "!DIR!Spaceflight Simulator.exe" set "GAME=!DIR!Spaceflight Simulator.exe"
    for %%p in ("!DIR!..") do set "DIR=%%~fp\"
  )
)

if not defined GAME (
  echo.
  echo Could not find Spaceflight Simulator in this folder or four folders above it.
  echo Keep this folder inside the game folder - for example
  echo     ...\Spaceflight Simulator\multiplayer\neworld-lan\
  echo - or start the game yourself and then run Start-LAN-Server.cmd.
  echo.
  pause
  exit /b 1
)

echo Game   : "%GAME%"
echo Server : "%~dp0"
echo.
echo Starting the LAN server in its own window, then the game.
echo Friends use Multiplayer in the menu and Refresh (LAN), or the address
echo printed in the server window.
echo.

start "SFS NEW WORLD - LAN Server" cmd /c ""%~dp0Start-LAN-Server.cmd""
timeout /t 3 >nul
start "" "%GAME%"
exit /b 0
