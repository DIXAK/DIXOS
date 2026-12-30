@echo off
rem Maakt DIXOS-Setup.exe opnieuw uit de bestanden in de map werk
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0maak.ps1" %*
set F=%errorlevel%
if "%~1"=="" pause
exit /b %F%
