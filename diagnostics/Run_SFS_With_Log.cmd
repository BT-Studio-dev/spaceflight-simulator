@echo off
cd /d "%~dp0"
if not exist "Spaceflight Simulator.exe" (
  echo Put this file beside Spaceflight Simulator.exe before running it.
  pause
  exit /b 1
)
echo Starting the game directly with logging enabled, without the FPS booster.
echo The log may include your Windows username and system information.
"Spaceflight Simulator.exe" -logFile "%~dp0SFS-Player.log"
echo.
echo If Unity created a log, it is SFS-Player.log in this folder.
echo Review the log before sharing it.
pause
