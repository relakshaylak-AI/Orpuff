@echo off
setlocal DisableDelayedExpansion
if not exist "%~dp0Orpuff.exe" (
    echo Orpuff.exe is missing. Extract the complete portable ZIP to a new folder.
    exit /b 1
)
start "" /D "%~dp0." "%~dp0Orpuff.exe"
exit /b %errorlevel%
