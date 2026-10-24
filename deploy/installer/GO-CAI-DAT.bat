@echo off
rem TP-Arch: go khoi AutoCAD cho nguoi dung hien tai.
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0cai-dat.ps1" -Uninstall
echo.
pause
