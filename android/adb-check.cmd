@echo off
rem ---------------------------------------------------------------------------
rem  SFS install checker (Windows CMD)
rem
rem  Tells you why "App not installed" happens on a phone, using the phone's own
rem  properties, and can try the install so you get the real error code.
rem
rem    adb-check.cmd                          just the facts + verdict
rem    adb-check.cmd "C:\path\game.apk"       facts, verdict, then adb install -r
rem
rem  Needs adb once:  winget install Google.PlatformTools
rem  Phone side: Settings > About > tap "Build number" 7x, then Developer
rem  options > USB debugging, and accept the prompt on the phone.
rem ---------------------------------------------------------------------------
setlocal enabledelayedexpansion
echo === SFS install checker ===
echo.

where adb >nul 2>&1
if errorlevel 1 (
  echo [x] adb not found.
  echo     Install it with:  winget install Google.PlatformTools
  echo     Then close and reopen the command prompt.
  exit /b 2
)

adb start-server >nul 2>&1
set "STATE="
for /f "delims=" %%s in ('adb get-state 2^>nul') do set "STATE=%%s"
if /i not "!STATE!"=="device" (
  echo [x] No authorised device.
  echo     - USB cable connected and "File transfer" mode chosen?
  echo     - Developer options ^> USB debugging switched on?
  echo     - Accept the "Allow USB debugging" prompt on the phone.
  exit /b 3
)

set "MODEL="
set "SDK="
set "ABIS="
for /f "delims=" %%a in ('adb shell getprop ro.product.model 2^>nul') do set "MODEL=%%a"
for /f "delims=" %%a in ('adb shell getprop ro.build.version.sdk 2^>nul') do set "SDK=%%a"
for /f "delims=" %%a in ('adb shell getprop ro.product.cpu.abilist 2^>nul') do set "ABIS=%%a"
if not defined ABIS (
  for /f "delims=" %%a in ('adb shell getprop ro.product.cpu.abi 2^>nul') do set "ABIS=%%a"
)

echo Model       : !MODEL!
echo Android SDK : !SDK!   (23 = Android 6.0, 26 = 8.0)
echo ABIs        : !ABIS!
echo.

set "VERDICT=OK - this phone can run the APK"
echo !ABIS! | findstr /i "armeabi" >nul
if errorlevel 1 set "VERDICT=NO ARM SUPPORT - the APK is armeabi-v7a only, this CPU cannot run it"
echo !SDK!  | findstr /r /c:"^2[0-2]" >nul
if not errorlevel 1 set "VERDICT=ANDROID TOO OLD - Android 6.0 ^(SDK 23^) or newer is required"

echo Verdict: !VERDICT!
echo.
if not "!VERDICT!"=="OK - this phone can run the APK" exit /b 4

if "%~1"=="" (
  echo Pass an APK to try the install, for example:
  echo     adb-check.cmd "%USERPROFILE%\Downloads\Spaceflight.Simulator_1.7.00.0_arm32-slim.apk"
  exit /b 0
)

echo Installing "%~1" ...
echo (uninstall any existing copy first if this fails with UPDATE_INCOMPATIBLE)
adb install -r "%~1"
if errorlevel 1 (
  echo.
  echo Install failed. The code above means:
  echo   INSTALL_FAILED_NO_MATCHING_ABIS   wrong CPU architecture for this phone
  echo   INSTALL_FAILED_INSUFFICIENT_STORAGE   free more internal storage
  echo   INSTALL_FAILED_UPDATE_INCOMPATIBLE    a copy signed with another key exists
  echo   INSTALL_FAILED_OLDER_SDK          Android version below 6.0
  echo   INSTALL_FAILED_VERIFICATION_FAILURE   Play Protect blocked it; allow the install
  exit /b 5
)
echo.
echo Installed.
exit /b 0
