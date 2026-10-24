@echo off
rem TP-Arch: cai vao AutoCAD 2021-2026 cho nguoi dung hien tai. Chay lai khi co ban moi.
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0cai-dat.ps1"
echo.
pause
