@echo off
setlocal EnableDelayedExpansion
title GoPos TopupAddon - Installer

:: ============================================================================
:: GoPos TopupAddon Installer
:: Interlinc Group
:: ============================================================================

:: ============================================================================
:: File Manifest
:: ============================================================================
set "SQL_FILES=digictsldtu.sql exittsldtu.sql bmotsldtu.sql"
set "BATCH_FILE=GoPosAddon-Desktop.bat"
set "APP_FILES=GoPos.TopupAddon.exe GoPos.TopupAddon.dll.config config.json"
set "DLL_FILES=PenImc_cor3.dll PresentationNative_cor3.dll vcruntime140_cor3.dll wpfgfx_cor3.dll D3DCompiler_47_cor3.dll"
set "ASSETS_FOLDER=assets"

set "STORE_OFFICE_DIR=C:\storeman\Office"
set "APP_INSTALL_DIR=C:\Interlinc\GoPos.Topup"
set "SOURCE_DIR=%~dp0"

:: ============================================================================
:: 1. Administrator Rights Check
:: ============================================================================
cls
echo ============================================================
echo   GoPos TopupAddon Installer - Interlinc Group
echo ============================================================
echo.
echo Checking for administrator permissions...
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo.
    echo  ERROR: This installer must be run as Administrator.
    echo  Please right-click Installation.bat and select
    echo  "Run as administrator", then try again.
    echo.
    pause
    exit /b 1
)
echo  [OK] Administrator permissions confirmed.
echo.

:: ============================================================================
:: 2. User Choice: Copy or Move files
:: ============================================================================
:getChoice
cls
echo ============================================================
echo   GoPos TopupAddon Installer - Interlinc Group
echo ============================================================
echo.
echo  File Operation
echo  --------------
echo  (C) COPY  - Install files and keep originals in this folder
echo  (M) MOVE  - Install files and remove them from this folder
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
:: 3. SQL Files + Batch File -> C:\storeman\Office
:: ============================================================================
echo ============================================================
echo   Step 1 of 2 : Deploying files to %STORE_OFFICE_DIR%
echo ============================================================
echo.

:: Verify target directory exists — hard stop if not
if not exist "%STORE_OFFICE_DIR%\" (
    echo  ERROR: The required directory does not exist:
    echo.
    echo    %STORE_OFFICE_DIR%
    echo.
    echo  This directory must be created before running the installer.
    echo  Please create it and run the installer again.
    echo.
    pause
    exit /b 1
)
echo  [OK] Directory found: %STORE_OFFICE_DIR%
echo.

:: ---- SQL Files ----
echo  Processing SQL files...
echo.
for %%f in (%SQL_FILES%) do (
    if exist "%SOURCE_DIR%%%f" (

        :: If destination file already exists, back it up with an incrementing .bak_N suffix
        if exist "%STORE_OFFICE_DIR%\%%f" (
            set "BAK_N=1"
            :findBakSlot_%%f
            if exist "%STORE_OFFICE_DIR%\%%f.bak_!BAK_N!" (
                set /a BAK_N=!BAK_N!+1
                goto findBakSlot_%%f
            )
            ren "%STORE_OFFICE_DIR%\%%f" "%%f.bak_!BAK_N!"
            if !errorlevel! neq 0 (
                echo   [ERROR] Could not rename existing "%%f" — check permissions.
                pause
                exit /b 1
            )
            echo   [BAK] Existing "%%f" renamed to "%%f.bak_!BAK_N!"
        )

        :: Now place the new file
        %OPERATION_VERB% "%SOURCE_DIR%%%f" "%STORE_OFFICE_DIR%\%%f" >nul
        if !errorlevel! neq 0 (
            echo   [ERROR] Failed to %OPERATION_VERB% "%%f"
            pause
            exit /b 1
        )
        echo   [OK] %%f

    ) else (
        echo   [WARN] "%%f" not found in source — skipping.
    )
)
echo.

:: ---- GoPosAddon-Desktop.bat ----
echo  %OPERATION_DISPLAY% %BATCH_FILE%...
if exist "%SOURCE_DIR%%BATCH_FILE%" (
    if exist "%STORE_OFFICE_DIR%\%BATCH_FILE%" (
        echo.
        echo   [!] "%BATCH_FILE%" already exists at destination.
        choice /C YN /N /M "   Overwrite it? (Y=Yes / N=No): "
        if errorlevel 2 (
            echo   [SKIP] %BATCH_FILE% ^(not overwritten^)
            goto skipBatch
        )
    )
    %OPERATION_VERB% "%SOURCE_DIR%%BATCH_FILE%" "%STORE_OFFICE_DIR%\%BATCH_FILE%" >nul
    if !errorlevel! neq 0 (
        echo   [ERROR] Failed to %OPERATION_VERB% %BATCH_FILE%
        pause
        exit /b 1
    )
    echo   [OK] %BATCH_FILE%
) else (
    echo   [WARN] %BATCH_FILE% not found in source directory.
)
:skipBatch
echo.
pause
cls

:: ============================================================================
:: 4. Application Files + Assets -> C:\Program Files\Interlinc Group\GoPos.Topup
:: ============================================================================
echo ============================================================
echo   Step 2 of 2 : Deploying application to %APP_INSTALL_DIR%
echo ============================================================
echo.

if not exist "%APP_INSTALL_DIR%\" (
    echo  Creating directory: %APP_INSTALL_DIR%
    mkdir "%APP_INSTALL_DIR%"
    if !errorlevel! neq 0 (
        echo   [ERROR] Could not create %APP_INSTALL_DIR%.
        echo   Ensure you are running as Administrator.
        pause
        exit /b 1
    )
    echo   [OK] Directory created.
    echo.
) else (
    echo  [OK] Directory found: %APP_INSTALL_DIR%
    echo.
)

:: ---- EXE, Config, JSON ----
echo  %OPERATION_DISPLAY% application files...
for %%f in (%APP_FILES%) do (
    if exist "%SOURCE_DIR%%%f" (
        %OPERATION_VERB% "%SOURCE_DIR%%%f" "%APP_INSTALL_DIR%\%%f" >nul
        if !errorlevel! neq 0 (
            echo   [ERROR] Failed to %OPERATION_VERB% "%%f"
            pause
            exit /b 1
        )
        echo   [OK] %%f
    ) else (
        echo   [WARN] "%%f" not found in source — skipping.
    )
)
echo.

:: ---- DLLs ----
echo  %OPERATION_DISPLAY% DLL libraries...
for %%f in (%DLL_FILES%) do (
    if exist "%SOURCE_DIR%%%f" (
        %OPERATION_VERB% "%SOURCE_DIR%%%f" "%APP_INSTALL_DIR%\%%f" >nul
        if !errorlevel! neq 0 (
            echo   [ERROR] Failed to %OPERATION_VERB% "%%f"
            pause
            exit /b 1
        )
        echo   [OK] %%f
    ) else (
        echo   [WARN] "%%f" not found in source — skipping.
    )
)
echo.

:: ---- Assets Folder ----
echo  %OPERATION_DISPLAY% assets folder...
if exist "%SOURCE_DIR%%ASSETS_FOLDER%\" (
    if not exist "%APP_INSTALL_DIR%\%ASSETS_FOLDER%\" (
        mkdir "%APP_INSTALL_DIR%\%ASSETS_FOLDER%"
    )
    robocopy "%SOURCE_DIR%%ASSETS_FOLDER%" "%APP_INSTALL_DIR%\%ASSETS_FOLDER%" /E /NFL /NDL /NJH /NJS >nul
    if !errorlevel! geq 4 (
        echo   [ERROR] Failed to copy assets folder contents.
        pause
        exit /b 1
    )
    :: If MOVE was chosen, remove the source assets folder after copying
    if "%OPERATION%"=="MOVE" (
        rd /s /q "%SOURCE_DIR%%ASSETS_FOLDER%"
    )
    echo   [OK] assets\
) else (
    echo   [WARN] Assets folder not found in source — skipping.
)
echo.
pause
cls

:: ============================================================================
:: 5. Post-Install Validation
:: ============================================================================
echo ============================================================
echo   Validating Installation
echo ============================================================
echo.
set "FAIL=0"

:: --- Validate SQL files in C:\storeman\Office ---
echo  Checking SQL files in %STORE_OFFICE_DIR%:
for %%f in (%SQL_FILES%) do (
    if exist "%STORE_OFFICE_DIR%\%%f" (
        echo   [OK] %%f
    ) else (
        echo   [MISSING] %%f
        set "FAIL=1"
    )
)
echo.

:: --- Validate batch file in C:\storeman\Office ---
echo  Checking launcher in %STORE_OFFICE_DIR%:
if exist "%STORE_OFFICE_DIR%\%BATCH_FILE%" (
    echo   [OK] %BATCH_FILE%
) else (
    echo   [MISSING] %BATCH_FILE%
    set "FAIL=1"
)
echo.

:: --- Validate app files in Program Files ---
echo  Checking application files in %APP_INSTALL_DIR%:
for %%f in (%APP_FILES%) do (
    if exist "%APP_INSTALL_DIR%\%%f" (
        echo   [OK] %%f
    ) else (
        echo   [MISSING] %%f
        set "FAIL=1"
    )
)
echo.

:: --- Validate DLLs in Program Files ---
echo  Checking DLL libraries in %APP_INSTALL_DIR%:
for %%f in (%DLL_FILES%) do (
    if exist "%APP_INSTALL_DIR%\%%f" (
        echo   [OK] %%f
    ) else (
        echo   [MISSING] %%f
        set "FAIL=1"
    )
)
echo.

:: --- Validate assets folder in Program Files ---
echo  Checking assets folder in %APP_INSTALL_DIR%:
if exist "%APP_INSTALL_DIR%\%ASSETS_FOLDER%\" (
    echo   [OK] assets\
) else (
    echo   [MISSING] assets\
    set "FAIL=1"
)
echo.

:: ============================================================================
:: 6. Result
:: ============================================================================
echo ============================================================
if "%FAIL%"=="1" (
    echo   RESULT: INSTALLATION INCOMPLETE
    echo   One or more files are missing from their destination.
    echo   Please review the errors above and re-run the installer.
) else (
    echo   RESULT: INSTALLATION SUCCESSFUL
    echo   All files verified. GoPos TopupAddon is ready.
)
echo ============================================================
echo.
pause
endlocal
