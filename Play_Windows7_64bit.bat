@echo off
setlocal EnableExtensions
cd /d "%~dp0"
title Spaceflight Simulator 1.6.00.16 - Windows 7 SP1 64-bit Launcher

echo ================================================================
echo   Spaceflight Simulator 1.6.00.16 - Windows 7 64-bit Launcher
echo ================================================================
echo.

REM 1. Rejoin any <25MB split files (*.part1 + *.part2) if present
if exist "UnityPlayer.dll.part1" (
    if not exist "UnityPlayer.dll" call "Restore_Split_Files.bat" --no-pause
)
if exist "Spaceflight Simulator_Data\resources.assets.part1" (
    if not exist "Spaceflight Simulator_Data\resources.assets" call "Restore_Split_Files.bat" --no-pause
)

REM 2. If user downloaded resources.assets from Release 'r' into the root folder, move it into Data
if exist "resources.assets" (
    if not exist "Spaceflight Simulator_Data\resources.assets" (
        echo Moving "resources.assets" into "Spaceflight Simulator_Data\"...
        move /y "resources.assets" "Spaceflight Simulator_Data\resources.assets" >nul
    )
)

REM 3. Fetch resources.assets from GitHub Release 'r' if still missing
if not exist "Spaceflight Simulator_Data\resources.assets" (
    call "Download_Release_Assets_Win7.bat" --no-pause
    if errorlevel 1 (
        pause
        exit /b 1
    )
)

REM 4. Verify win7fix.dll & icu.dll shims
if not exist "win7fix.dll" (
    echo [ERROR] Missing win7fix.dll in game folder!
    pause
    exit /b 1
)

if not exist "UnityPlayer.dll" (
    echo [ERROR] Missing UnityPlayer.dll in game folder!
    pause
    exit /b 1
)

REM 5. If user copied stock unpatched Release 'r' UnityPlayer.dll (33,534,376 B), patch it in-place!
for %%A in ("UnityPlayer.dll") do set "UP_SIZE=%%~zA"
if "%UP_SIZE%"=="33534376" (
    if exist "windows7_fix\Apply_Win7_Patch.ps1" (
        echo Detected unpatched stock Release 'r' UnityPlayer.dll ^(33,534,376 bytes^).
        echo Applying Windows 7 SP1 64-bit patch in-place...
        powershell -NoProfile -ExecutionPolicy Bypass -File "windows7_fix\Apply_Win7_Patch.ps1" -DllPath "UnityPlayer.dll"
        if errorlevel 1 (
            echo [ERROR] Failed to patch UnityPlayer.dll!
            pause
            exit /b 1
        )
    )
)

if exist "icu.dll" (
    if not exist "Spaceflight Simulator_Data\Plugins\x86_64\icu.dll" (
        copy /y "icu.dll" "Spaceflight Simulator_Data\Plugins\x86_64\icu.dll" >nul 2>&1
    )
)

REM 6. Check Windows 7 Universal CRT (KB2999226 / VC++ 2015-2022 Redist x64) for Firebase plugins
if not exist "%SystemRoot%\System32\ucrtbase.dll" (
    if not exist "ucrtbase.dll" (
        echo [WARNING] Windows 7 Universal CRT ^(ucrtbase.dll / KB2999226^) was not found
        echo           in %SystemRoot%\System32.
        echo           Firebase plugins require Visual C++ 2015-2022 Redistributable ^(x64^)
        echo           and Windows 7 Update KB2999226 ^(or KB3118401^).
        echo.
    )
)

if exist "SFS_Win7_FPS_Booster.exe" (
    echo Launching Spaceflight Simulator via Rust Windows 7 144-FPS Booster...
    start "" "SFS_Win7_FPS_Booster.exe" %*
    exit /b 0
)

echo Launching Spaceflight Simulator ^(Direct3D 11 Windows 7 64-bit mode^)...
start "" "Spaceflight Simulator.exe" -force-d3d11 -nolog %*
exit /b 0
