@echo off
cd /d "%~dp0"
"%~dp0ApplyEffects.exe" --check
set "result=%errorlevel%"
pause
exit /b %result%
