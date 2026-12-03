@echo off
if not exist "%~dp0Focus Desktop.exe" goto missing
start "" "%~dp0Focus Desktop.exe" --setup
exit /b
:missing
echo Run Build.cmd first, or extract the full prebuilt download.
pause
