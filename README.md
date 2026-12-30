# JavaScript for N.I.N.A.

A plugin for [N.I.N.A.](https://nighttime-imaging.eu) that controls it with JavaScript (V8, through ClearScript) instead of the advanced sequencer's pages. Every sequencer instruction, trigger and condition, other plugins' too, is a JavaScript function.

```js
include("camera-tools");

await nina.target("M 42", { ra: "05:35:17.30", dec: "-05:23:28.0" }, async () => {
  nina.triggers.DitherAfterExposures({ AfterExposures: 3 });
  for (let i = 0; i < 20; i++)
    await nina.TakeExposure({ ExposureTime: 120, ImageType: "LIGHT" });
});
```

- A dockable panel runs a script and follows it line by line, with Pause, Step, Skip and Stop.
- An editor (Monaco) knows all elements of your NINA. "Copy from Framing" puts the framed target or mosaic into the script.
- A prompt under the log runs commands one by one, in a session of its own.
- Switches and filters can be given by name: `nina.SetSwitchValue({ Switch: "Flat Panel", Value: 0 })`.
- Combined instructions take the settings of their parts: `nina.AutoExposureFlat({ Filter: "Ha", Iterations: 20, MinExposure: 0.01, MaxExposure: 15 })` takes 20 flats.
- A trigger can run a function in place of its own action: `nina.triggers.DitherAfterExposures({ AfterExposures: 5 }, async () => { ... })`. For triggers and instructions of plugins that hold instructions, such as Powerups' WhenUnsafe, the function is those instructions. With several places, name them: `{ Instructions: async () => { ... }, ElseInstructions: async () => { ... } }`. Other triggers wait while a trigger's function runs. An error in it goes to the log, and the script goes on.
- `await nina.template("LRGB")` runs a template saved in the sequencer, or a sequence file by its full path. `nina.templates()` lists them.
- Live values: `nina.camera.Temperature`, `nina.mount.Altitude`, `nina.guider.RMSError.Total.Arcseconds`, `nina.weather.WindSpeed`. The devices are camera, mount, focuser, filterWheel, guider, rotator, dome, flatPanel, safetyMonitor, weather and switches, with NINA's own names for the values. Each is read anew when it is used, and NINA itself asks the devices every few seconds. Reading from a device that is not connected is an error, except for `Connected`. A value the device does not have is NaN.
- `nina.switchValue("Flat Panel")` gives the value of a switch, also of one that can only be read.
- `const image = await nina.lastImage()` waits until NINA has analysed and saved the last light frame or snapshot, and gives `HFR`, `Stars`, `Median`, `RMS`, `Path` and more. `nina.images()` gives all of them.
- The plugin's options are on NINA's Plugins page, under JavaScript. NINA keeps them with the active profile.
  - Folders for scripts that others `include`: one folder, or several with semicolons between them, as in PATH. The first one that has the file wins. `include` still looks beside the script first. The default is `Documents\N.I.N.A\JavaScript`.
  - Network access, off at first: `const answer = await fetch("https://example.com/status"); if (answer.ok) nina.log(await answer.json());` It works as in a browser. Not there: streaming, cookies, and any `signal` other than `AbortSignal.timeout(ms)`.
  - File access, off at first: `const fs = require("fs")` or `import fs from "fs"`, with Node's `...Sync` functions and `fs.promises`. A path that is not complete starts at the main script's folder. Deleting takes one file or one empty folder at a time. `require("path")` always works.
- `nina.savedTarget("M 42")`, `nina.savedTargets()` and `await nina.planetariumTarget()` give targets as `{ name, ra, dec, rotation }`.
- `nina.target`, `nina.block`, `nina.loopWhile`, `nina.parallel`, `nina.atEnd` and `include` are described in [the reference](docs/nina-javascript-reference.pdf).

![The prompt](docs/pictures/prompt.png)

## State

Version 0.11.1. Built against NINA 3.2.0.9001 (.NET 8). Tested with fake equipment outside NINA, and up to 0.6 in NINA 3.2 with simulators. Not tested: NINA 3.3, rotators.

## Build

Needs the .NET 8 SDK or later, Node 20 or later and `zip`. It also builds on Linux and macOS.

```sh
./package.sh          # makes out/ninajs.zip
```

To install, unpack the zip on the imaging PC, close NINA and run `install.cmd`. It backs up NINA's settings folder first. `uninstall.cmd` takes the plugin out.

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

## Third-party code

ClearScript and V8, Monaco Editor and acorn. Their licenses are with their packages; Monaco's and acorn's are also in the built plugin.
