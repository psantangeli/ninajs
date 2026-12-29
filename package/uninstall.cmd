@echo off
rem Removes only the two proof plugins.
rmdir /s /q "%LOCALAPPDATA%\NINA\Plugins\3.0.0\NinaJs"
rmdir /s /q "%LOCALAPPDATA%\NINA\Plugins\3.0.0\NinaJsNeighbor"
rem The editor's browser cache. Unsaved drafts beside it are kept.
rmdir /s /q "%LOCALAPPDATA%\NINA\NinaJs\WebView2"
