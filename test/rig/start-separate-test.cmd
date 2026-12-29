@echo off
rem Starts a second, separate NINA for tests, with simulators only. Its data is in C:\NINAJS-test, so the user's NINA, profiles and plugins stay as they are.
rem Usage: start-separate-test blocks-test. Then copies its log here every 8 seconds for 20 minutes.
set ID=0a5c1b52-9f0e-4a57-8d3c-6e2f4b7c9d10
set T=C:\NINAJS-test
set L=%~dp0run-log.txt
echo starting %1 > "%L%"
call "%~dp0close-test-nina.cmd"
set P=%T%\data\Plugins\3.0.0
xcopy /e /i /y /q "%~dp0plugins\NinaJs" "%P%\NinaJs" >> "%L%" 2>&1
xcopy /e /i /y /q "%~dp0separate-test\plugin" "%P%\NinaJs" >> "%L%" 2>&1
xcopy /e /i /y /q "%~dp0simulators" "%P%\NinaJsSimulators" /exclude:%~dp0separate-test\not.txt >> "%L%" 2>&1
if not exist "%T%\data\Profiles" mkdir "%T%\data\Profiles"
if not exist "%T%\images" mkdir "%T%\images"
copy /y "%~dp0separate-test\%1.profile" "%T%\data\Profiles\%ID%.profile" >> "%L%" 2>&1
copy /y "%~dp0separate-test\NinaJsTestHook.dll" "%T%\" >> "%L%" 2>&1
setlocal
set DOTNET_STARTUP_HOOKS=%T%\NinaJsTestHook.dll
set NINAJS_TEST_DATA=%T%\data
start "" /D "%ProgramFiles%\N.I.N.A. - Nighttime Imaging 'N' Astronomy" "%ProgramFiles%\N.I.N.A. - Nighttime Imaging 'N' Astronomy\NINA.exe" -p %ID%
endlocal
echo STARTED %1 >> "%L%"
for /l %%i in (1,1,150) do (
  timeout /t 8 /nobreak >nul
  for %%f in ("%T%\data\Logs\*.log") do copy /y "%%f" "%~dp0separate-test\nina.log" >nul
)
