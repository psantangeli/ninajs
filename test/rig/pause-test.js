// Test of a pause with a snapshot, simulators only. Pause during an exposure, take a snapshot with another filter, then press Resume while it still runs.
for (const device of ["Camera", "Filter Wheel"]) await nina.ConnectEquipment({ SelectedDevice: device });
const filter = () => nina.filterWheel.SelectedFilter;
const names = [];
await nina.SwitchFilter({ Filter: "Ha" });
nina.log("CHECK the script's filter:", JSON.stringify(filter()));
for (let i = 1; i <= 12; i++) {
  await nina.TakeExposure({ ExposureTime: 5 });
  nina.progress(i, 12, "frame " + i);
  const last = await nina.lastImage();
  nina.log(`CHECK frame ${i}, filter now ${JSON.stringify(filter())}, last image ${JSON.stringify(last)}, script sees ${nina.images().length} images`);
}
nina.log("CHECK all done");
