@echo off
cd /d "%~dp0"
echo Checking the files beside this script and attempting to load Mono...
echo.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Diagnose_SFS_Win7.ps1"
echo.
echo If a report was created, it is SFS-Diagnostics.txt in this folder.
echo Review the report before sharing. It may show your Windows username.
pause
