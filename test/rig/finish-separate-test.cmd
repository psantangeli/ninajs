@echo off
rem Closes the separate test NINA, keeps its log and the list of its pictures here, and removes C:\NINAJS-test, which only the test used.
set L=%~dp0separate-test\finish-log.txt
call "%~dp0close-test-nina.cmd"
type "%~dp0close-log.txt" > "%L%"
for %%f in ("C:\NINAJS-test\data\Logs\*.log") do copy /y "%%f" "%~dp0separate-test\" >nul
dir /s /b C:\NINAJS-test\images >> "%L%" 2>&1
rmdir /s /q C:\NINAJS-test >> "%L%" 2>&1
if exist C:\NINAJS-test (echo STILL THERE >> "%L%") else echo REMOVED >> "%L%"
powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='NINA.exe'\" | Select ProcessId,CommandLine | Format-List" >> "%L%"
dir /b "%LOCALAPPDATA%\NINA\Plugins\3.0.0" "%LOCALAPPDATA%\NINA\Profiles" "%LOCALAPPDATA%\NINA\NinaJs" >> "%L%"
echo FINISHED >> "%L%"
