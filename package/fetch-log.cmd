@echo off
rem Copies NINA's newest log file here so it can be read from the Mac.
for /f "delims=" %%f in ('dir /b /o-d "%LOCALAPPDATA%\NINA\Logs\*.log"') do (copy /y "%LOCALAPPDATA%\NINA\Logs\%%f" "%~dp0nina-latest.log" >nul & goto :eof)
