@echo off
rem HASA Console setup for the teacher PC.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-HasaConsole.ps1" %*
exit /b %errorlevel%
