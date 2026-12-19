@echo off
rem Retimed 8 Players - double-click to restore the original game files.
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0release\uninstall.ps1" %*
echo.
pause
