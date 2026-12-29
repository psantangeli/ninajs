// Proof: three exposures, a dither trigger, and an instruction that belongs to another plugin.
const all = nina.list();
nina.log(`NINA offers ${all.length} elements to this script`);

nina.triggers.DitherAfterExposures({ AfterExposures: 1 });

for (let i = 1; i <= 3; i++) {
  nina.log(`Exposure ${i} of 3`);
  await nina.TakeExposure({ ExposureTime: 2, ImageType: "LIGHT", Binning: { X: 1, Y: 1 } });
}

if (all.some(e => e.name === "NeighborNote")) {
  await nina.NeighborNote({ Text: "Hello from JavaScript", Seconds: 1 });
} else {
  nina.log("The test plugin with NeighborNote is not installed");
}

try {
  await nina.TakeExposure({ ExposureTimee: 2 });
} catch (e) {
  nina.log("Caught, as expected: " + e.message);
}
nina.log("Done");
