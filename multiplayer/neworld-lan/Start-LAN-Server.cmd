@echo off
setlocal
title SFS NEW WORLD - LAN Server
cd /d "%~dp0"
echo ============================================================
echo  SFS NEW WORLD - LAN server for the SFS NEW WORLD beta client
echo  Experimental. Not made or endorsed by the mod author.
echo ============================================================
echo.

if not exist "NewWorldLanServer.cs" (echo NewWorldLanServer.cs is missing. & goto :fail)
if not exist "Lidgren.Network.dll" (
  echo Lidgren.Network.dll is missing next to this script.
  echo Restore it from multiplayer\neworld-lan in the repository.
  goto :fail
)

rem ---- find the .NET Framework 4 C# compiler (no SDK needed) ----
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find csc.exe. Install .NET Framework 4.x
  echo ^(Windows 10 and 11 already include it^).
  goto :fail
)

echo Building NewWorldLanServer.exe ...
"%CSC%" /nologo /target:exe /out:NewWorldLanServer.exe /r:Lidgren.Network.dll NewWorldLanServer.cs
if errorlevel 1 (
  echo.
  echo Build failed. Copy everything above into a bug report.
  goto :fail
)
echo Build OK.
echo.

echo Windows Firewall: allow UDP 9806 ^(game^) and UDP 9807 ^(discovery^)
echo on the PRIVATE network, or the LAN broadcast is blocked.
echo Players open Multiplayer in the game and use "Refresh (LAN)",
echo then pick this server and a room.
echo.
NewWorldLanServer.exe %*
echo.
echo Server stopped.
pause
exit /b 0

:fail
echo.
pause
exit /b 1
