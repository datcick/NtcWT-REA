@echo off
setlocal enabledelayedexpansion

echo ======================================================================
echo    PaiLung NTC (.MD / .WAC) LibreSprite ^& Aseprite Extension Installer
echo ======================================================================
echo.

set SCRIPT_DIR=%~dp0
set LS_APPDATA=%APPDATA%\LibreSprite
set ASE_APPDATA=%APPDATA%\Aseprite

:: 1. Install for LibreSprite
echo [1/2] Checking for LibreSprite...
if not exist "%LS_APPDATA%\scripts" mkdir "%LS_APPDATA%\scripts"
if not exist "%LS_APPDATA%\palettes" mkdir "%LS_APPDATA%\palettes"

copy /Y "%SCRIPT_DIR%palettes\PaiLung_NTC.gpl" "%LS_APPDATA%\palettes\" >nul
:: Copy scripts, filling in this user's scripts folder (JS string, so backslashes are doubled)
for %%F in (ntc_import.js ntc_export.js) do (
    powershell -NoProfile -ExecutionPolicy Bypass -Command ^
      "$dir = (Join-Path $env:APPDATA 'LibreSprite\scripts').Replace('\', '\\');" ^
      "$src = [IO.File]::ReadAllText('%SCRIPT_DIR%libresprite\%%F');" ^
      "[IO.File]::WriteAllText((Join-Path $env:APPDATA 'LibreSprite\scripts\%%F'), $src.Replace('__NTC_SCRIPTS_DIR__', $dir), (New-Object Text.UTF8Encoding $false))"
)

if not exist "%LS_APPDATA%\scripts\gui" mkdir "%LS_APPDATA%\scripts\gui"
if not exist "%LS_APPDATA%\scripts\core" mkdir "%LS_APPDATA%\scripts\core"
copy /Y "%SCRIPT_DIR%gui\*.*" "%LS_APPDATA%\scripts\gui\" >nul
copy /Y "%SCRIPT_DIR%core\*.*" "%LS_APPDATA%\scripts\core\" >nul

echo   [OK] Installed PaiLung_NTC.gpl into LibreSprite palettes
echo   [OK] Installed ntc_import.js, ntc_export.js, gui and core into LibreSprite scripts
echo.

:: 2. Install for Aseprite (if present)
echo [2/2] Checking for Aseprite...
if exist "%ASE_APPDATA%" (
    if not exist "%ASE_APPDATA%\scripts" mkdir "%ASE_APPDATA%\scripts"
    if not exist "%ASE_APPDATA%\palettes" mkdir "%ASE_APPDATA%\palettes"

    copy /Y "%SCRIPT_DIR%palettes\PaiLung_NTC.gpl" "%ASE_APPDATA%\palettes\" >nul
    copy /Y "%SCRIPT_DIR%aseprite\ntc_import.lua" "%ASE_APPDATA%\scripts\" >nul
    copy /Y "%SCRIPT_DIR%aseprite\ntc_export.lua" "%ASE_APPDATA%\scripts\" >nul

    echo   [OK] Installed PaiLung_NTC.gpl into Aseprite palettes
    echo   [OK] Installed ntc_import.lua and ntc_export.lua into Aseprite scripts
) else (
    echo   [INFO] Aseprite profile not found in APPDATA - skipped.
)
echo.

echo ======================================================================
echo    Installation Completed Successfully!
echo ======================================================================
echo.
echo Quick Start Guide:
echo 1. Launch LibreSprite or Aseprite.
echo 2. Go to: File ^> Scripts ^> ntc_import to open existing .MD files.
echo 3. Design your pattern using the PaiLung NTC 16-color palette.
echo 4. Go to: File ^> Scripts ^> ntc_export to validate and compile to .MD.
echo.
