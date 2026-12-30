# Building and testing

## Build

You need the .NET 8 SDK or later, Node 20 or later and `zip`. It also builds on Linux and macOS.

```sh
./release.sh          # makes out/JavaScript.zip, the plugin alone, in the layout of NINA's plugin catalog
./package.sh          # makes out/ninajs.zip, for tests: with the neighbor plugin and install scripts
```

To install the test package, take out a `JavaScript` plugin folder first if there is one. Then unpack the zip on the imaging PC, close NINA and run `install.cmd`. It backs up NINA's settings folder first. `uninstall.cmd` takes the plugin out.

## Folders

| Folder | What is in it |
| --- | --- |
| `plugin` | The plugin. `ScriptRun.cs` runs a script, `prelude.js` is the script's side of it, `ScriptMonitor.cs` is what the panel shows, `Prompt*.cs` and `prompt.js` are the prompt |
| `editor` | The editor page, bundled into `plugin/editor` |
| `neighbor` | A tiny second plugin, to prove that other plugins' elements work |
| `test` | Tests with NINA's real sequencer and fake equipment. `test/rig` has what was used for runs in real NINA |
| `simulators`, `hook` | Simulated equipment, and a hook that lets a second NINA run with separate settings |
| `examples`, `package`, `docs` | Example scripts, install scripts, the reference and its sources |

## Tests

The engine and panel tests are one Windows program:

```sh
dotnet build test
Test.exe                                    # engine
set PANEL=C:\some\folder&& Test.exe         # panel; the folder needs test/rig/panel-test.js in it, pictures go there too
set ONLY=prompt                             # with PANEL, only the prompt
```

The altitude and coordinate tests need `NOVAS31lib.dll` and `SOFAlib.dll` from a NINA install, in `External\x64\NOVAS` and `External\x64\SOFA` beside `Test.exe`. On Linux the program runs under Wine.

The editor is tested in Chrome: `cd editor && node test.mjs ../examples/nina.d.ts /tmp/shots`
