// Autofocus test, simulators only. The test camera's stars blur as the focuser leaves best focus (10000 at the start).
for (const device of ["Camera", "Mount", "Focuser", "Guider"]) await nina.ConnectEquipment({ SelectedDevice: device });
await nina.UnparkScope();
await nina.SetTracking({ TrackingMode: 0 });
await nina.StartGuiding({});

nina.log("1. Autofocus from 250 steps out");
await nina.SimulatedSky({ BestFocus: 10000 });
await nina.MoveFocuserAbsolute({ Position: 10250 });
await nina.RunAutofocus();
await nina.CheckFocus({ Within: 25 });

nina.log("2. Autofocus under clouds must fail, and the script must be able to catch it");
await nina.SimulatedSky({ BestFocus: 10000, Clouds: true });
let failure = null;
try { await nina.RunAutofocus(); } catch (e) { failure = e; }
if (!failure) throw new Error("Autofocus under clouds did not fail");
nina.log("Caught: " + failure.message);
await nina.CheckFocus({ Within: 25 });

nina.log("3. Focus drifts with every frame, the trigger refocuses");
await nina.SimulatedSky({ BestFocus: 10000, DriftPerFrame: 30 });
nina.triggers.AutofocusAfterHFRIncreaseTrigger({ Amount: 15, SampleSize: 3 });
for (let i = 1; i <= 14; i++) {
  await nina.TakeExposure({ ExposureTime: 1, ImageType: "LIGHT" });
  nina.progress(i, 14, "Drifting frames");
}
await nina.CheckFocus({ Within: 250 });

nina.log("4. Autofocus as part of a meridian flip");
await nina.SimulatedSky({ BestFocus: 10300 });
await nina.SlewScopeToAltAz({ Coordinates: { AzDegrees: 179, AltDegrees: 60 } });
await nina.SetTracking({ TrackingMode: 0 });
nina.triggers.MeridianFlipTrigger({});
for (let i = 1; i <= 24; i++) {
  await nina.TakeExposure({ ExposureTime: 10, ImageType: "LIGHT" });
  nina.progress(i, 24, "Frames across the meridian");
}
await nina.CheckFocus({ Within: 25 });
nina.log("Autofocus test done");
