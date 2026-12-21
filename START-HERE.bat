@echo off
setlocal DisableDelayedExpansion
if not exist "%~dp0RadialWheel.exe" (
    echo RadialWheel.exe is missing. Extract the complete portable ZIP to a new folder.
    exit /b 1
)
start "" /D "%~dp0." "%~dp0RadialWheel.exe"
exit /b %errorlevel%
