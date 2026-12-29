// Three sets of short exposures, dithered between frames. Uses the equipment of the active profile.
const plan = [
  { name: "Luminance", seconds: 3, count: 3 },
  { name: "Red", seconds: 2, count: 2 },
  { name: "Blue", seconds: 2, count: 2 },
];
const total = plan.reduce((sum, p) => sum + p.count, 0);
let done = 0;

async function connect(device) {
  await nina.ConnectEquipment({ SelectedDevice: device });
}

async function shoot({ name, seconds }) {
  await nina.TakeExposure({ ExposureTime: seconds, ImageType: "LIGHT" });
  nina.progress(++done, total, name);
}

for (const device of ["Camera", "Mount", "Guider"]) await connect(device);
await nina.UnparkScope();
await nina.SetTracking({ TrackingMode: 0 });

nina.triggers.DitherAfterExposures({ AfterExposures: 1 });

for (const step of plan) {
  nina.log(`${step.name}: ${step.count} frames of ${step.seconds} s`);
  for (let i = 0; i < step.count; i++) await shoot(step);
}

await nina.WaitForTimeSpan({ Time: 5 });
nina.log("All frames done");
