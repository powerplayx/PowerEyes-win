@echo off
rem Build PowerEyes (delegates to Windows PowerShell with a one-time execution-policy bypass).
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
if errorlevel 1 exit /b %errorlevel%
echo.
echo Output: %~dp0dist\PowerEyes.exe
