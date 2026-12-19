@echo off
chcp 65001 >nul
title Install IdleKicker Auto-Start

set "EXE=%~dp0IdleKicker.exe"
set "TASK=IdleKickerAutoStart"

if not exist "%EXE%" (
    echo [ERROR] IdleKicker.exe not found in this folder.
    pause
    exit /b 1
)

echo Installing auto-start task...
schtasks /Create /TN "%TASK%" /TR "\"%EXE%\"" /SC ONLOGON /RL HIGHEST /F

if %errorlevel% equ 0 (
    echo.
    echo [OK] Auto-start installed.
    echo IdleKicker will run automatically after each login.
    echo Starting it now...
    start "" "%EXE%"
) else (
    echo.
    echo [FAILED] Could not create the scheduled task.
    echo Try running this file as Administrator.
)

echo.
pause
