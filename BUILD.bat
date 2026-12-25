@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "& .\build.ps1 *>&1 | Tee-Object build.log"
pause
