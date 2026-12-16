@echo off
rem Build PowerEyes and its MSI installer (per-user, no admin required).
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-msi.ps1" %*
if errorlevel 1 exit /b %errorlevel%
echo.
echo Installer: %~dp0dist\PowerEyes-Setup.msi
