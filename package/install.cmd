@echo off
rem Backs up NINA's settings folder, then copies the two proof plugins in. Writes what it did to install-log.txt here.
set LOG=%~dp0install-log.txt
set N=%LOCALAPPDATA%\NINA
set B=%LOCALAPPDATA%\NINA-backup-before-javascript
echo Started %DATE% %TIME% > "%LOG%"
tasklist /FI "IMAGENAME eq NINA.exe" | find /I "NINA.exe" >nul && (echo STOPPED: NINA is running >> "%LOG%" & exit /b 1)
if not exist "%N%\Plugins\3.0.0" (echo STOPPED: plugin folder not found >> "%LOG%" & exit /b 1)
if exist "%B%" (echo Backup already exists, kept as it is >> "%LOG%") else (
  robocopy "%N%" "%B%" /E /XD Logs Cache OfflineSkyMapCache FramingAssistantCache WebView2 /R:1 /W:1 /NFL /NDL /NP >> "%LOG%"
  if errorlevel 8 (echo STOPPED: backup failed >> "%LOG%" & exit /b 1)
)
xcopy "%~dp0plugins\*" "%N%\Plugins\3.0.0\" /E /I /Y >> "%LOG%" 2>&1 || (echo STOPPED: copy failed >> "%LOG%" & exit /b 1)
echo --- Plugins now installed >> "%LOG%"
dir /b "%N%\Plugins\3.0.0" >> "%LOG%"
echo --- NINA folder >> "%LOG%"
dir "%N%" >> "%LOG%"
certutil -hashfile "%N%\Plugins\3.0.0\NinaJs\NinaJs.dll" MD5 >> "%LOG%"
certutil -hashfile "%N%\Plugins\3.0.0\NinaJs\editor\editor.js" MD5 >> "%LOG%"
echo DONE >> "%LOG%"
