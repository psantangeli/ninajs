// Functions to share between scripts. Used by include-demo.js.
const EXPOSURE = 3;
let framesTaken = 0;

/** Connects each device in turn.
 * @param {string[]} devices */
async function connectAll(devices) {
  for (const device of devices) {
    await nina.ConnectEquipment({ SelectedDevice: device });
  }
}

/** Takes a set of light frames.
 * @param {string} name Shown on the progress bar
 * @param {number} count How many frames */
async function shootSet(name, count) {
  for (let i = 1; i <= count; i++) {
    await nina.TakeExposure({ ExposureTime: EXPOSURE, ImageType: "LIGHT" });
    framesTaken++;
    nina.progress(i, count, name);
  }
}
