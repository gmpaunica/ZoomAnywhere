@echo off
setlocal
if exist "%~dp0artifacts\ZoomAnywhere-0.2.0-win-x64\ZoomAnywhere.exe" (
    start "" "%~dp0artifacts\ZoomAnywhere-0.2.0-win-x64\ZoomAnywhere.exe"
) else (
    echo Build the app first: powershell -ExecutionPolicy Bypass -File scripts\build.ps1
    pause
)
