// Three filters, dithered, with a helper function
const filters = ["Ha", "OIII", "SII"];
const perFilter = 2;
nina.triggers.DitherAfterExposures({ AfterExposures: 1 });

let done = 0;
async function shoot(filter) {
  nina.log(`Exposing ${filter}`);
  await nina.TakeExposure({ ExposureTime: 3, ImageType: "LIGHT" });
  nina.progress(++done, filters.length * perFilter, filter);
}

for (const filter of filters) {
  for (let i = 0; i < perFilter; i++) {
    await shoot(filter);
  }
  await nina.NeighborNote({ Text: `${filter} finished`, Seconds: 1 });
}
nina.log("All done");
