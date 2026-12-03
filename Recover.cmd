@echo off
if not exist "%~dp0dist\FocusHost.exe" goto missing
start "" /wait "%~dp0dist\FocusHost.exe" --recover
echo Windows app enforcement stopped. Disable the extension to recover website access.
pause
exit /b
:missing
echo Windows helper has not been built. Disable the extension to recover website access.
pause
