@echo off
setlocal
title SFS NEW WORLD - LAN host
cd /d "%~dp0"
echo Starting the LAN server in its own window, then the game...
echo Friends connect with the Multiplayer button and the address shown in
echo the server window (or use Refresh (LAN) in the server browser).
echo.
start "SFS NEW WORLD - LAN Server" cmd /c ""%~dp0Start-LAN-Server.cmd""
timeout /t 3 >nul

set "GAME="
if exist "..\..\SFS_Win7_FPS_Booster.exe" set "GAME=..\..\SFS_Win7_FPS_Booster.exe"
if not defined GAME if exist "..\..\Spaceflight Simulator.exe" set "GAME=..\..\Spaceflight Simulator.exe"
if not defined GAME (
  echo Could not find the game next to the multiplayer folder.
  echo Run Spaceflight Simulator.exe yourself, then open Multiplayer.
  pause
  exit /b 1
)
start "" "%GAME%"
exit /b 0
