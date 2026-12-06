@echo off
cd /d "%~dp0"
"%~dp0ApplyEffects.exe" --list
set "result=%errorlevel%"
pause
exit /b %result%
