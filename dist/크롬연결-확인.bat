@echo off
rem ---------------------------------------------------------------
rem  Chrome link checker launcher
rem ---------------------------------------------------------------
title YouTube Dopamine Guard - Chrome link check
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0check-chrome-link.ps1"
echo.
pause
