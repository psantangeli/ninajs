// Test of targets, conditions, cleanup and parallel, simulators only. Press Stop when it asks for it.
// The simulated mount stands at 51.0786 N, 0.2944 W. The target positions are worked out so that the sky does what is needed now.
const LAT = 51.07861, LON = -0.29444, rad = Math.PI / 180;
const sidereal = () => { const d = Date.now() / 86400000 + 2440587.5 - 2451545; return (((18.697374558 + 24.06570982441908 * d + LON / 15) % 24) + 24) % 24; };
const altitude = (hourAngle, dec) => Math.asin(Math.sin(LAT * rad) * Math.sin(dec * rad) + Math.cos(LAT * rad) * Math.cos(dec * rad) * Math.cos(hourAngle * 15 * rad)) / rad;
// From today's position to J2000, which targets are given in
const j2000 = (ra, dec) => { const years = Date.now() / 31557600000 - 30, a = ra * 15 * rad; return { ra: (ra - years * (3.075 + 1.336 * Math.sin(a) * Math.tan(dec * rad)) / 3600 + 24) % 24, dec: dec - years * 20.04 * Math.cos(a) / 3600 }; };
const seconds = since => Math.round((Date.now() - since) / 1000);

nina.atEnd(async () => {
  nina.log("CLEANUP script: parking");
  await nina.parallel(async () => { await nina.ParkScope(); }, async () => { await nina.WaitForTimeSpan({ Time: 5 }); });
  nina.log("CLEANUP script: done");
}, { minutes: 5 });

for (const device of ["Camera", "Mount", "Guider"]) await nina.ConnectEquipment({ SelectedDevice: device });
await nina.UnparkScope();
await nina.SetTracking({ TrackingMode: 0 });

// 1. A target in the west that sinks below its limit during an exposure
const dec = 30, limit = altitude(5, dec) - 0.15;
await nina.target("Sinking target", j2000((sidereal() - 5 + 24) % 24, dec), async () => {
  await nina.SlewScopeToRaDec();
  await nina.SetTracking({ TrackingMode: 0 });
  nina.log("CHECK above limit (true), above 89 (false), above horizon (true):", nina.when.AltitudeCondition({ Data: { Offset: limit } }), nina.when.AltitudeCondition({ Data: { Offset: 89 } }), nina.when.AboveHorizonCondition());
  const t = Date.now();
  await nina.loopWhile(nina.conditions.AltitudeCondition({ Data: { Offset: limit } }), async () => {
    nina.atEnd(async () => nina.log("CLEANUP pass"));
    await nina.TakeExposure({ ExposureTime: 180, ImageType: "LIGHT" });
    nina.log("WRONG: the exposure was not ended");
  });
  nina.log("CHECK loop ended early, seconds (below 120):", seconds(t));
});
nina.log("CHECK before or after nautical dawn:", nina.when.TimeCondition({ SelectedProvider: "NauticalDawn" }));

// 2. A target about to cross the meridian
await nina.target("Flip target", j2000((sidereal() + 3 / 60) % 24, -5), async () => {
  nina.atEnd(async () => { nina.log("CLEANUP flip target"); await nina.StopGuiding(); });
  await nina.SlewScopeToRaDec();
  await nina.SetTracking({ TrackingMode: 0 });
  await nina.Center();
  await nina.StartGuiding();
  nina.triggers.MeridianFlipTrigger();
  const passes = await nina.loopWhile([nina.conditions.LoopCondition({ Iterations: 20 }), nina.conditions.AltitudeCondition({ Data: { Offset: 20 } })], async i => {
    await nina.TakeExposure({ ExposureTime: 10, ImageType: "LIGHT" });
    nina.progress(i + 1, 20, "Flip target");
  });
  nina.log("CHECK passes (20):", passes);
});

// 3. Side by side, with one trigger for both, then Stop
await nina.target("Stop target", j2000((sidereal() - 1 + 24) % 24, 40), async () => {
  nina.atEnd(async () => { nina.log("CLEANUP stop target"); await nina.StopGuiding(); await nina.WaitForTimeSpan({ Time: 8 }); });
  await nina.SlewScopeToRaDec();
  await nina.StartGuiding();
  nina.triggers.DitherAfterExposures({ AfterExposures: 1 });
  await nina.parallel(
    async () => { for (let i = 0; i < 3; i++) await nina.TakeExposure({ ExposureTime: 3, ImageType: "LIGHT" }); },
    async () => { await nina.WaitForTimeSpan({ Time: 12 }); },
  );
  nina.log("NOW PRESS STOP");
  await nina.parallel(
    async () => { while (true) await nina.TakeExposure({ ExposureTime: 5, ImageType: "LIGHT" }); },
    async () => { await nina.WaitForTimeSpan({ Time: 900 }); },
  );
});
