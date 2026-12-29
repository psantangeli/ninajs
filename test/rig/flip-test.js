// Meridian flip test, simulators only: point just east of the meridian, take pictures, let NINA flip the mount between them.
for (const device of ["Camera", "Mount", "Guider"]) await nina.ConnectEquipment({ SelectedDevice: device });
await nina.UnparkScope();
await nina.SetTracking({ TrackingMode: 0 });

// The sky moves about half a degree of azimuth a minute here, so this is some two minutes before the meridian.
await nina.SlewScopeToAltAz({ Coordinates: { AzDegrees: 178, AzMinutes: 50, AltDegrees: 60 } });
await nina.SetTracking({ TrackingMode: 0 });
await nina.StartGuiding({});

nina.triggers.MeridianFlipTrigger({});

const frames = 24;
for (let i = 1; i <= frames; i++) {
  nina.log(`Frame ${i} of ${frames}`);
  await nina.TakeExposure({ ExposureTime: 10, ImageType: "LIGHT" });
  nina.progress(i, frames, "Light frames");
}

// Plate solve once more, from the script, to show where the mount ended up.
await nina.SolveAndSync({});
await nina.StopGuiding({});
nina.log("Flip test done");
