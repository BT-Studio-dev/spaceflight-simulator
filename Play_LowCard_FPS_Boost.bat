@echo off
setlocal EnableExtensions
cd /d "%~dp0"
title Spaceflight Simulator 1.6.00.16 - Windows 7 Low-Card / Non-Aero 144-FPS Booster

if exist "SFS_Win7_FPS_Booster.exe" (
    "SFS_Win7_FPS_Booster.exe" %*
    exit /b %ERRORLEVEL%
)

call "Play_Windows7_64bit.bat" %*
exit /b %ERRORLEVEL%
