@echo off
rem Retimed 8 Players - double-click to build and install the mod (see README).
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0setup.ps1" %*
if errorlevel 1 (echo.& echo Installation failed - see the message above.)
echo.
pause
