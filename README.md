# JavaScript for N.I.N.A.

Run your imaging night from a script. This plugin for [N.I.N.A.](https://nighttime-imaging.eu) lets you use JavaScript in place of the advanced sequencer. Every sequencer instruction, trigger and condition is a function, including those of your other plugins.

```js
await nina.target("M 42", { ra: "05:35:17.30", dec: "-05:23:28.0" }, async () => {
  nina.triggers.DitherAfterExposures({ AfterExposures: 3 });
  for (let i = 0; i < 20; i++)
    await nina.TakeExposure({ ExposureTime: 120, ImageType: "LIGHT" });
});
```

![A script running in the JavaScript panel, with the current line, the progress and the log](docs/pictures/panel.png)

**[Reference (PDF)](docs/nina-javascript-reference.pdf)** · [Examples](examples) · [Building from source](docs/building.md)

> [!WARNING]
> This is a beta. Scripts control your equipment, so try a new one with simulators first, and only run scripts that you trust.

## What it does

- **Follows your script.** The panel marks the line that is running and shows progress. You can pause, step, skip and stop.
- **Uses NINA's own instructions.** Exposures, dithers, autofocus and meridian flips are NINA's, with the settings you know from the sequencer.
- **Helps you write.** The built-in editor completes names and settings.
- **Copies targets from Framing.** One target or all panels of a mosaic go into the script.
- **Has a prompt.** Try a single command, such as `await nina.StartGuiding()`, without writing a script.
- **Reads your equipment.** Decide by camera temperature, guiding error, weather, or the HFR of the last image.
- **Cleans up.** What you give to `nina.atEnd` also runs after Stop or an error, for example to warm the camera and park the mount.
- **Works in the advanced sequencer too.** The JavaScript instruction runs a script as one step of a sequence.

![The editor offering the names of instructions](docs/pictures/javascript-editor.png)

## Install

You need NINA 3.2 or later. There is no .NET or other runtime to install.

1. Download `JavaScript.zip` from [Releases](https://github.com/psantangeli/ninajs/releases).
2. Close NINA.
3. Unpack the zip into a folder named `JavaScript` in `%LOCALAPPDATA%\NINA\Plugins\3.0.0`, so that `NinaJs.dll` is directly in `JavaScript`.
4. Start NINA, open the **Imaging** page and turn on the **JavaScript** panel with its button at the top.

To take it out, use NINA's Plugins page, or close NINA and delete that folder.

The editor uses the Microsoft Edge WebView2 Runtime. Windows 11 includes it. If the editor says that it is missing, [get it from Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/). Scripts also run without it, and you can write them in any other editor.

## Your first script

1. In the panel, choose **New**. Type `nina.` to see everything your NINA can do.
2. Connect simulators in NINA, and enter this:

   ```js
   for (let i = 1; i <= 3; i++) {
     await nina.TakeExposure({ ExposureTime: 2, ImageType: "SNAPSHOT" });
     nina.progress(i, 3, "Test frames");
   }
   nina.log("Done");
   ```

3. Press **F5** to save and start.

[night-demo.js](examples/night-demo.js) shows a whole night with two targets. Change its targets, filters and times before you use it.

## More you can do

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

## Good to know

- Triggers such as meridian flips and autofocus run only if the script adds them, with `nina.triggers`. They do not run while the script is paused.
- A script that was stopped starts again from the top. It does not continue where it was.
- Scripts reach the network and files only after you allow it in the options.

## State

Version 0.11.3, built against NINA 3.2.0.9001. The automatic tests use NINA's real sequencer with simulated equipment. Up to version 0.6 it was also tested in NINA 3.2 with simulators, including meridian flips and autofocus. It has not been tried in NINA 3.3, or with a rotator.

Bug reports are welcome under [Issues](https://github.com/psantangeli/ninajs/issues). Pull requests may not be accepted.

## License

[Mozilla Public License 2.0](LICENSE), the license of NINA itself. It covers every file here that does not carry a license of its own.

This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

This plugin is a separate project and not part of N.I.N.A. Most of the code was written with an AI assistant, Claude.

## Third-party code

ClearScript with V8, Monaco Editor with DOMPurify, marked and TypeScript, and acorn. `release.sh` puts their license texts into `licenses` in the zip.
