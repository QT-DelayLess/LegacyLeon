@echo off
setlocal
chcp 65001 >nul

set "SCRIPT_DIR=%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%LegacyLeon-PORT.ps1" %*
set "EXITCODE=%ERRORLEVEL%"

if "%~1"=="" (
    echo.
    pause
)

exit /b %EXITCODE%
