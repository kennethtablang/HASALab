@echo off
rem HASA Student setup for lab PCs. Example: setup.cmd /quiet LABSECRET=ABCD-EFGH-... HUBIP=auto
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-HasaStudent.ps1" %*
exit /b %errorlevel%
