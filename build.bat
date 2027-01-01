@echo off
rem Makes the DEVELOPMENT version of the game without opening the Unity editor. Double-click it, or run it in a terminal.
rem   Builds\Development\DontMess.exe               always the newest development build, always at this path
rem   Desktop\Don't Mess With Big Foot (dev).lnk    the shortcut to it, the same one every time
rem Close this project in the Unity editor first, and the development version of the game if it is open.
rem Takes about 2 minutes after small changes. The first time, and after many new models, it can take 10 or more.
rem Log: Logs\Build\Development.log
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Tools\build-dev.ps1"
set "RESULT=%errorlevel%"
pause
exit /b %RESULT%
