@echo off
rem ---------------------------------------------------------------
rem  Chrome link uninstaller launcher
rem ---------------------------------------------------------------
title YouTube Dopamine Guard - Chrome link uninstall
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall-chrome-link.ps1"
echo.
pause
