@echo off
chcp 65001 >nul
title Uninstall IdleKicker Auto-Start

set "TASK=IdleKickerAutoStart"

echo Removing auto-start task...
schtasks /Delete /TN "%TASK%" /F

if %errorlevel% equ 0 (
    echo [OK] Auto-start removed.
) else (
    echo [INFO] Task not found - nothing to remove.
)

echo.
echo Stopping running IdleKicker processes...
taskkill /IM IdleKicker.exe /F >nul 2>&1
echo Done.

echo.
pause
