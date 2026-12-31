namespace NinaJs;

/// <summary>What NINA's Plugins page says about the plugin. NINA shows Short above the options and Long, in Markdown, below them.</summary>
static class Description {
    public const string Short = "Control NINA with JavaScript instead of the advanced sequencer. Write, run and follow scripts in their own panel, with every sequencer instruction, trigger and condition as a function, those of your other plugins too.";
    public const string Long = """
The [reference (PDF)](https://github.com/psantangeli/ninajs/blob/main/docs/nina-javascript-reference.pdf) describes every instruction, trigger and condition with its settings. It is also in the plugin's folder.

## Getting started

1. Open the **Imaging** page and turn on the **JavaScript** panel with its button at the top.
2. Choose **New** for a new script, or load a `.js` file. Type `nina.` to see everything your NINA can do.
3. Press **F5** to save and start.

This script takes 20 frames of M 42 and dithers after every third one:

```
await nina.target("M 42", { ra: "05:35:17.30", dec: "-05:23:28.0" }, async () => {
  nina.triggers.DitherAfterExposures({ AfterExposures: 3 });
  for (let i = 0; i < 20; i++)
    await nina.TakeExposure({ ExposureTime: 120, ImageType: "LIGHT" });
});
```

## What it does

- **Follows the script.** The panel marks the line that is running and shows progress. You can pause, step, skip and stop.
- **Helps you write.** The editor completes names and settings, and marks errors when the script is loaded.
- **Copies targets from Framing.** One target or all panels of a mosaic go into the script as plain data.
- **Has a prompt.** Try a single command under the log, such as `await nina.StartGuiding()`.
- **Reads your equipment.** For example `nina.camera.Temperature`, `nina.guider.RMSError.Total.Arcseconds`, or `(await nina.lastImage()).HFR`.
- **Uses names.** Filters and switches can be given by name instead of number.
- **Shares code.** `include("my-functions")` finds files beside the script and in the script folders above.
- **Works in the advanced sequencer too.** The **JavaScript** instruction runs a script as one step of a sequence.

## Good to know

- Meridian flips, autofocus and other triggers run only if the script adds them, with `nina.triggers`.
- **Pause** waits for the current instruction to finish, and **Resume** carries on from there. After **Stop** a script starts again from the top.
- During a pause the camera is free for snapshots, but no triggers run, not even a meridian flip. Resume puts the filter back, but does not undo other changes, such as where the mount points.
- Code given to `nina.atEnd` also runs after Stop or an error. Use it to warm the camera and park the mount.
- Network and file access are off until you turn them on in the options above. Even without them a script controls your equipment, so only run scripts that you trust.
""";
}
