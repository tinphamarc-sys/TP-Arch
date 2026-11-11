@echo off
rem TP-Arch: test + build ban dang sua, mo MOT AutoCAD thu rieng (AutoCAD dang lam viec giu nguyen). Keo tha file .dwg vao day = doi file thu.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\thu-song-song.ps1" %* & echo. & pause & exit /b
