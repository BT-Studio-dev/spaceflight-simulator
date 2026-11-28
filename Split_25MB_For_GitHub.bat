@echo off
setlocal EnableExtensions
cd /d "%~dp0"
title Split 25MB-40MB+ File for GitHub Web Upload (Windows 7 Compatible)

if "%~1"=="" (
    if exist "UnityPlayer.dll" (
        set "TARGET_FILE=%~dp0UnityPlayer.dll"
    ) else (
        echo Usage: Drag and drop a 25MB-40MB+ file ^(e.g. UnityPlayer.dll or resources.assets^)
        echo        onto Split_25MB_For_GitHub.bat.
        pause
        exit /b 1
    )
) else (
    set "TARGET_FILE=%~f1"
)

if not exist "%TARGET_FILE%" (
    echo [ERROR] File not found: "%TARGET_FILE%"
    pause
    exit /b 1
)

echo Splitting "%TARGET_FILE%" into 20 MB parts ^(^<25 MB GitHub browser upload limit^)...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$src = '%TARGET_FILE%'; " ^
  "$chunkSize = 20 * 1024 * 1024; " ^
  "$inStream = [System.IO.File]::OpenRead($src); " ^
  "try { " ^
  "  $buf = New-Object byte[] $chunkSize; " ^
  "  $idx = 1; " ^
  "  while (($read = $inStream.Read($buf, 0, $buf.Length)) -gt 0) { " ^
  "    $partPath = ('{0}.part{1}' -f $src, $idx); " ^
  "    $outStream = [System.IO.File]::Create($partPath); " ^
  "    try { $outStream.Write($buf, 0, $read) } finally { $outStream.Close() }; " ^
  "    Write-Host ('  Created {0} ({1:N2} MB)' -f $partPath, ($read / 1MB)); " ^
  "    $idx++; " ^
  "  } " ^
  "} finally { $inStream.Close() }"

if errorlevel 1 (
    echo [ERROR] Failed to split file.
    pause
    exit /b 1
)

echo.
echo Done! Upload the .part1 / .part2 files via GitHub web upload ^(each is ^<= 20 MB^).
echo Run Restore_Split_Files.bat ^(or Play_Windows7_64bit.bat^) to join them back.
pause
exit /b 0
