@echo off
cd /d "%~dp0"
"%~dp0ApplyEffects.exe" --restore
set "result=%errorlevel%"
pause
exit /b %result%
