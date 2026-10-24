@echo off
rem TP-Arch: thu nhanh nhanh AI vua lam tren web: lay tu GitHub, build, cai vao AutoCAD. Vd: THU-NHANH.bat claude/ten-nhanh
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\thu-nhanh.ps1" %* & echo. & pause & exit /b
