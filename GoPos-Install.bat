@echo off
setlocal EnableDelayedExpansion
title GoPos - Installer

:: ============================================================================
:: GoPos Combined Installer
:: Installs GoPos.TopupExtention + GoPos.Settings
:: Interlinc Group
:: ============================================================================

set "SOURCE_DIR=%~dp0"

:: App directories inside the package
set "TOPUP_SRC=%SOURCE_DIR%GoPos.TopupExtention"
set "SETTINGS_SRC=%SOURCE_DIR%GoPos.Settings"
set "STOREMAN_SRC=%SOURCE_DIR%storeman"

:: Destination paths
set "TOPUP_INSTALL_DIR=C:\Interlinc\GoPos.Topup"
set "SETTINGS_INSTALL_DIR=C:\Interlinc\GoPos.Settings"
set "STORE_OFFICE_DIR=C:\storeman\Office"

:: Key file names
set "TOPUP_EXE=GoPos.TopupExtention.exe"
set "SETTINGS_EXE=GoPos.Settings.exe"
set "LAUNCHER_BAT=GoPosAddon-Desktop.bat"
set "SQL_FILES=digictsldtu.sql exittsldtu.sql bmotsldtu.sql"
set "ASSETS_FOLDER=assets"

:: ============================================================================
:: 1. Administrator check
:: ============================================================================
cls
echo ============================================================
echo   GoPos Installer - Interlinc Group
echo ============================================================
echo.
echo Checking for administrator permissions...
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo.
    echo  ERROR: This installer must be run as Administrator.
    echo  Please right-click GoPos-Install.bat and choose
    echo  "Run as administrator", then try again.
    echo.
    pause
    exit /b 1
)
echo  [OK] Administrator permissions confirmed.
echo.

:: ============================================================================
:: 2. Source validation
:: ============================================================================
echo Validating package contents...
echo.
set "SRC_FAIL=0"

if not exist "%TOPUP_SRC%\%TOPUP_EXE%" (
    echo  [MISSING] GoPos.TopupExtention\%TOPUP_EXE%
    set "SRC_FAIL=1"
)
if not exist "%SETTINGS_SRC%\%SETTINGS_EXE%" (
    echo  [MISSING] GoPos.Settings\%SETTINGS_EXE%
    set "SRC_FAIL=1"
)

if "%SRC_FAIL%"=="1" (
    echo.
    echo  Package is incomplete. Please re-run Build-Package.ps1 and try again.
    echo.
    pause
    exit /b 1
)
echo  [OK] Package contents verified.
echo.
pause
cls

:: ============================================================================
:: 3. File operation choice
:: ============================================================================
:getChoice
cls
echo ============================================================
echo   GoPos Installer - Interlinc Group
echo ============================================================
echo.
echo  File Operation
echo  --------------
echo  (C) COPY  - Install and keep originals in this folder
echo  (M) MOVE  - Install and remove originals from this folder
echo.
choice /C CM /N /M "  Enter C to Copy or M to Move: "

if errorlevel 2 (
    set "OPERATION=MOVE"
    set "OPERATION_VERB=move"
    set "OPERATION_DISPLAY=Moving"
) else (
    set "OPERATION=COPY"
    set "OPERATION_VERB=copy"
    set "OPERATION_DISPLAY=Copying"
)

echo.
echo  You selected: %OPERATION%
echo.
pause
cls

:: ============================================================================
:: 4. STEP 1 — Install GoPos.TopupExtention
:: ============================================================================
echo ============================================================
echo   Step 1 of 3 : GoPos.TopupExtention -> %TOPUP_INSTALL_DIR%
echo ============================================================
echo.

if not exist "%TOPUP_INSTALL_DIR%\" (
    echo  Creating directory: %TOPUP_INSTALL_DIR%
    mkdir "%TOPUP_INSTALL_DIR%"
    if !errorlevel! neq 0 (
        echo  [ERROR] Could not create %TOPUP_INSTALL_DIR%. Ensure you are running as Administrator.
        pause
        exit /b 1
    )
    echo  [OK] Directory created.
    echo.
) else (
    echo  [OK] Directory found: %TOPUP_INSTALL_DIR%
    echo.
)

echo  %OPERATION_DISPLAY% application files...
for %%f in ("%TOPUP_EXE%" "config.json") do (
    if exist "%TOPUP_SRC%\%%~f" (
        %OPERATION_VERB% "%TOPUP_SRC%\%%~f" "%TOPUP_INSTALL_DIR%\%%~f" >nul
        if !errorlevel! neq 0 (
            echo  [ERROR] Failed to %OPERATION_VERB% %%~f
            pause
            exit /b 1
        )
        echo  [OK] %%~f
    ) else (
        echo  [WARN] %%~f not found — skipping.
    )
)
echo.

echo  %OPERATION_DISPLAY% assets folder...
if exist "%TOPUP_SRC%\%ASSETS_FOLDER%\" (
    if not exist "%TOPUP_INSTALL_DIR%\%ASSETS_FOLDER%\" mkdir "%TOPUP_INSTALL_DIR%\%ASSETS_FOLDER%"
    robocopy "%TOPUP_SRC%\%ASSETS_FOLDER%" "%TOPUP_INSTALL_DIR%\%ASSETS_FOLDER%" /E /NFL /NDL /NJH /NJS >nul
    if !errorlevel! geq 4 (
        echo  [ERROR] Failed to copy assets folder.
        pause
        exit /b 1
    )
    if "%OPERATION%"=="MOVE" rd /s /q "%TOPUP_SRC%\%ASSETS_FOLDER%"
    echo  [OK] assets\
) else (
    echo  [WARN] assets\ not found — skipping.
)
echo.
pause
cls

:: ============================================================================
:: 5. STEP 2 — Install GoPos.Settings
:: ============================================================================
echo ============================================================
echo   Step 2 of 3 : GoPos.Settings -> %SETTINGS_INSTALL_DIR%
echo ============================================================
echo.

if not exist "%SETTINGS_INSTALL_DIR%\" (
    echo  Creating directory: %SETTINGS_INSTALL_DIR%
    mkdir "%SETTINGS_INSTALL_DIR%"
    if !errorlevel! neq 0 (
        echo  [ERROR] Could not create %SETTINGS_INSTALL_DIR%. Ensure you are running as Administrator.
        pause
        exit /b 1
    )
    echo  [OK] Directory created.
    echo.
) else (
    echo  [OK] Directory found: %SETTINGS_INSTALL_DIR%
    echo.
)

echo  %OPERATION_DISPLAY% Settings application...
robocopy "%SETTINGS_SRC%" "%SETTINGS_INSTALL_DIR%" /E /NFL /NDL /NJH /NJS >nul
if !errorlevel! geq 4 (
    echo  [ERROR] Failed to copy GoPos.Settings files.
    pause
    exit /b 1
)
echo  [OK] GoPos.Settings
echo.
pause
cls

:: ============================================================================
:: 6. STEP 3 — Storeman files (SQL + desktop launcher)
:: ============================================================================
echo ============================================================
echo   Step 3 of 3 : Storeman files -> %STORE_OFFICE_DIR%
echo ============================================================
echo.

if not exist "%STORE_OFFICE_DIR%\" (
    echo  ERROR: The required directory does not exist:
    echo.
    echo    %STORE_OFFICE_DIR%
    echo.
    echo  This directory must exist before running the installer.
    echo  Create it and re-run. Skipping storeman files.
    echo.
    goto skipStoreman
)
echo  [OK] Directory found: %STORE_OFFICE_DIR%
echo.

echo  %OPERATION_DISPLAY% SQL files...
for %%f in (%SQL_FILES%) do (
    if exist "%STOREMAN_SRC%\%%f" (
        if exist "%STORE_OFFICE_DIR%\%%f" (
            set "BAK_N=1"
            :findBak_%%f
            if exist "%STORE_OFFICE_DIR%\%%f.bak_!BAK_N!" (
                set /a BAK_N=!BAK_N!+1
                goto findBak_%%f
            )
            ren "%STORE_OFFICE_DIR%\%%f" "%%f.bak_!BAK_N!"
            echo  [BAK] %%f renamed to %%f.bak_!BAK_N!
        )
        %OPERATION_VERB% "%STOREMAN_SRC%\%%f" "%STORE_OFFICE_DIR%\%%f" >nul
        if !errorlevel! neq 0 (
            echo  [ERROR] Failed to %OPERATION_VERB% %%f
            pause
            exit /b 1
        )
        echo  [OK] %%f
    ) else (
        echo  [WARN] %%f not found — skipping.
    )
)
echo.

echo  %OPERATION_DISPLAY% desktop launcher...
if exist "%STOREMAN_SRC%\%LAUNCHER_BAT%" (
    if exist "%STORE_OFFICE_DIR%\%LAUNCHER_BAT%" (
        choice /C YN /N /M "  %LAUNCHER_BAT% already exists. Overwrite? (Y/N): "
        if errorlevel 2 (
            echo  [SKIP] %LAUNCHER_BAT% ^(not overwritten^)
            goto skipLauncher
        )
    )
    %OPERATION_VERB% "%STOREMAN_SRC%\%LAUNCHER_BAT%" "%STORE_OFFICE_DIR%\%LAUNCHER_BAT%" >nul
    if !errorlevel! neq 0 (
        echo  [ERROR] Failed to %OPERATION_VERB% %LAUNCHER_BAT%
        pause
        exit /b 1
    )
    echo  [OK] %LAUNCHER_BAT%
) else (
    echo  [WARN] %LAUNCHER_BAT% not found — skipping.
)
:skipLauncher
echo.

:skipStoreman
pause
cls

:: ============================================================================
:: 7. Post-install validation
:: ============================================================================
echo ============================================================
echo   Validating Installation
echo ============================================================
echo.
set "FAIL=0"

echo  GoPos.TopupExtention (%TOPUP_INSTALL_DIR%):
if exist "%TOPUP_INSTALL_DIR%\%TOPUP_EXE%" (
    echo  [OK] %TOPUP_EXE%
) else (
    echo  [MISSING] %TOPUP_EXE%
    set "FAIL=1"
)
echo.

echo  GoPos.Settings (%SETTINGS_INSTALL_DIR%):
if exist "%SETTINGS_INSTALL_DIR%\%SETTINGS_EXE%" (
    echo  [OK] %SETTINGS_EXE%
) else (
    echo  [MISSING] %SETTINGS_EXE%
    set "FAIL=1"
)
echo.

if exist "%STORE_OFFICE_DIR%\" (
    echo  Storeman files (%STORE_OFFICE_DIR%):
    for %%f in (%SQL_FILES%) do (
        if exist "%STORE_OFFICE_DIR%\%%f" (
            echo  [OK] %%f
        ) else (
            echo  [MISSING] %%f
            set "FAIL=1"
        )
    )
    if exist "%STORE_OFFICE_DIR%\%LAUNCHER_BAT%" (
        echo  [OK] %LAUNCHER_BAT%
    ) else (
        echo  [MISSING] %LAUNCHER_BAT%
        set "FAIL=1"
    )
    echo.
)

:: ============================================================================
:: 8. Result
:: ============================================================================
echo ============================================================
if "%FAIL%"=="1" (
    echo   RESULT: INSTALLATION INCOMPLETE
    echo   One or more files are missing. Review the errors above
    echo   and re-run the installer.
) else (
    echo   RESULT: INSTALLATION SUCCESSFUL
    echo.
    echo   Next step: run GoPos.Settings.exe as Administrator to
    echo   configure the device before first use.
)
echo ============================================================
echo.
pause
endlocal
