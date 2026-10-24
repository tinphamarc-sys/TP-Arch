@echo off
rem TP-Arch: cai .NET SDK (neu thieu), test, build, cai vao AutoCAD. Chay lai moi khi Claude gui ban sua code.
rem Nhat ky: artifacts\setup-log.txt
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\dev-install.ps1" %*
echo.
pause
