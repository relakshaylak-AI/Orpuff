@echo off
setlocal DisableDelayedExpansion
if not exist "%~dp0Kiki.exe" (
    echo Kiki.exe is missing. Extract the complete portable ZIP to a new folder.
    exit /b 1
)
start "" /D "%~dp0." "%~dp0Kiki.exe"
exit /b %errorlevel%
