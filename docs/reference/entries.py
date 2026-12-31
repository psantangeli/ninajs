# Content of the reference. (name, type, default, meaning). "int" means whole numbers only. Checked by check.py against NINA 3.2.0.9001.
INS, TRI, CON = "instruction", "trigger", "condition"
E = []
def add(kind, cat, name, text, params=(), needs="", notes=(), ex=""):
    E.append(dict(kind=kind, cat=cat, name=name, text=text, params=list(params), needs=needs, notes=list(notes), ex=ex.strip("\n")))
DEV = "One of `\"Camera\"`, `\"Filter Wheel\"`, `\"Focuser\"`, `\"Rotator\"`, `\"Mount\"`, `\"Guider\"`, `\"Switch\"`, `\"Flat Panel\"`, `\"Weather\"`, `\"Dome\"`, `\"Safety Monitor\"`."
COORD = ("Coordinates", "[[RaDec]]", "target's", "Where to point, J2000. Leave it out inside [[nina.target]].")
NOPOS = "Outside [[nina.target]] you must give `Coordinates`. Without them NINA uses RA 0, Dec 0."
DATAPOS = "Outside [[nina.target]], give `Data.Coordinates` too. Without them NINA uses RA 0, Dec 0."

# ---- Camera
c = "Camera and exposures"
add(INS, c, "TakeExposure", "Takes one exposure and saves it.", [
  ("ExposureTime", "number", "0", "Seconds."),
  ("ImageType", "text", '"LIGHT"', "`\"LIGHT\"`, `\"FLAT\"`, `\"DARK\"`, `\"BIAS\"` or `\"SNAPSHOT\"`. Dither and autofocus triggers count only `\"LIGHT\"`."),
  ("Gain", "int", "-1", "-1 uses the camera's default gain from the profile."),
  ("Offset", "int", "-1", "-1 uses the camera's default offset from the profile."),
  ("Binning", "[[Binning]]", "1 x 1", "`{ X: 2, Y: 2 }` for 2 x 2.")],
  "Camera, and an image folder that exists in NINA's options",
  ["It takes one frame. For more, use a loop or [[TakeManyExposures]].", "The filter is not a setting here. Call [[SwitchFilter]] first."],
  '''await nina.SwitchFilter({ Filter: "Ha" });
for (let i = 0; i < 20; i++) {
  await nina.TakeExposure({ ExposureTime: 300, Gain: 100, Binning: { X: 1, Y: 1 } });
}''')
add(INS, c, "TakeSubframeExposure", "Takes one exposure of only the middle of the sensor.", [
  ("ROI", "number", "1", "Part of the width and of the height to use, above 0 and up to 1. `0.5` is the middle half each way. Values outside that range become 1."),
  ("ExposureTime", "number", "0", "Seconds."),
  ("ImageType", "text", '"LIGHT"', "As in [[TakeExposure]]."),
  ("Gain", "int", "-1", "-1 uses the profile's default."), ("Offset", "int", "-1", "-1 uses the profile's default."),
  ("Binning", "[[Binning]]", "1 x 1", "`{ X: 2, Y: 2 }` for 2 x 2.")],
  "Camera, and an image folder that exists in NINA's options",
  ["If the camera cannot take subframes, you get a full frame and a warning in NINA's log."],
  'await nina.TakeSubframeExposure({ ROI: 0.5, ExposureTime: 10 });')
add(INS, c, "CoolCamera", "Turns the cooler on and waits for the temperature.", [
  ("Temperature", "number", "0", "Target in °C."),
  ("Duration", "number", "0", "Minutes to spread the cooling over. 0 sets the target at once.")],
  "Camera with temperature control", ["Fails if the camera cannot reach the temperature."],
  'await nina.CoolCamera({ Temperature: -10, Duration: 5 });')
add(INS, c, "WarmCamera", "Warms the camera up.", [
  ("Duration", "number", "0", "Minutes to spread the warming over.")], "Camera with temperature control", [],
  'await nina.WarmCamera({ Duration: 10 });')
add(INS, c, "DewHeater", "Turns the camera's dew heater on or off.", [("OnOff", "true / false", "false", "`true` is on.")],
  "Camera with a dew heater", [], 'await nina.DewHeater({ OnOff: true });')
add(INS, c, "SetReadoutMode", "Chooses the camera's readout mode for normal images.", [("Mode", "int", "0", "Position in the camera's list of modes, counting from 0.")],
  "Camera", [], 'await nina.SetReadoutMode({ Mode: 1 });')
add(INS, c, "SetUSBLimit", "Sets the camera's USB limit.", [("USBLimit", "int", "0", "Must be within the camera's own range.")],
  "Camera with a USB limit setting", [], 'await nina.SetUSBLimit({ USBLimit: 40 });')
GAIN = [("Gain", "int", "-1", "-1 uses the profile's default."), ("Offset", "int", "-1", "-1 uses the profile's default."), ("Binning", "[[Binning]]", "1 x 1", "`{ X: 2, Y: 2 }` for 2 x 2.")]
LOST = "If one frame fails, that is written to the log and the next frame follows. The script gets no error."
EXPOSE = [("ExposureTime", "number", "0", "Seconds."), ("ImageType", "text", '"LIGHT"', "As in [[TakeExposure]].")] + GAIN
add(INS, c, "TakeManyExposures", "Takes a number of exposures with the same settings and saves them.", [
  ("Iterations", "int", "1", "How many frames.")] + EXPOSE,
  "Camera, and an image folder that exists in NINA's options",
  ["The script's triggers, such as dither and autofocus, also run between these frames.", LOST, "To change something from frame to frame, use [[TakeExposure]] in a loop."],
  '''nina.triggers.DitherAfterExposures({ AfterExposures: 3 });
await nina.SwitchFilter({ Filter: "Ha" });
await nina.TakeManyExposures({ Iterations: 20, ExposureTime: 300, Gain: 100 });''')
add(INS, c, "SmartExposure", "Changes the filter, takes a number of exposures and dithers between them, in one call.", [
  ("Iterations", "int", "2", "How many frames."), ("Filter", "text", "none", "The filter's name, exactly as in the active profile. Without it the filter stays as it is.")] + EXPOSE + [
  ("AfterExposures", "int", "1", "Dithers after this many light frames. 0 turns it off.")],
  "Camera, and an image folder that exists in NINA's options. A filter wheel if you give a filter, and a guider to dither",
  ["It dithers after every frame unless you change `AfterExposures`. Without a guider, give 0, or each dither is logged as a failure.", LOST],
  '''for (const Filter of ["Ha", "OIII", "SII"])
  await nina.SmartExposure({ Filter, Iterations: 10, ExposureTime: 300, AfterExposures: 3 });''')

# ---- Filter wheel
add(INS, "Filter wheel", "SwitchFilter", "Moves the filter wheel.", [("Filter", "text", "none", "The filter's name, exactly as in the active profile.")],
  "Filter wheel", ["Without a filter the instruction is skipped.", "A name the profile does not have is an error."],
  'await nina.SwitchFilter({ Filter: "OIII" });')

# ---- Focuser
c = "Focuser"
add(INS, c, "RunAutofocus", "Runs an autofocus with the settings in NINA's options.", [], "Camera and focuser", ["Throws an error if the autofocus fails."],
  'await nina.RunAutofocus();')
add(INS, c, "MoveFocuserAbsolute", "Moves the focuser to a position.", [("Position", "int", "0", "Focuser steps.")], "Focuser", [],
  'await nina.MoveFocuserAbsolute({ Position: 10250 });')
add(INS, c, "MoveFocuserRelative", "Moves the focuser by a number of steps.", [("RelativePosition", "int", "0", "Steps to move. Negative moves inward.")], "Focuser", [],
  'await nina.MoveFocuserRelative({ RelativePosition: -50 });')
add(INS, c, "MoveFocuserByTemperature", "Moves the focuser to suit the temperature it reports.", [
  ("Slope", "number", "1", "Steps per °C."),
  ("Intercept", "number", "0", "Position at 0 °C. Used only when `Absolute` is `true`."),
  ("Absolute", "true / false", "true", "`true` moves to Slope x temperature + Intercept. `false` moves by Slope x the change since the last such move.")],
  "Focuser that reports a temperature", ["With `Absolute: false`, the first call only remembers the temperature and does not move."],
  'await nina.MoveFocuserByTemperature({ Slope: -12.5, Absolute: false });')

# ---- Mount
c = "Mount"
add(INS, c, "SlewScopeToRaDec", "Slews to a position in the sky, without plate solving.", [COORD], "Mount, unparked",
  [NOPOS, "Guiding is stopped for the slew and started again if it was running."],
  'await nina.SlewScopeToRaDec({\n  Coordinates: { RAHours: 5, RAMinutes: 35, RASeconds: 17, DecDegrees: -5, DecMinutes: 23, DecSeconds: 28 },\n});')
add(INS, c, "SlewScopeToAltAz", "Slews to an altitude and azimuth.", [("Coordinates", "[[AltAz]]", "0, 0", "Where to point, seen from the site in the profile.")], "Mount, unparked",
  ["Guiding is stopped for the slew and started again if it was running."],
  'await nina.SlewScopeToAltAz({ Coordinates: { AzDegrees: 90, AltDegrees: 60 } });')
add(INS, c, "SetTracking", "Sets the mount's tracking.", [("TrackingMode", "text", '"Sidereal"', "`\"Sidereal\"`, `\"Lunar\"`, `\"Solar\"`, `\"King\"`, `\"Custom\"` or `\"Stopped\"`.")],
  "Mount that offers that mode", [], 'await nina.SetTracking({ TrackingMode: "Sidereal" });')
add(INS, c, "ParkScope", "Stops guiding and parks the mount.", [], "Mount", [], 'await nina.ParkScope();')
add(INS, c, "UnparkScope", "Unparks the mount.", [], "Mount", [], 'await nina.UnparkScope();')
add(INS, c, "FindHome", "Stops guiding and sends the mount to its home position.", [], "Mount that can find home", ["Does not work while the mount is parked."], 'await nina.FindHome();')

# ---- Plate solving
c = "Centering and plate solving"
add(INS, c, "Center", "Slews to a position, plate solves and corrects until the target is centered.", [COORD], "Mount and camera",
  [NOPOS, "Guiding is stopped first and started again if it was running.", "Does not turn the camera. For that use [[CenterAndRotate]]."],
  'await nina.target("M31", { ra: "00:42:44", dec: "+41:16:09" }, async () => {\n  await nina.Center();\n});')
add(INS, c, "CenterAndRotate", "Centers like Center and also turns the rotator to an angle.", [COORD,
  ("PositionAngle", "number", "target's, or 0", "Sky position angle in degrees.")], "Mount, camera and rotator",
  [NOPOS, "Inside [[nina.target]] the angle is the target's `rotation`. A `PositionAngle` given here counts only together with `Coordinates`."],
  'await nina.target("M31", { ra: "00:42:44", dec: "+41:16:09", rotation: 35 }, async () => {\n  await nina.CenterAndRotate();\n});')
add(INS, c, "SolveAndSync", "Plate solves where the mount points now and syncs the mount to it.", [], "Mount and camera", ["Does not move the mount to a target."], 'await nina.SolveAndSync();')
add(INS, c, "SolveAndRotate", "Plate solves the current angle and turns the rotator to the wanted one.", [
  ("PositionAngle", "number", "target's, or 0", "Sky position angle in degrees.")], "Rotator and camera",
  ["Does not center the target.", "Inside [[nina.target]] the target's `rotation` is always used."],
  'await nina.SolveAndRotate({ PositionAngle: 35 });')
add(INS, "Rotator", "MoveRotatorMechanical", "Turns the rotator to a mechanical angle, without plate solving.", [("MechanicalPosition", "number", "0", "Degrees on the rotator itself.")], "Rotator", [],
  'await nina.MoveRotatorMechanical({ MechanicalPosition: 90 });')

# ---- Guider
c = "Guider"
add(INS, c, "StartGuiding", "Starts guiding.", [("ForceCalibration", "true / false", "false", "`true` calibrates again first, if the guider supports it.")], "Guider", [], 'await nina.StartGuiding();')
add(INS, c, "StopGuiding", "Stops guiding.", [], "Guider", [], 'await nina.StopGuiding();')
add(INS, c, "Dither", "Dithers once, with the dither settings in NINA's options.", [], "Guider", ["To dither every few frames use the trigger [[DitherAfterExposures]]."], 'await nina.Dither();')

# ---- Equipment
c = "Connecting equipment"
add(INS, c, "ConnectEquipment", "Connects one device, the one saved in the profile.", [("SelectedDevice", "text", '"Camera"', DEV)], "A device of that kind saved in the profile",
  ["Does nothing if it is already connected."], 'for (const d of ["Camera", "Mount", "Guider"]) await nina.ConnectEquipment({ SelectedDevice: d });')
add(INS, c, "ConnectAllEquipment", "Connects every device saved in the profile.", [], "", [], 'await nina.ConnectAllEquipment();')
add(INS, c, "DisconnectEquipment", "Disconnects one device.", [("SelectedDevice", "text", '"Camera"', DEV)], "", [], 'await nina.DisconnectEquipment({ SelectedDevice: "Focuser" });')
add(INS, c, "DisconnectAllEquipment", "Disconnects every device.", [], "", [], 'await nina.DisconnectAllEquipment();')
add(INS, c, "SwitchProfile", "Disconnects everything, changes to another profile and connects its devices.", [
  ("SelectedProfileId", "text", "first profile", "The profile's name, as NINA shows it. Capital letters do not matter. Its id works too."),
  ("Reconnect", "true / false", "true", "`false` leaves the new profile's devices disconnected.")], "",
  ["Skipped if that profile is already active.", "A name that is wrong, or that several profiles share, is an error."], 'await nina.SwitchProfile({ SelectedProfileId: "Travel" });')

# ---- Dome
c = "Dome"
for n, t, needs, no in [
  ("OpenDomeShutter", "Opens the dome shutter.", "Dome", []), ("CloseDomeShutter", "Closes the dome shutter.", "Dome", []),
  ("ParkDome", "Parks the dome.", "Dome", []), ("FindHomeDome", "Turns the dome to its home position.", "Dome that can find home", []),
  ("SynchronizeDome", "Turns the dome once to where the mount points.", "Dome and mount", []),
  ("EnableDomeSynchronization", "Makes the dome follow the mount from now on.", "Dome and mount", []),
  ("DisableDomeSynchronization", "Stops the dome from following the mount.", "Dome and mount", [])]:
    add(INS, c, n, t, [], needs, no, f"await nina.{n}();")
add(INS, c, "SlewDomeAzimuth", "Turns the dome to an azimuth.", [("AzimuthDegrees", "number", "0", "Degrees.")], "Dome that can be turned", [], 'await nina.SlewDomeAzimuth({ AzimuthDegrees: 180 });')

# ---- Flat panel
c = "Flat panel and flats"
add(INS, c, "OpenCover", "Opens the flat panel's cover.", [], "Flat panel with a cover", [], 'await nina.OpenCover();')
add(INS, c, "CloseCover", "Closes the flat panel's cover.", [], "Flat panel with a cover", [], 'await nina.CloseCover();')
add(INS, c, "ToggleLight", "Turns the flat panel's light on or off.", [("OnOff", "true / false", "false", "`true` is on.")], "Flat panel with a light", ["It does not toggle. `ToggleLight()` without a setting turns the light off."], 'await nina.ToggleLight({ OnOff: true });')
add(INS, c, "SetBrightness", "Sets the flat panel's brightness.", [("Brightness", "int", "0", "In the panel's own units.")], "Flat panel with a light", [], 'await nina.SetBrightness({ Brightness: 50 });')
HT = [("HistogramTargetPercentage", "number", "0.5", "Wanted histogram level, from 0 to 1. `0.5` is 50 %."), ("HistogramTolerancePercentage", "number", "0.1", "Allowed difference, from 0 to 1.")]
KP = ("KeepPanelClosed", "true / false", "false", "`true` leaves the cover closed afterwards.")
FRAMES = [("Iterations", "int", "1", "How many flats."), ("Filter", "text", "none", "The filter's name, exactly as in the active profile. Without it the filter stays as it is.")]
PANEL = "Closes the cover and turns the light on first. At the end it turns the light off and opens the cover. What the panel cannot do is left out."
SAVED = "With a flat panel, the brightness and time it found are also saved in the profile, for [[TrainedFlatExposure]]."
add(INS, c, "AutoExposureFlat", "Finds the exposure time for a good flat, then takes a set of flats with it.", FRAMES + [
  ("MinExposure", "number", "0", "Shortest time to try, in seconds."), ("MaxExposure", "number", "10", "Longest time to try, in seconds.")] + HT + [
  ("Brightness", "int", "50", "Brightness of the panel, in its own units.")] + GAIN + [KP],
  "Camera. A filter wheel if you give a filter. A flat panel is used if there is one",
  ["`ExposureTime` and `ImageType` cannot be set, because the instruction decides them.", "Fails if no time between `MinExposure` and `MaxExposure` gives the wanted level. The light is then turned off, but the cover stays closed.", PANEL, SAVED],
  '''for (const Filter of ["L", "Ha"])
  await nina.AutoExposureFlat({ Filter, Iterations: 20, MinExposure: 0.01, MaxExposure: 15 });''')
add(INS, c, "AutoBrightnessFlat", "Finds the panel brightness for a good flat, then takes a set of flats with it.", FRAMES + [
  ("ExposureTime", "number", "1", "Seconds. Stays the same for all of them."),
  ("MinBrightness", "int", "20", "Lowest brightness to try."), ("MaxBrightness", "int", "100", "Highest brightness to try.")] + HT + GAIN + [KP],
  "Camera and flat panel. A filter wheel if you give a filter",
  ["`Brightness` and `ImageType` cannot be set, because the instruction decides them.", "Fails if no brightness between `MinBrightness` and `MaxBrightness` gives the wanted level. The light is then turned off, but the cover stays closed.", PANEL, SAVED],
  'await nina.AutoBrightnessFlat({ Filter: "Ha", Iterations: 20, ExposureTime: 3, MaxBrightness: 200 });')
add(INS, c, "SkyFlat", "Takes a set of twilight flats and adjusts the exposure to the changing sky.", FRAMES + [
  ("MinExposure", "number", "0", "Shortest time allowed, in seconds."), ("MaxExposure", "number", "10", "Longest time allowed, in seconds.")] + HT + GAIN + [
  ("ShouldDither", "true / false", "false", "`true` moves the mount a little between frames."),
  ("DitherPixels", "number", "from profile", "How far to move, in pixels."), ("DitherSettleTime", "number", "from profile", "Seconds to wait after moving.")],
  "Camera. A filter wheel if you give a filter. For dithering, also an unparked mount that can pulse guide",
  ["`ExposureTime` and `ImageType` cannot be set, because the instruction decides them.", "Fails if the sky is too bright or too dark for the allowed times."],
  'await nina.SkyFlat({ Filter: "L", Iterations: 15, MaxExposure: 15, ShouldDither: true });')
TR = "NINA looks up the training by filter, gain, offset and binning, so give the same ones as when it was trained. It fails if there is none."
add(INS, c, "TrainedFlatExposure", "Takes a set of flats with the brightness and time trained in NINA.", FRAMES + GAIN + [KP], "Camera, flat panel and a trained exposure. A filter wheel if you give a filter",
  [TR, "`ExposureTime`, `Brightness` and `ImageType` cannot be set.", PANEL], 'await nina.TrainedFlatExposure({ Filter: "Ha", Iterations: 20, Gain: 100 });')
add(INS, c, "TrainedDarkFlatExposure", "Takes a set of darks with the time trained for a flat.", [
  ("Iterations", "int", "1", "How many darks."), ("Filter", "text", "none", "The filter whose training is used. The filter wheel does not move.")] + GAIN + [KP], "Camera, flat panel and a trained exposure",
  [TR, "`ExposureTime`, `Brightness` and `ImageType` cannot be set.", "The panel's cover is closed and its light is off."], 'await nina.TrainedDarkFlatExposure({ Filter: "Ha", Iterations: 20, Gain: 100 });')

# ---- Switch, safety
add(INS, "Switches and safety", "SetSwitchValue", "Sets one of the switch hub's outputs.", [
  ("Switch", "text", "none", "The switch's name, as NINA shows it. Capital letters do not matter."),
  ("SwitchIndex", "int", "0", "Instead of `Switch`: the position in the hub's list of writable switches, counting from 0."),
  ("Value", "number", "0", "Must be within the switch's range. An on/off switch usually takes 1 and 0.")],
  "Switch", ["Give either `Switch` or `SwitchIndex`, not both.", "The name is looked up when the instruction runs, so the hub must be connected by then. A wrong name is an error that lists the right ones.",
  "If several switches share a name, choose one with `SwitchIndex`."], 'await nina.SetSwitchValue({ Switch: "Flat Panel", Value: 10.25 });')
add(INS, "Switches and safety", "WaitUntilSafe", "Waits until the safety monitor reports safe.", [], "Safety monitor", [], 'await nina.WaitUntilSafe();')

# ---- Waiting
c = "Waiting"
add(INS, c, "WaitForTimeSpan", "Waits for a number of seconds.", [("Time", "number", "1", "Seconds.")], "", [], 'await nina.WaitForTimeSpan({ Time: 30 });')
TIME = [("SelectedProvider", "[[TimeName]]", '"Time"', "What the time is taken from, such as `\"NauticalDusk\"`. `\"Time\"` is the clock time given by `Hours`, `Minutes` and `Seconds`."),
  ("MinutesOffset", "int", "0", "Minutes added to the event. Negative is earlier. Has no effect with `\"Time\"`."),
  ("Hours", "int", "0", "Clock hour, 0 to 23, in the PC's local time."), ("Minutes", "int", "0", "Clock minute."), ("Seconds", "int", "0", "Clock second.")]
ROLL = "A clock time belongs to the night that runs from sunrise to sunrise. At 22:00, `Hours: 4` is tomorrow morning. A time already past in that night counts as reached."
add(INS, c, "WaitForTime", "Waits until a clock time or an event such as dusk.", TIME, "", [ROLL],
  'await nina.WaitForTime({ SelectedProvider: "Dusk", MinutesOffset: -15 });\nawait nina.WaitForTime({ Hours: 23, Minutes: 30 });')
add(INS, c, "WaitForAltitude", "Waits until the target is above or below an altitude.", [
  ("Data", "[[AltitudeData]]", "30°", "`Offset` is the altitude in degrees."), ("AboveOrBelow", "text", '">"', "`\">\"` waits until it is at or above, `\"<\"` until it is at or below.")], "",
  [DATAPOS, "Fails if the target never reaches that altitude at your site.", "`Data.Comparator` has no effect here. Use `AboveOrBelow`."],
  'await nina.WaitForAltitude({ AboveOrBelow: ">", Data: { Offset: 35 } });')
add(INS, c, "WaitUntilAboveHorizon", "Waits until the target is above the horizon, or above the custom horizon in the profile.", [
  ("Data", "[[AltitudeData]]", "0°", "`Offset` is how many degrees above the horizon it must be.")], "",
  [DATAPOS, "`Data.Comparator` has no effect here."], 'await nina.WaitUntilAboveHorizon({ Data: { Offset: 5 } });')
LIMB = "`Offset: 0` means %s, which includes the disk's size and refraction."
add(INS, c, "WaitForSunAltitude", "Waits as long as the comparison is true.", [
  ("Data", "[[AltitudeData]]", '"GREATER_THAN", 0°', "`Offset` is the altitude in degrees and `Comparator` the comparison.")], "",
  ["Read it as \"wait while the Sun is above this\", not \"wait until\".", LIMB % "sunrise or sunset"],
  '// Goes on once the Sun is below -12 degrees\nawait nina.WaitForSunAltitude({ Data: { Comparator: "GREATER_THAN", Offset: -12 } });')
add(INS, c, "WaitForMoonAltitude", "Waits as long as the comparison is true.", [
  ("Data", "[[AltitudeData]]", '"GREATER_THAN", 0°', "`Offset` is the altitude in degrees and `Comparator` the comparison.")], "",
  ["Read it as \"wait while the Moon is above this\", not \"wait until\".", LIMB % "moonrise or moonset"],
  '// Goes on once the Moon has set\nawait nina.WaitForMoonAltitude({ Data: { Comparator: "GREATER_THAN", Offset: 0 } });')

# ---- Utility
c = "Utility"
add(INS, c, "MessageBox", "Shows a message and waits for a click.", [("Text", "text", "empty", "The message.")], "", ["Cancel in the message stops the whole script."], 'await nina.MessageBox({ Text: "Put the cap on for darks" });')
add(INS, c, "ExternalScript", "Runs a program or batch file and waits for it to end.", [("Script", "text", "empty", "Full path, then any arguments. Put quotes around a path with spaces.")], "",
  ["Fails if the file does not exist or ends with an exit code other than 0.", "In JavaScript text, write each `\\` twice, or use `/`."],
  "await nina.ExternalScript({ Script: '\"C:\\\\Astro Tools\\\\notify.cmd\" done' });")
add(INS, c, "Annotation", "A note. Does nothing.", [("Text", "text", "empty", "The note.")], "", ["In a script, a comment or [[nina.log]] does more."], 'await nina.Annotation({ Text: "Second half of the night" });')
add(INS, c, "SaveSequence", "Saves the NINA sequence that the script runs in.", [("FilePath", "text", "empty", "Full path of the file to write.")], "", ["Saves the sequence, not the script."],
  'await nina.SaveSequence({ FilePath: "D:/Astro/tonight.json" });')

# ---- Triggers
c = "Autofocus triggers"
AF = "Waits if a meridian flip is too close to finish the autofocus first."
add(TRI, c, "AutofocusAfterExposures", "Autofocuses after a number of light frames.", [("AfterExposures", "int", "5", "Light frames since the last autofocus. Must be 1 or more.")], "Camera and focuser", [AF],
  'nina.triggers.AutofocusAfterExposures({ AfterExposures: 10 });')
add(TRI, c, "AutofocusAfterTimeTrigger", "Autofocuses when some time has passed.", [("Amount", "number", "30", "Minutes since the last autofocus, or since the trigger was added.")], "Camera and focuser", [AF],
  'nina.triggers.AutofocusAfterTimeTrigger({ Amount: 60 });')
add(TRI, c, "AutofocusAfterTemperatureChangeTrigger", "Autofocuses when the focuser's temperature has changed.", [("Amount", "number", "5", "Change in °C, up or down, since the last autofocus, or since the trigger was added.")], "Camera, and a focuser that reports a temperature", [AF],
  'nina.triggers.AutofocusAfterTemperatureChangeTrigger({ Amount: 1.5 });')
add(TRI, c, "AutofocusAfterHFRIncreaseTrigger", "Autofocuses when the stars get larger.", [
  ("Amount", "number", "5", "Increase of the HFR trend in percent, compared with the best frame since the last autofocus."),
  ("SampleSize", "int", "10", "How many recent frames the trend is made from. At least 3. Smaller values are ignored.")], "Camera and focuser",
  [AF, "Compares only frames taken with the same filter, and needs at least 3 of them."], 'nina.triggers.AutofocusAfterHFRIncreaseTrigger({ Amount: 10, SampleSize: 6 });')
add(TRI, c, "AutofocusAfterFilterChange", "Autofocuses before the first light frame with another filter.", [], "Camera, focuser and filter wheel", [AF], 'nina.triggers.AutofocusAfterFilterChange();')
c = "Guiding triggers"
add(TRI, c, "DitherAfterExposures", "Dithers after a number of light frames.", [("AfterExposures", "int", "1", "Light frames between dithers. 0 turns it off.")], "Guider", ["Waits if a meridian flip is too close."],
  'nina.triggers.DitherAfterExposures({ AfterExposures: 3 });')
add(TRI, c, "RestoreGuiding", "Makes sure guiding runs before each light frame.", [], "Guider", [], 'nina.triggers.RestoreGuiding();')
c = "Mount and dome triggers"
add(TRI, c, "MeridianFlipTrigger", "Flips the mount at the meridian when it is time.", [], "Mount. Camera and focuser too, if the flip should recenter and refocus",
  ["The timing, recentering and autofocus are set in NINA's meridian flip options, not here.", "Use it inside [[nina.target]], so that it recenters on the target. Otherwise it uses where the mount points."],
  'nina.triggers.MeridianFlipTrigger();')
add(TRI, c, "CenterAfterDriftTrigger", "Plate solves light frames in the background and centers again when the target has drifted.", [
  ("DistanceArcMinutes", "number", "10", "Allowed drift in arcminutes. Must be above 0."), ("AfterExposures", "int", "1", "Check every so many light frames."),
  ("Coordinates", "[[RaDec]]", "target's", "Leave it out to use the target's position.")], "Mount and camera",
  ["Works only inside [[nina.target]]."], 'nina.triggers.CenterAfterDriftTrigger({ DistanceArcMinutes: 2, AfterExposures: 5 });')
add(TRI, c, "SynchronizeDomeTrigger", "Turns the dome between instructions when it is out of line with the mount.", [], "Dome that can be turned, and mount", ["Does not work while the dome already follows the mount."], 'nina.triggers.SynchronizeDomeTrigger();')
c = "Connection triggers"
add(TRI, c, "ReconnectTrigger", "Connects a device again when it has dropped out.", [("SelectedDevice", "text", '"Camera"', DEV)], "", [], 'nina.triggers.ReconnectTrigger({ SelectedDevice: "Guider" });')
add(TRI, c, "ReconnectOnDownloadFailure", "Connects the camera again after a failed download, and restores cooling and dew heater.", [], "", [], 'nina.triggers.ReconnectOnDownloadFailure();')

# ---- Conditions
c = "Counting and time"
add(CON, c, "LoopCondition", "Holds for a number of passes.", [("Iterations", "int", "2", "How many passes.")], "", ["Only for [[nina.loopWhile]], not for [[nina.when]]."],
  'await nina.loopWhile(nina.conditions.LoopCondition({ Iterations: 20 }), async pass => {\n  await nina.TakeExposure({ ExposureTime: 60 });\n});')
DUR = "The loop also ends before an exposure that would not finish in time."
add(CON, c, "TimeCondition", "Holds until a clock time or an event such as dawn.", TIME, "", [ROLL, DUR],
  'await nina.loopWhile(nina.conditions.TimeCondition({ SelectedProvider: "NauticalDawn", MinutesOffset: -10 }), async () => {\n  await nina.TakeExposure({ ExposureTime: 120 });\n});')
add(CON, c, "TimeSpanCondition", "Holds for a length of time, counted from the start of the loop.", [("Hours", "int", "0", ""), ("Minutes", "int", "1", "0 if you give `Hours` or `Seconds` only."), ("Seconds", "int", "0", "")], "",
  [DUR, "Only for [[nina.loopWhile]], not for [[nina.when]]."], 'await nina.loopWhile(nina.conditions.TimeSpanCondition({ Hours: 1, Minutes: 30 }), async () => {\n  await nina.TakeExposure({ ExposureTime: 120 });\n});')
c = "Altitude, Moon and Sun"
add(CON, c, "AltitudeCondition", "Holds while the target is rising, or is at or above an altitude.", [("Data", "[[AltitudeData]]", "30°", "`Offset` is the lowest altitude in degrees.")], "",
  ["A target that is still low but rising counts as fine. To wait for it, use [[WaitForAltitude]].", DATAPOS, "`Data.Comparator` has no effect here."],
  'await nina.loopWhile(nina.conditions.AltitudeCondition({ Data: { Offset: 30 } }), async () => {\n  await nina.TakeExposure({ ExposureTime: 120 });\n});')
add(CON, c, "AboveHorizonCondition", "Holds while the target is above the horizon, or above the custom horizon in the profile.", [("Data", "[[AltitudeData]]", "0°", "`Offset` is how many degrees above the horizon it must stay.")], "",
  [DATAPOS, "`Data.Comparator` has no effect here."], 'if (nina.when.AboveHorizonCondition({ Data: { Offset: 5 } })) await nina.Center();')
ENDS = "The comparison says when the loop **ends**, so the condition holds while the comparison is false. This also turns [[nina.when]] around."
add(CON, c, "SunAltitudeCondition", "Holds until the Sun's altitude meets the comparison.", [("Data", "[[AltitudeData]]", '"GREATER_THAN", 0°', "`Offset` is the altitude in degrees and `Comparator` the comparison that ends the loop.")], "",
  [ENDS, LIMB % "sunrise or sunset"], '// Until the Sun is above -12 degrees\nawait nina.loopWhile(\n  nina.conditions.SunAltitudeCondition({ Data: { Comparator: "GREATER_THAN", Offset: -12 } }),\n  async () => { await nina.TakeExposure({ ExposureTime: 60 }); },\n);')
add(CON, c, "MoonAltitudeCondition", "Holds until the Moon's altitude meets the comparison.", [("Data", "[[AltitudeData]]", '"GREATER_THAN", 0°', "`Offset` is the altitude in degrees and `Comparator` the comparison that ends the loop.")], "",
  [ENDS, LIMB % "moonrise or moonset"], '// Until the Moon rises\nawait nina.loopWhile(\n  nina.conditions.MoonAltitudeCondition({ Data: { Comparator: "GREATER_THAN", Offset: 0 } }),\n  async () => { await nina.TakeExposure({ ExposureTime: 60 }); },\n);')
add(CON, c, "MoonIlluminationCondition", "Holds until the Moon's illumination meets the comparison.", [
  ("UserMoonIllumination", "number", "0", "Percent, 0 to 100."), ("Comparator", "[[Comparison]]", '"GREATER_THAN"', "The comparison that ends the loop.")], "", [ENDS],
  '// true while the Moon is at most 40 % lit\nif (nina.when.MoonIlluminationCondition({ Comparator: "GREATER_THAN", UserMoonIllumination: 40 })) {\n  await nina.SwitchFilter({ Filter: "Luminance" });\n}')
c = "Safety"
add(CON, c, "SafetyMonitorCondition", "Holds while the safety monitor reports safe.", [], "Safety monitor", ["A monitor that is not connected counts as unsafe."],
  'await nina.loopWhile(nina.conditions.SafetyMonitorCondition(), async () => {\n  await nina.TakeExposure({ ExposureTime: 120 });\n});')
add(CON, c, "LoopWhileUnsafe", "Holds while the safety monitor reports unsafe.", [], "Safety monitor", ["A monitor that is not connected counts as unsafe."],
  'if (nina.when.LoopWhileUnsafe()) await nina.CloseDomeShutter();')

CONTAINERS = [("DeepSkyObjectContainer", "nina.target"), ("SequentialContainer", "nina.block"), ("ParallelContainer", "nina.parallel"),
  ("SequenceRootContainer", None), ("StartAreaContainer", None), ("TargetAreaContainer", None), ("EndAreaContainer", None)]

# ---- The plugin's own functions: name, signature, text, params, notes, example
F = [
("nina.target", "await nina.target(name, { ra, dec, rotation }, async () => { ... })", "Runs the function with a target. Centering, meridian flips, altitude conditions and image file names all use it.", [
  ("name", "text", "", "The target's name, also used in file names."), ("ra", "text or number", "", "Right ascension, J2000, in **hours**: `\"00:42:44\"`, `\"0h 42m 44s\"` or `0.712`."),
  ("dec", "text or number", "", "Declination, J2000, in degrees: `\"+41:16:09\"` or `41.269`."), ("rotation", "number", "0", "Sky position angle in degrees.")],
  ["Returns what the function returns.", "Triggers and [[nina.atEnd]] inside end with the target.", "Coordinates written in an instruction win over the target's."],
  'await nina.target("M31", { ra: "00:42:44", dec: "+41:16:09" }, async () => {\n  nina.triggers.MeridianFlipTrigger();\n  await nina.Center();\n  await nina.TakeExposure({ ExposureTime: 120 });\n});'),
("nina.loopWhile", "await nina.loopWhile(conditions, async pass => { ... })", "Repeats the function while every condition holds. Returns how many passes were completed.", [
  ("conditions", "condition or array", "", "One or more of [[nina.conditions]]."), ("pass", "number", "", "Passed to your function: 0, 1, 2 and so on.")],
  ["Conditions are asked before each pass and before each instruction in it.", "Those that watch time, altitude, Sun, Moon or safety also end a running exposure.", "When a condition ends the loop, the script goes on after it. That is not an error.", "For a plain JavaScript test, use `while (...)`."],
  'const done = await nina.loopWhile([\n  nina.conditions.LoopCondition({ Iterations: 40 }),\n  nina.conditions.AltitudeCondition({ Data: { Offset: 30 } }),\n], async pass => {\n  await nina.TakeExposure({ ExposureTime: 120 });\n  nina.progress(pass + 1, 40, "Light frames");\n});\nnina.log(`${done} frames`);'),
("nina.block", "await nina.block(async () => { ... })", "Runs the function as an instruction set of its own. Use it to limit how long triggers last.", [], ["Returns what the function returns.", "Triggers and [[nina.atEnd]] inside end with the block."],
  'await nina.block(async () => {\n  nina.triggers.DitherAfterExposures({ AfterExposures: 2 });\n  for (let i = 0; i < 10; i++) await nina.TakeExposure({ ExposureTime: 60 });\n});'),
("nina.parallel", "await nina.parallel(async () => { ... }, async () => { ... })", "Runs the functions side by side and waits for all of them.", [], ["Returns an array of their results.", "If one fails, the others still finish, and then you get the error."],
  'await nina.parallel(\n  async () => { await nina.CoolCamera({ Temperature: -10, Duration: 5 }); },\n  async () => { await nina.UnparkScope(); },\n);'),
("nina.atEnd", "nina.atEnd(async () => { ... }, { minutes })", "Runs the function when the current block or the script ends for any reason: finished, failed or stopped.", [
  ("minutes", "number", "30", "How long it may take after Stop.")], ["No `await`: it only registers the function.", "The last one added runs first.", "Triggers and conditions do not run during cleanup.", "Pressing Stop now skips the cleanup."],
  'nina.atEnd(async () => {\n  await nina.WarmCamera({ Duration: 10 });\n  await nina.ParkScope();\n}, { minutes: 20 });'),
("nina.triggers", "nina.triggers.Name({ settings }, async () => { ... })", "Adds a trigger. NINA checks it before and after each instruction until the block it was added in ends.", [("settings", "object", "", "The trigger's parameters."), ("function", "function", "", "Optional. Runs in place of what the trigger does.")],
  ["No `await`.", "Returns an object with `remove()`, which takes the trigger away early.", "If a trigger or its function fails, that is written to the log and the script goes on.", "While a trigger's function runs, other triggers wait.",
   "Autofocus triggers count from the last autofocus, so a function given to one should call [[RunAutofocus]].",
   "Some triggers of plugins hold instructions of their own, such as When Unsafe of Sequencer Powerups. There the function is those instructions. If there are several places, name them: `{ Instructions: async () => { ... }, ElseInstructions: async () => { ... } }`.",
   "The interrupt triggers of Sequencer Powerups act only between instructions in a script. To end a running exposure, use [[nina.loopWhile]] with [[SafetyMonitorCondition]].", "See the [[#triggers|list of triggers]]."],
  'const dither = nina.triggers.DitherAfterExposures({ AfterExposures: 3 });\nawait nina.TakeExposure({ ExposureTime: 60 });\ndither.remove();\n\n// The same timing, with something else to do\nnina.triggers.DitherAfterExposures({ AfterExposures: 20 }, async () => {\n  await nina.Center();\n});'),
("nina.conditions", "nina.conditions.Name({ settings })", "Makes a condition for [[nina.loopWhile]]. It does nothing by itself.", [], ["See the [[#conditions|list of conditions]]."],
  'const highEnough = nina.conditions.AltitudeCondition({ Data: { Offset: 30 } });\nawait nina.loopWhile(highEnough, async () => { await nina.TakeExposure({ ExposureTime: 60 }); });'),
("nina.when", "nina.when.Name({ settings })", "Asks a condition once, now, and gives `true` or `false`.", [], ["No `await`.", "Works with every condition except [[LoopCondition]] and [[TimeSpanCondition]]."],
  'if (!nina.when.AltitudeCondition({ Data: { Offset: 30 } })) nina.log("The target is too low");'),
("include", 'include("name")', "Runs another script file here. Its top-level functions, constants and classes can then be used.", [("name", "text", "", "File name. `.js` may be left out.")],
  ["Looks in the including file's folder, then the main script's folder, then the folders in [[#options|the plugin's options]].", "Each file runs only once per run.", "An included file cannot use `await` outside an async function."],
  'include("camera-tools");'),
("nina.template", 'await nina.template("name")', "Runs a template saved on NINA's sequencer page, or a whole sequence file, as one instruction.", [("name", "text", "", "The template's name, or the full path of a sequence file. Capital letters do not matter.")],
  ["If two folders have a template with that name, put the folder in front: `\"Galaxies/LRGB\"`.", "Inside [[nina.target]], a template whose target is empty gets that target.", "A sequence file runs its start, target and end areas one after the other, under its own triggers.", "Fails if the template uses elements that this NINA does not have."],
  'await nina.target("M31", { ra: "00:42:44", dec: "+41:16:09" }, async () => {\n  await nina.template("LRGB");\n});\nawait nina.template("D:/Astro/tonight.json");'),
("nina.templates", "nina.templates()", "Gives the names of the saved templates as an array.", [], ["No `await`.", "NINA's own examples are included."], 'nina.log(nina.templates());'),
("nina.savedTarget", 'nina.savedTarget("name")', "Gives a target from the target list of NINA's sequencer page, as `{ name, ra, dec, rotation }`.", [("name", "text", "", "The target's name. Capital letters do not matter.")],
  ["No `await`.", "The result can be used in [[nina.target]] as it is.", "A name that is not there is an error that lists the names."],
  'const t = nina.savedTarget("NGC 7000");\nawait nina.target(t.name, t, async () => {\n  await nina.Center();\n});'),
("nina.savedTargets", "nina.savedTargets()", "Gives all saved targets as an array.", [], ["No `await`.", "Each one is like the result of [[nina.savedTarget]]."],
  'for (const t of nina.savedTargets()) nina.log(t.name, t.ra, t.dec);'),
("nina.planetariumTarget", "await nina.planetariumTarget()", "Gives what is selected now in the planetarium program that NINA's options name, such as Stellarium.", [], ["The result is like that of [[nina.savedTarget]].", "Fails if nothing is selected there or the program does not answer."],
  'const t = await nina.planetariumTarget();\nawait nina.target(t.name, t, async () => {\n  await nina.Center();\n});'),
("nina.lastImage", "await nina.lastImage()", "Gives what NINA found in the last light frame or snapshot: HFR, stars, brightness, guiding error and more. See [[Image]].", [],
  ["NINA analyzes and saves an image while the script goes on, so this waits until that is done, at most 3 minutes.", "Flats, darks and bias frames do not count, and neither do snapshots that you take while the script is paused.", "Fails if there is no light frame or snapshot yet."],
  'await nina.TakeExposure({ ExposureTime: 60 });\nconst image = await nina.lastImage();\nnina.log("HFR", image.HFR, "with", image.Stars, "stars");\nif (image.HFR > 3) await nina.RunAutofocus();'),
("nina.images", "nina.images()", "Gives every finished light frame and snapshot in NINA's image history as an array, the oldest first.", [], ["No `await`.", "Snapshots that you took while the script was paused are left out.", "Each one has the [[Image]]."],
  'const ha = nina.images().filter(i => i.Filter === "Ha");\nnina.log(ha.length, "Ha frames so far");'),
("nina.switchValue", 'nina.switchValue("name")', "Gives the value of a switch now, also of one that can only be read.", [("name", "text", "", "The switch's name, as NINA shows it. Capital letters do not matter.")],
  ["No `await`.", "To set a switch, use [[SetSwitchValue]].", "A wrong name is an error that lists the right ones."], 'if (nina.switchValue("Dew Heater") === 0)\n  await nina.SetSwitchValue({ Switch: "Dew Heater", Value: 1 });'),
("nina.log", "nina.log(value, ...)", "Writes to the panel's history and to NINA's log.", [], [], 'nina.log("Frame", 3, "of", 20);'),
("nina.progress", "nina.progress(done, total, text)", "Fills the panel's progress bar.", [("done", "number", "", "How many are done."), ("total", "number", "", "How many there are."), ("text", "text", "empty", "A label.")], [], 'nina.progress(3, 10, "Ha");'),
("nina.from", 'nina.from("Plugin")', "Uses one plugin's version of an element, when several plugins share its name.", [("Plugin", "text", "", "The plugin's name, as `nina.list()` shows it. NINA's own is `\"NINA.Sequencer\"`.")],
  ["The result has instructions, `triggers`, `conditions` and `when`, like `nina`.", "A plain name such as `nina.TakeExposure` always means NINA's own."], 'await nina.from("NINA.Sequencer").TakeExposure({ ExposureTime: 60 });'),
("nina.list", "nina.list()", "Lists every element this NINA has, plugins included, with its settings.", [], ["Each entry has `name`, `fullName`, `kind`, `plugin` and `settings`.", "This is the way to find the parameters of plugin elements, which this document does not cover."],
  'for (const e of nina.list()) {\n  if (e.plugin !== "NINA.Sequencer") nina.log(e.plugin, e.kind, e.name, e.settings);\n}'),
]

# ---- Shared values
T = [
("RaDec", "Coordinates (RA and Dec)", "A position in the sky, J2000.", [("RAHours", "int", "0", "Hours, 0 to 23."), ("RAMinutes", "int", "0", ""), ("RASeconds", "number", "0", ""),
  ("DecDegrees", "int", "0", "Degrees. Negative for the south."), ("DecMinutes", "int", "0", "Always positive."), ("DecSeconds", "number", "0", "Always positive."),
  ("NegativeDec", "true / false", "from DecDegrees", "Needed only between 0° and -1°, where `DecDegrees` is 0.")],
  ["Decimal hours or degrees do not work here. Only [[nina.target]] takes them."], '// M42, then a position at -0° 30\'\nawait nina.Center({ Coordinates: { RAHours: 5, RAMinutes: 35, RASeconds: 17, DecDegrees: -5, DecMinutes: 23, DecSeconds: 28 } });\nawait nina.Center({ Coordinates: { RAHours: 5, DecDegrees: 0, DecMinutes: 30, NegativeDec: true } });'),
("AltAz", "Coordinates (altitude and azimuth)", "A direction seen from your site.", [("AzDegrees", "int", "0", "0 is north, 90 is east."), ("AzMinutes", "int", "0", ""), ("AzSeconds", "number", "0", ""),
  ("AltDegrees", "int", "0", "0 is the horizon, 90 the zenith."), ("AltMinutes", "int", "0", ""), ("AltSeconds", "number", "0", "")], [], 'await nina.SlewScopeToAltAz({ Coordinates: { AzDegrees: 178, AzMinutes: 50, AltDegrees: 60 } });'),
("AltitudeData", "Data (altitude settings)", "The settings that altitude waits and conditions share. They sit one level down, in `Data`.", [("Offset", "number", "see entry", "Degrees. The altitude itself, or degrees above the horizon in the two horizon elements."),
  ("Comparator", "[[Comparison]]", '"GREATER_THAN"', "Used only by the Sun and Moon elements."), ("Coordinates", "[[RaDec]]", "target's", "The position to watch. Not needed inside [[nina.target]] or for the Sun and Moon.")], [],
  'await nina.WaitForAltitude({ Data: { Offset: 35, Coordinates: { RAHours: 0, RAMinutes: 42, DecDegrees: 41, DecMinutes: 16 } } });'),
("Comparison", "Comparator", "A comparison, as text.", [], ["For the Sun's and Moon's altitude use `\"GREATER_THAN\"` or `\"LESS_THAN\"`.", "[[MoonIlluminationCondition]] also takes `\"GREATER_THAN_OR_EQUAL\"` and `\"LESS_THAN_OR_EQUAL\"`."], ''),
("Image", "Image values", "What [[nina.lastImage]] and [[nina.images]] give for one image.", [("Type", "text", "", "`\"LIGHT\"` or `\"SNAPSHOT\"`."), ("Filter", "text", "", "The filter's name, or empty."), ("Duration", "number", "", "Exposure time in seconds."),
  ("HFR", "number", "", "Half flux radius of the stars in pixels. NaN if no star was found."), ("Stars", "number", "", "How many stars were found."), ("Mean", "number", "", "Average brightness."), ("Median", "number", "", "Median brightness."), ("StDev", "number", "", "Standard deviation of the brightness."), ("MAD", "number", "", "Median absolute deviation of the brightness."),
  ("RMS", "number", "", "Total guiding error during the exposure in arcseconds. NaN without guiding."), ("FocuserPosition", "number", "", "Steps."), ("RotatorPosition", "number", "", "Degrees."), ("Target", "text", "", "The target's name, or empty."), ("Time", "date", "", "When it was taken."), ("Path", "text", "", "Where the file was saved.")],
  ["`Mean`, `Median`, `StDev` and `MAD` are NaN if NINA did not work them out."], ''),
("Binning", "Binning", "Pixels to combine each way.", [("X", "int", "", "Give both."), ("Y", "int", "", "Give both.")], [], 'await nina.TakeExposure({ ExposureTime: 60, Binning: { X: 2, Y: 2 } });'),
("TimeName", "Time names (SelectedProvider)", "Events that [[WaitForTime]] and [[TimeCondition]] understand, worked out for the site in the profile.", [], [], ''),
]
TIMES = [("Time", "The clock time given by Hours, Minutes and Seconds"), ("Sunset", "Sunset"), ("CivilDusk", "Sun 6° below the horizon, evening"), ("NauticalDusk", "Sun 12° below, evening"), ("Dusk", "Astronomical dusk, Sun 18° below"),
  ("Dawn", "Astronomical dawn, Sun 18° below"), ("NauticalDawn", "Sun 12° below, morning"), ("CivilDawn", "Sun 6° below, morning"), ("Sunrise", "Sunrise"), ("Meridian", "When the target crosses the meridian. Needs [[nina.target]]")]

# ---- Examples in the chapter about the panel (build.py)
FRAMED = '''const imagingTarget = { name: "M 31", ra: "00:42:44.30", dec: "+41:16:09.0", rotation: 35 };

await nina.target(imagingTarget.name, imagingTarget, async () => {
  await nina.CenterAndRotate();
  await nina.TakeManyExposures({ Iterations: 20, ExposureTime: 120 });
});'''
MOSAIC = '''const imagingTargets = [
  { name: "M 31 Panel 1", ra: "00:40:02.10", dec: "+40:41:20.5", rotation: 35 },
  { name: "M 31 Panel 2", ra: "00:45:28.40", dec: "+41:50:41.0", rotation: 35 },
];

for (const t of imagingTargets)
  await nina.target(t.name, t, async () => {
    await nina.CenterAndRotate();
    await nina.TakeManyExposures({ Iterations: 10, ExposureTime: 120 });
  });'''

# ---- Live values: device, title, what is special, values (name, type, meaning), what it can do. Those that every device has are in COMMON.
COMMON = [("Connected", "true / false", "Can always be read. Everything else is an error without a connection."), ("Name", "text", "The device's name."), ("DisplayName", "text", "The name as NINA's list of devices shows it."),
  ("Description", "text", "The driver's description."), ("DeviceId", "text", "The driver's id."), ("DriverInfo", "text", "About the driver."), ("DriverVersion", "text", "Version of the driver."), ("SupportedActions", "list of text", "Special actions that the driver offers.")]
PIER = '`"pierEast"`, `"pierWest"` or `"pierUnknown"`.'
MODES = '`"Sidereal"`, `"Lunar"`, `"Solar"`, `"King"`, `"Custom"` or `"Stopped"`'
LIVE = [
("camera", "Camera", [], [
  ("Temperature", "number", "Sensor temperature in °C."), ("TemperatureSetPoint", "number", "Target temperature in °C."), ("CoolerOn", "true / false", "Whether the cooler is on."), ("CoolerPower", "number", "Percent."), ("DewHeaterOn", "true / false", "Whether the dew heater is on."),
  ("CameraState", "text", '`"Idle"`, `"Waiting"`, `"Exposing"`, `"Reading"`, `"Download"`, `"Error"`, `"LoadingFile"` or `"NoState"`.'), ("IsExposing", "true / false", "Whether an exposure is running."), ("ExposureEndTime", "date", "When the running exposure ends, or the last one ended."), ("LastDownloadTime", "number", "Seconds."),
  ("Gain", "number", "What the camera is set to now."), ("GainMin", "number", "Lowest gain."), ("GainMax", "number", "Highest gain."), ("Gains", "list of numbers", "The gains to choose from, if the camera has a fixed list."), ("DefaultGain", "number", "Used when an instruction has `Gain: -1`."),
  ("Offset", "number", "What the camera is set to now."), ("OffsetMin", "number", "Lowest offset."), ("OffsetMax", "number", "Highest offset."), ("DefaultOffset", "number", "Used when an instruction has `Offset: -1`."),
  ("BinX", "number", "Binning across."), ("BinY", "number", "Binning down."), ("BinningModes", "list", "What the camera offers, each as `{ Name, X, Y }`."),
  ("ReadoutMode", "number", "Current mode, as a position in `ReadoutModes`."), ("ReadoutModes", "list of text", "Names of the modes."), ("ReadoutModeForNormalImages", "number", "Mode that instructions use."), ("ReadoutModeForSnapImages", "number", "Mode that snapshots use."),
  ("USBLimit", "number", "Current USB limit."), ("USBLimitMin", "number", "Lowest."), ("USBLimitMax", "number", "Highest."),
  ("XSize", "number", "Width of the sensor in pixels."), ("YSize", "number", "Height of the sensor in pixels."), ("PixelSize", "number", "Micrometers."), ("BitDepth", "number", "Bits per pixel."), ("ElectronsPerADU", "number", "Electrons for one step of brightness."),
  ("SensorType", "text", '`"Monochrome"`, `"Color"`, or the color pattern: `"RGGB"`, `"BGGR"`, `"GBRG"`, `"GRBG"`, `"CMYG"`, `"CMYG2"`, `"LRGB"`, `"GRGB"`, `"GBGR"`, `"RGBG"` or `"BGRG"`.'), ("BayerOffsetX", "number", "Shift of the color pattern across."), ("BayerOffsetY", "number", "Shift of the color pattern down."),
  ("ExposureMin", "number", "Shortest exposure in seconds."), ("ExposureMax", "number", "Longest exposure in seconds."), ("Battery", "number", "Percent."), ("LiveViewEnabled", "true / false", "Whether live view is running."),
  ("IsSubSampleEnabled", "true / false", "Whether only a part of the sensor is used."), ("SubSampleX", "number", "Left edge of that part in pixels."), ("SubSampleY", "number", "Top edge."), ("SubSampleWidth", "number", "Width."), ("SubSampleHeight", "number", "Height.")],
  ["CanSetTemperature", "CanGetGain", "CanSetGain", "CanSetOffset", "CanSetUSBLimit", "CanSubSample", "CanShowLiveView", "HasBattery", "HasDewHeater", "HasShutter"],
  'nina.log("Sensor", nina.camera.Temperature, "°C, cooler", nina.camera.CoolerPower, "%");\nif (nina.camera.CoolerPower > 90) nina.log("The cooler is near its limit");'),
("mount", "Mount", [], [
  ("Altitude", "number", "Degrees above the horizon."), ("Azimuth", "number", "Degrees."), ("Coordinates", "{ ra, dec }", "Where the mount points, J2000, in the form that [[nina.target]] takes."),
  ("RightAscension", "number", "Hours, in the mount's own coordinate system. For J2000 use `Coordinates`."), ("Declination", "number", "Degrees, in the mount's own coordinate system."), ("EquatorialSystem", "text", 'That system: `"JNOW"`, `"J2000"`, `"J2050"` or `"B1950"`.'), ("HasUnknownEpoch", "true / false", "`true` if the mount does not tell its system."),
  ("SideOfPier", "text", PIER), ("TimeToMeridianFlip", "number", "Hours."), ("SiderealTime", "number", "Hours."),
  ("TrackingEnabled", "true / false", "Whether the mount tracks."), ("TrackingRate", "object", "`TrackingRate.TrackingMode` is " + MODES + ". `CustomRightAscensionRate` and `CustomDeclinationRate` belong to `\"Custom\"`."), ("TrackingModes", "list of text", "The modes that the mount offers."),
  ("Slewing", "true / false", "Whether it is slewing."), ("AtPark", "true / false", "Whether it is parked."), ("AtHome", "true / false", "Whether it is at its home position."), ("IsPulseGuiding", "true / false", "Whether a guiding pulse is running."),
  ("TargetCoordinates", "{ ra, dec }", "Where a slew is going, J2000. `null` if there is none."), ("TargetSideOfPier", "text", "The side of the pier for that. " + PIER),
  ("SiteLatitude", "number", "Degrees."), ("SiteLongitude", "number", "Degrees."), ("SiteElevation", "number", "Meters."), ("UTCDate", "date", "The mount's clock."),
  ("AlignmentMode", "text", '`"GermanPolar"`, `"Polar"` or `"AltAz"`.'), ("GuideRateRightAscensionArcsecPerSec", "number", "Arcseconds per second."), ("GuideRateDeclinationArcsecPerSec", "number", "Arcseconds per second."),
  ("PrimaryAxisRates", "list", "Speeds for the first axis, each as `[lowest, highest]`."), ("SecondaryAxisRates", "list", "The same for the second axis.")],
  ["CanFindHome", "CanPark", "CanSetPark", "CanPulseGuide", "CanSetTrackingEnabled", "CanSlew", "CanSlewAltAz", "CanSetPierSide", "CanMovePrimaryAxis", "CanMoveSecondaryAxis", "CanSetRightAscensionRate", "CanSetDeclinationRate"],
  'if (nina.mount.AtPark) await nina.UnparkScope();\n// Take what the mount points at as the target\nawait nina.target("Here", nina.mount.Coordinates, async () => {\n  await nina.Center();\n});'),
("focuser", "Focuser", [], [
  ("Position", "number", "Steps."), ("Temperature", "number", "°C."), ("IsMoving", "true / false", "Whether it is moving."), ("IsSettling", "true / false", "Whether NINA waits for it to settle."), ("StepSize", "number", "Micrometers per step."),
  ("TempComp", "true / false", "Whether the focuser's own temperature compensation is on."), ("TempCompAvailable", "true / false", "Whether it has one.")], [],
  'const before = nina.focuser.Position;\nawait nina.RunAutofocus();\nnina.log("Moved by", nina.focuser.Position - before, "steps");'),
("filterWheel", "Filter wheel", [], [
  ("SelectedFilter", "object", "The filter that is in place, as `{ Name, Position, FocusOffset }`. `null` if it is not known."), ("IsMoving", "true / false", "Whether it is moving.")], [],
  'nina.log("Filter:", nina.filterWheel.SelectedFilter.Name);'),
("guider", "Guider", ["In `RMSError`, each of `Total`, `RA`, `Dec`, `PeakRA` and `PeakDec` has `Arcseconds` and `Pixel`."], [
  ("RMSError", "object", "The guiding error that NINA shows. See below. All 0 while nothing has been measured."), ("PixelScale", "number", "Arcseconds per pixel of the guide camera.")],
  ["CanClearCalibration", "CanGetLockPosition", "CanSetShiftRate"],
  'if (nina.guider.RMSError.Total.Arcseconds > 1.5) nina.log("Poor guiding");'),
("rotator", "Rotator", [], [
  ("Position", "number", "Sky angle in degrees."), ("MechanicalPosition", "number", "Angle on the rotator itself in degrees."), ("Synced", "true / false", "Whether NINA knows the sky angle from a plate solve."), ("IsMoving", "true / false", "Whether it is turning."),
  ("Reverse", "true / false", "Whether its direction is reversed."), ("StepSize", "number", "Smallest step in degrees.")], ["CanReverse"],
  'nina.log("Rotator at", nina.rotator.MechanicalPosition);'),
("dome", "Dome", [], [
  ("ShutterStatus", "text", '`"ShutterOpen"`, `"ShutterClosed"`, `"ShutterOpening"`, `"ShutterClosing"`, `"ShutterError"` or `"ShutterNone"`.'), ("Azimuth", "number", "Degrees."), ("Altitude", "number", "Degrees."), ("Slewing", "true / false", "Whether it is turning."),
  ("AtPark", "true / false", "Whether it is parked."), ("AtHome", "true / false", "Whether it is at its home position."), ("ApplicationFollowing", "true / false", "Whether NINA makes it follow the mount."), ("DriverFollowing", "true / false", "Whether its driver makes it follow the mount."), ("FollowingType", "text", "Which of the two, as NINA shows it.")],
  ["CanFindHome", "CanPark", "CanSetPark", "CanSetAzimuth", "CanSetShutter", "CanSyncAzimuth", "DriverCanFollow"],
  'if (nina.dome.ShutterStatus !== "ShutterOpen") await nina.OpenDomeShutter();'),
("flatPanel", "Flat panel", [], [
  ("CoverState", "text", '`"Open"`, `"Closed"`, `"NeitherOpenNorClosed"`, `"Unknown"`, `"Error"` or `"NotPresent"`.'), ("LightOn", "true / false", "Whether the light is on."), ("Brightness", "number", "In the panel's own units."), ("MinBrightness", "number", "Lowest."), ("MaxBrightness", "number", "Highest.")],
  ["SupportsOnOff", "SupportsOpenClose"], 'if (nina.flatPanel.CoverState === "Closed") await nina.OpenCover();'),
("safetyMonitor", "Safety monitor", [], [("IsSafe", "true / false", "What the monitor reports.")], [], 'nina.log(nina.safetyMonitor.IsSafe ? "Safe" : "Unsafe");'),
("weather", "Weather", [], [
  ("CloudCover", "number", "Percent."), ("Temperature", "number", "Air, in °C."), ("DewPoint", "number", "°C."), ("Humidity", "number", "Percent."), ("Pressure", "number", "hPa."), ("RainRate", "number", "Millimeters per hour."),
  ("WindSpeed", "number", "Meters per second."), ("WindGust", "number", "Meters per second."), ("WindDirection", "number", "Degrees."), ("SkyTemperature", "number", "°C."), ("SkyQuality", "number", "Magnitudes per square arcsecond."), ("SkyBrightness", "number", "Lux."),
  ("StarFWHM", "number", "Seeing in arcseconds."), ("AveragePeriod", "number", "Hours over which the readings are averaged.")], [],
  'const spread = nina.weather.Temperature - nina.weather.DewPoint;\nif (spread < 2) nina.log("Dew is likely");'),
("switches", "Switches", ["For one switch by its name, use [[nina.switchValue]]."], [
  ("WritableSwitches", "list", "Those that can be set, each as `{ Name, Description, Id, Value, TargetValue, Minimum, Maximum, StepSize }`."), ("ReadonlySwitches", "list", "Those that can only be read, each as `{ Name, Description, Id, Value }`.")], [],
  'for (const s of nina.switches.ReadonlySwitches) nina.log(s.Name, s.Value);'),
]

# Files and network: name, arguments, what it gives, what it does. check.py compares the names with Access.Modules
FILES = [
("readFile", 'path, "utf8"', "text", "Reads a text file. Without `\"utf8\"` it gives the bytes, as a `Buffer`."),
("writeFile", "path, data", "", "Writes a file and replaces what was in it. `data` is text or bytes. For an object, use `JSON.stringify`."),
("appendFile", "path, data", "", "Adds to the end of a file. Makes the file if there is none."),
("exists", "path", "true / false", "Whether the file or folder exists. Only as `existsSync`."),
("access", "path", "", "Fails if the file or folder does not exist. Only in `fs.promises`."),
("stat", "path", "object", "`size` in bytes, `mtime` and `birthtime` as dates, `isFile()` and `isDirectory()`."),
("readdir", "path", "list of text", "Names in a folder, sorted. `{ recursive: true }` adds what is in its folders. `{ withFileTypes: true }` gives objects with `name`, `isFile()` and `isDirectory()`."),
("mkdir", "path", "", "Makes a folder. `{ recursive: true }` also makes the folders above it, and is no error if it exists."),
("copyFile", "from, to", "", "Copies one file. Replaces the file at `to`."),
("rename", "from, to", "", "Renames or moves a file or folder. Replaces a file at `to`."),
("unlink", "path", "", "Deletes one file, for good."),
("rmdir", "path", "", "Deletes one empty folder."),
]
CODES = [("ENOENT", "The file or folder does not exist."), ("EEXIST", "It exists already."), ("EPERM", "Windows does not allow it."), ("EBUSY", "Another program is using the file."), ("EISDIR", "It is a folder, not a file."), ("ENOTDIR", "It is a file, not a folder."), ("ENOTEMPTY", "The folder is not empty."), ("ENOSPC", "The disk is full.")]
PATHS = [
("join", 'path.join("logs", "m31.csv")', "logs\\m31.csv"),
("resolve", 'path.resolve("m31.csv")', "The whole path, from the main script's folder"),
("normalize", 'path.normalize("D:/a/../b")', "D:\\b"),
("basename", 'path.basename("D:/x/m31.fits", ".fits")', "m31"),
("dirname", 'path.dirname("D:/x/m31.fits")', "D:/x"),
("extname", 'path.extname("m31.fits")', ".fits"),
("isAbsolute", 'path.isAbsolute("m31.fits")', "false"),
("sep", "path.sep", "\\"),
]
FETCH = [("method", "text", '"GET"', "Such as `\"POST\"`."), ("headers", "object", "none", "Names and values, such as `{ Authorization: \"...\" }`."),
 ("body", "text, bytes", "none", "What to send. Not with GET. For an object, use `JSON.stringify`. For a form, use `new URLSearchParams({ ... })`."),
 ("signal", "object", "5 minutes", "A time limit in milliseconds: `AbortSignal.timeout(10000)`.")]
ANSWER = [("ok", "true / false", "Whether the status is 200 to 299."), ("status, statusText", "number, text", "Such as `404` and `\"Not Found\"`."), ("url", "text", "The address that answered, after any redirects."), ("headers", "object", "Read one with `answer.headers.get(\"content-type\")`."),
 ("await text()", "text", "The content."), ("await json()", "object", "The content, read as JSON."), ("await bytes()", "bytes", "The content as a `Uint8Array`. `arrayBuffer()` works too.")]
ACCESS_EX = {
"fetch": '''const answer = await fetch("https://example.com/sky.json", { signal: AbortSignal.timeout(10000) });
if (!answer.ok) throw new Error("The server answered " + answer.status);
const sky = await answer.json();
nina.log("Clouds:", sky.clouds);''',
"post": '''await fetch("https://example.com/notify", {
  method: "POST",
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify({ text: "M 31 is done" })
});''',
"fs": '''const fs = require("fs");
await nina.TakeExposure({ ExposureTime: 60 });
const image = await nina.lastImage();
fs.appendFileSync("hfr.csv", `${new Date().toISOString()},${image.HFR},${image.Stars}\\n`);''',
"json": '''// Remember something for the next run
const fs = require("fs");
let done = [];
if (fs.existsSync("done.json")) done = JSON.parse(fs.readFileSync("done.json", "utf8"));
done.push("M 31");
fs.writeFileSync("done.json", JSON.stringify(done));''',
"codes": '''const fs = require("fs");
try {
  fs.unlinkSync("old.csv");
} catch (e) {
  if (e.code !== "ENOENT") throw e; // It is fine if it is gone
}''',
}
