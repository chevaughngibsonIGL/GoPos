REM Date Created - October 28th, 2013
REM Date Modified - March 18th, 2026
REM Purpose - Launching GoPosAddon from the Command Line

@echo off
cls

setlocal EnableDelayedExpansion

REM =========================
REM Application Configuration
REM =========================
set "APP_DIR=C:\Interlinc\GoPos.Topup"
set "APP_EXE=GoPos.TopupAddon.exe"
set "APP_ARGS=--sale"

REM =========================
REM Default Values
REM =========================
set UID=0
set AMT=0
set SKU=0

set HasUID=0
set HasInvalidArguments=1
set HasExitCode=0
set HasAmt=0
set HasSku=0

set argCount=0
set valPos=0

REM =========================
REM Parse Arguments
REM =========================
for %%i in (%*) do (

	set /a argCount=!argCount!+1

	if /i "%%i"=="uid" (
		set /a HasUID=1
		set /a valPos=!argCount!+1
		call set "UID=%%!%valPos!"
		set /a HasInvalidArguments=0
	)

	if /i "%%i"=="exit" (
		set /a HasExitCode=1
		set /a HasInvalidArguments=0
	)

	if /i "%%i"=="amt" (
		set /a HasAmt=1
		set /a valPos=!argCount!+1
		call set "AMT=%%!%valPos!"
		set /a HasInvalidArguments=0
	)

	if /i "%%i"=="sku" (
		set /a HasSku=1
		set /a valPos=!argCount!+1
		call set "SKU=%%!%valPos!"
		set /a HasInvalidArguments=0
	)
)

REM =========================
REM Build Arguments
REM =========================
if %HasExitCode%==1 (
	set "APP_ARGS=%APP_ARGS% exit"
	goto Run
)

if %HasUID%==1 (
	set "APP_ARGS=%APP_ARGS% %UID%"
)

if %HasAmt%==1 (
	if %HasUID%==1 (
		set "APP_ARGS=%APP_ARGS% %AMT%"
	) else (
		goto ArgumentError
	)
)

if %HasSku%==1 (
	if %HasAmt%==1 (
		if %HasUID%==1 (
			set "APP_ARGS=%APP_ARGS% %SKU%"
		) else (
			goto ArgumentError
		)
	) else (
		goto ArgumentError
	)
)

if %HasInvalidArguments%==1 goto ArgumentError

goto Run

REM =========================
REM Execute Application
REM =========================
:Run

IF EXIST "%APP_DIR%\%APP_EXE%" (
	goto Launch
) ELSE (
	goto DirectTopUpInstallRequired
)

:Launch

cd /d "%APP_DIR%"

echo Launching:
echo "%APP_DIR%\%APP_EXE%" %APP_ARGS%
echo.

REM Correct START syntax:
REM start "" "path-to-exe" arguments

start "" "%APP_DIR%\%APP_EXE%" %APP_ARGS%

goto End

REM =========================
REM Errors
REM =========================
:DirectTopUpInstallRequired
echo.
echo Error: Interlinc GoPos.Addon not found! Please install it and then run this file again!
goto End

:ArgumentError
echo.
echo Error: Invalid Arguments! Please refer to usage documentation.
goto End

:End
echo.
REM pause
