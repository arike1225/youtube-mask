@echo off
rem ---------------------------------------------------------------
rem  Chrome link installer launcher
rem  (double-click this file - it runs the PowerShell script for you)
rem ---------------------------------------------------------------
title YouTube Dopamine Guard - Chrome link install
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-chrome-link.ps1"
echo.
pause
