@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-Multiplayer-Server.ps1"
echo.
echo Server stopped or could not start. Do not share this window: it may contain your password.
pause
