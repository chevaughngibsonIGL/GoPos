@echo off
REM Test script for GoPosAddon
REM UID: 0001 | AMT: 15 | SKU: 0000000009232
REM  set devmgr_show_nonpresent_devices=0
set APP_PATH="C:\Users\Chevaughn.Gibson\Documents\Projects\GoPosTopupaddon\GoPos.TopupAddon.exe"

echo Testing GoPosAddon with parameters...
echo UID: 0001
echo AMT: 15
echo SKU: 0000000009232
echo ---------------------------------------

set JSON={"uid":"0001","amt":"15","sku":"0000000009232"}

if exist %APP_PATH% (
    %APP_PATH% --sale "%JSON%"
) else (
    echo ERROR: Application not found at %APP_PATH%
    pause
)

echo.
echo Launch command sent.
pause