@echo off
rem Starts NINA with the simulator-only profile and runs the test sequence.
tasklist /FI "IMAGENAME eq NINA.exe" | find /I "NINA.exe" >nul && (echo STOPPED: NINA is running > "%~dp0run-log.txt" & exit /b 1)
if not exist C:\NINAJS-test-images mkdir C:\NINAJS-test-images
copy /y "%~dp00a5c1b52-9f0e-4a57-8d3c-6e2f4b7c9d10.profile" "%LOCALAPPDATA%\NINA\Profiles\" > "%~dp0run-log.txt"
copy /y "%~dp0proof-sequence.json" C:\NINAJS-test-images\ >> "%~dp0run-log.txt"
start "" /D "%ProgramFiles%\N.I.N.A. - Nighttime Imaging 'N' Astronomy" "%ProgramFiles%\N.I.N.A. - Nighttime Imaging 'N' Astronomy\NINA.exe" -p 0a5c1b52-9f0e-4a57-8d3c-6e2f4b7c9d10 -s C:\NINAJS-test-images\proof-sequence.json -r
echo STARTED >> "%~dp0run-log.txt"
