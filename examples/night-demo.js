// One night, two targets. Every instruction set here is a function, and what is added inside ends with it.
// Change the targets, filters and times before using it.
const targets = [
  { name: "M31", ra: "00:42:44", dec: "+41:16:09", frames: 40, seconds: 120 },
  { name: "M42", ra: "05:35:17", dec: "-05:23:28", frames: 60, seconds: 60 },
];

// Runs when the script ends for any reason: finished, failed, or stopped. After Stop it may take up to 20 minutes.
nina.atEnd(async () => {
  await nina.parallel(
    async () => { await nina.WarmCamera({ Duration: 10 }); },
    async () => { await nina.ParkScope(); },
  );
}, { minutes: 20 });

await nina.UnparkScope();
await nina.CoolCamera({ Temperature: -10, Duration: 5 });

for (const t of targets) {
  await nina.target(t.name, t, async () => {
    if (!nina.when.AltitudeCondition({ Data: { Offset: 30 } })) return nina.log(t.name, "is too low, going on");

    await nina.Center();                       // uses the target's position
    await nina.StartGuiding();
    nina.atEnd(async () => { await nina.StopGuiding(); });

    // These two watch this target only
    nina.triggers.MeridianFlipTrigger();
    nina.triggers.DitherAfterExposures({ AfterExposures: 3 });

    // Ends when enough frames are taken, the target gets low, or dawn comes, whichever is first
    await nina.loopWhile([
      nina.conditions.LoopCondition({ Iterations: t.frames }),
      nina.conditions.AltitudeCondition({ Data: { Offset: 30 } }),
      nina.conditions.TimeCondition({ SelectedProvider: "NauticalDawn" }),
    ], async i => {
      await nina.TakeExposure({ ExposureTime: t.seconds, ImageType: "LIGHT" });
      nina.progress(i + 1, t.frames, t.name);
    });
  });
}
