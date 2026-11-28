@echo off
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"

set "JOINED_ANY=0"

for %%F in ("*.part1" "Spaceflight Simulator_Data\*.part1") do (
    if exist "%%~F" (
        set "PART1=%%~fF"
        set "BASE=!PART1:~0,-6!"
        echo Restoring "!BASE!" from 20 MB split parts...
        set "CMD_PARTS="
        for /L %%N in (1,1,20) do (
            if exist "!BASE!.part%%N" (
                if defined CMD_PARTS (
                    set "CMD_PARTS=!CMD_PARTS!+"!BASE!.part%%N""
                ) else (
                    set "CMD_PARTS="!BASE!.part%%N""
                )
            )
        )
        copy /b !CMD_PARTS! "!BASE!" >nul
        if errorlevel 1 (
            echo [ERROR] Failed to restore "!BASE!"
            if /I not "%~1"=="--no-pause" pause
            exit /b 1
        ) else (
            echo   [OK] Restored "!BASE!"
            set "JOINED_ANY=1"
        )
    )
)

if "%JOINED_ANY%"=="0" (
    echo No *.part1 split archives found needing restoration.
)

if /I not "%~1"=="--no-pause" pause
exit /b 0
