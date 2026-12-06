@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build.ps1"
set "result=%errorlevel%"
if not "%result%"=="0" echo Build failed. Read the error above before retrying.
pause
exit /b %result%
