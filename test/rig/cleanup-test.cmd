@echo off
rem Removes the simulator profile and the test images, so NINA opens with the usual profile next time.
tasklist /FI "IMAGENAME eq NINA.exe" | find /I "NINA.exe" >nul && (echo STOPPED: NINA is running > "%~dp0cleanup-log.txt" & exit /b 1)
del /q "%LOCALAPPDATA%\NINA\Profiles\0a5c1b52-9f0e-4a57-8d3c-6e2f4b7c9d10.profile*"
rmdir /s /q C:\NINAJS-test-images
dir "%LOCALAPPDATA%\NINA\Profiles" > "%~dp0cleanup-log.txt"
echo DONE >> "%~dp0cleanup-log.txt"
