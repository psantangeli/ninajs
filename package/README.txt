JavaScript for N.I.N.A.

To install:
1. Close NINA.
2. Put everything in this zip into this folder (make it if it is not there):
   %LOCALAPPDATA%\NINA\Plugins\3.0.0\JavaScript
   NinaJs.dll must be directly in that folder.
3. Start NINA, open the Imaging page and turn on the JavaScript panel.

It needs NINA 3.2 or later and nothing else. The editor uses the Microsoft Edge
WebView2 Runtime, which Windows 11 has. If the editor says that it is missing,
get it from Microsoft. Scripts run without it.

Scripts control your equipment. Try a new one with simulators first, and only
run scripts that you trust. nina-javascript-reference.pdf describes every
instruction, trigger and condition. The examples folder has some to start from.

License: Mozilla Public License 2.0, see LICENSE.txt.
Source code: https://github.com/psantangeli/ninajs
Licenses of the libraries inside: the licenses folder. The editor's icons are
Microsoft's Codicons, https://github.com/microsoft/vscode-codicons, CC BY 4.0.
