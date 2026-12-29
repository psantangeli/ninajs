// Shows include(): the exposures come from camera-tools.js, which is beside this file.
include("camera-tools");

try {
  include("not-there");
} catch (e) {
  nina.log("As expected: " + e.message);
}

await connectAll(["Camera", "Mount", "Guider"]);
nina.triggers.DitherAfterExposures({ AfterExposures: 1 });

for (const filter of ["Red", "Green"]) await shootSet(filter, 2);
nina.log(`Done, ${framesTaken} frames`);
