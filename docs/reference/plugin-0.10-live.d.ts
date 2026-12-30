interface NinaLive_camera {
  readonly Connected: boolean;
  readonly Name: string;
  /** In percent. */
  readonly Battery: number;
  readonly BayerOffsetX: number;
  readonly BayerOffsetY: number;
  readonly BinningModes: ({ Name: string; X: number; Y: number })[];
  readonly BinX: number;
  readonly BinY: number;
  readonly BitDepth: number;
  readonly CameraState: "Idle" | "Waiting" | "Exposing" | "Reading" | "Download" | "Error" | "LoadingFile" | "NoState";
  readonly CanGetGain: boolean;
  readonly CanSetGain: boolean;
  readonly CanSetOffset: boolean;
  readonly CanSetTemperature: boolean;
  readonly CanSetUSBLimit: boolean;
  readonly CanShowLiveView: boolean;
  readonly CanSubSample: boolean;
  readonly CoolerOn: boolean;
  /** In percent. */
  readonly CoolerPower: number;
  readonly DefaultGain: number;
  readonly DefaultOffset: number;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DewHeaterOn: boolean;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly ElectronsPerADU: number;
  readonly ExposureEndTime: Date;
  /** In seconds. */
  readonly ExposureMax: number;
  /** In seconds. */
  readonly ExposureMin: number;
  /** What the camera is set to now. */
  readonly Gain: number;
  readonly GainMax: number;
  readonly GainMin: number;
  readonly Gains: (number)[];
  readonly HasBattery: boolean;
  readonly HasDewHeater: boolean;
  readonly HasShutter: boolean;
  readonly IsExposing: boolean;
  readonly IsSubSampleEnabled: boolean;
  /** In seconds. */
  readonly LastDownloadTime: number;
  readonly LiveViewEnabled: boolean;
  readonly Offset: number;
  readonly OffsetMax: number;
  readonly OffsetMin: number;
  /** In micrometres. */
  readonly PixelSize: number;
  readonly ReadoutMode: number;
  readonly ReadoutModeForNormalImages: number;
  readonly ReadoutModeForSnapImages: number;
  readonly ReadoutModes: (string)[];
  readonly SensorType: "Monochrome" | "Color" | "RGGB" | "CMYG" | "CMYG2" | "LRGB" | "BGGR" | "GBRG" | "GRBG" | "GRGB" | "GBGR" | "RGBG" | "BGRG";
  readonly SubSampleHeight: number;
  readonly SubSampleWidth: number;
  readonly SubSampleX: number;
  readonly SubSampleY: number;
  readonly SupportedActions: (string)[];
  /** Sensor temperature in °C, NaN if the camera does not tell. */
  readonly Temperature: number;
  /** Target temperature in °C. */
  readonly TemperatureSetPoint: number;
  readonly USBLimit: number;
  readonly USBLimitMax: number;
  readonly USBLimitMin: number;
  readonly XSize: number;
  readonly YSize: number;
}
interface NinaLive_mount {
  readonly Connected: boolean;
  readonly Name: string;
  readonly AlignmentMode: "AltAz" | "Polar" | "GermanPolar";
  /** In degrees. */
  readonly Altitude: number;
  readonly AtHome: boolean;
  readonly AtPark: boolean;
  /** In degrees. */
  readonly Azimuth: number;
  readonly CanFindHome: boolean;
  readonly CanMovePrimaryAxis: boolean;
  readonly CanMoveSecondaryAxis: boolean;
  readonly CanPark: boolean;
  readonly CanPulseGuide: boolean;
  readonly CanSetDeclinationRate: boolean;
  readonly CanSetPark: boolean;
  readonly CanSetPierSide: boolean;
  readonly CanSetRightAscensionRate: boolean;
  readonly CanSetTrackingEnabled: boolean;
  readonly CanSlew: boolean;
  readonly CanSlewAltAz: boolean;
  /** Where the mount points, in J2000, the way `nina.target` takes it. */
  readonly Coordinates: { ra: string; dec: string };
  /** In degrees, in the mount's own coordinate system. `Coordinates` has J2000. */
  readonly Declination: number;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly EquatorialSystem: "JNOW" | "B1950" | "J2000" | "J2050";
  readonly GuideRateDeclinationArcsecPerSec: number;
  readonly GuideRateRightAscensionArcsecPerSec: number;
  readonly HasUnknownEpoch: boolean;
  readonly IsPulseGuiding: boolean;
  readonly PrimaryAxisRates: ([number, number])[];
  /** In hours, in the mount's own coordinate system. `Coordinates` has J2000. */
  readonly RightAscension: number;
  readonly SecondaryAxisRates: ([number, number])[];
  readonly SideOfPier: "pierEast" | "pierWest" | "pierUnknown";
  /** In hours. */
  readonly SiderealTime: number;
  /** In metres. */
  readonly SiteElevation: number;
  readonly SiteLatitude: number;
  readonly SiteLongitude: number;
  readonly Slewing: boolean;
  readonly SupportedActions: (string)[];
  readonly TargetCoordinates: { ra: string; dec: string };
  readonly TargetSideOfPier: "pierEast" | "pierWest" | "pierUnknown";
  /** In hours. */
  readonly TimeToMeridianFlip: number;
  readonly TrackingEnabled: boolean;
  readonly TrackingModes: ("Sidereal" | "Lunar" | "Solar" | "King" | "Custom" | "Stopped")[];
  readonly TrackingRate: { TrackingMode: "Sidereal" | "Lunar" | "Solar" | "King" | "Custom" | "Stopped"; CustomRightAscensionRate: number | null; CustomDeclinationRate: number | null };
  readonly UTCDate: Date;
}
interface NinaLive_focuser {
  readonly Connected: boolean;
  readonly Name: string;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly IsMoving: boolean;
  readonly IsSettling: boolean;
  /** In steps. */
  readonly Position: number;
  /** In micrometres. */
  readonly StepSize: number;
  readonly SupportedActions: (string)[];
  readonly TempComp: boolean;
  readonly TempCompAvailable: boolean;
  /** In °C, NaN without a sensor. */
  readonly Temperature: number;
}
interface NinaLive_filterWheel {
  readonly Connected: boolean;
  readonly Name: string;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly IsMoving: boolean;
  readonly SelectedFilter: { Name: string; Position: number; FocusOffset: number };
  readonly SupportedActions: (string)[];
}
interface NinaLive_guider {
  readonly Connected: boolean;
  readonly Name: string;
  readonly CanClearCalibration: boolean;
  readonly CanGetLockPosition: boolean;
  readonly CanSetShiftRate: boolean;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  /** In arcseconds per pixel. */
  readonly PixelScale: number;
  /** The guiding error that NINA shows. All 0 while nothing has been measured. */
  readonly RMSError: { Dec: { Arcseconds: number; Pixel: number }; PeakDec: { Arcseconds: number; Pixel: number }; PeakRA: { Arcseconds: number; Pixel: number }; RA: { Arcseconds: number; Pixel: number }; Total: { Arcseconds: number; Pixel: number } };
  readonly SupportedActions: (string)[];
}
interface NinaLive_rotator {
  readonly Connected: boolean;
  readonly Name: string;
  readonly CanReverse: boolean;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly IsMoving: boolean;
  /** In degrees. */
  readonly MechanicalPosition: number;
  /** Sky angle in degrees. */
  readonly Position: number;
  readonly Reverse: boolean;
  readonly StepSize: number;
  readonly SupportedActions: (string)[];
  readonly Synced: boolean;
}
interface NinaLive_dome {
  readonly Connected: boolean;
  readonly Name: string;
  readonly Altitude: number;
  readonly ApplicationFollowing: boolean;
  readonly AtHome: boolean;
  readonly AtPark: boolean;
  /** In degrees. */
  readonly Azimuth: number;
  readonly CanFindHome: boolean;
  readonly CanPark: boolean;
  readonly CanSetAzimuth: boolean;
  readonly CanSetPark: boolean;
  readonly CanSetShutter: boolean;
  readonly CanSyncAzimuth: boolean;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverCanFollow: boolean;
  readonly DriverFollowing: boolean;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly FollowingType: string;
  readonly ShutterStatus: "ShutterOpen" | "ShutterClosed" | "ShutterOpening" | "ShutterClosing" | "ShutterError" | "ShutterNone";
  readonly Slewing: boolean;
  readonly SupportedActions: (string)[];
}
interface NinaLive_flatPanel {
  readonly Connected: boolean;
  readonly Name: string;
  readonly Brightness: number;
  readonly CoverState: "Unknown" | "NeitherOpenNorClosed" | "Closed" | "Open" | "Error" | "NotPresent";
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly LightOn: boolean;
  readonly MaxBrightness: number;
  readonly MinBrightness: number;
  readonly SupportedActions: (string)[];
  readonly SupportsOnOff: boolean;
  readonly SupportsOpenClose: boolean;
}
interface NinaLive_safetyMonitor {
  readonly Connected: boolean;
  readonly Name: string;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly IsSafe: boolean;
  readonly SupportedActions: (string)[];
}
interface NinaLive_weather {
  readonly Connected: boolean;
  readonly Name: string;
  readonly AveragePeriod: number;
  /** In percent. */
  readonly CloudCover: number;
  readonly Description: string;
  readonly DeviceId: string;
  /** In °C. */
  readonly DewPoint: number;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  /** In percent. */
  readonly Humidity: number;
  /** In hPa. */
  readonly Pressure: number;
  /** In mm per hour. */
  readonly RainRate: number;
  /** In lux. */
  readonly SkyBrightness: number;
  /** In magnitudes per square arcsecond. */
  readonly SkyQuality: number;
  /** In °C. */
  readonly SkyTemperature: number;
  /** In arcseconds. */
  readonly StarFWHM: number;
  readonly SupportedActions: (string)[];
  /** In °C. */
  readonly Temperature: number;
  /** In degrees. */
  readonly WindDirection: number;
  /** In metres per second. */
  readonly WindGust: number;
  /** In metres per second. */
  readonly WindSpeed: number;
}
interface NinaLive_switches {
  readonly Connected: boolean;
  readonly Name: string;
  readonly Description: string;
  readonly DeviceId: string;
  readonly DisplayName: string;
  readonly DriverInfo: string;
  readonly DriverVersion: string;
  readonly ReadonlySwitches: ({ Name: string; Description: string; Id: number; Value: number })[];
  readonly SupportedActions: (string)[];
  readonly WritableSwitches: ({ Name: string; Description: string; Id: number; Maximum: number; Minimum: number; StepSize: number; TargetValue: number; Value: number })[];
}
interface NinaImage {
  readonly Type: string; readonly Filter: string;
  /** Exposure time in seconds. */
  readonly Duration: number;
  /** Mean half flux radius of the stars in pixels, NaN if no star was found. */
  readonly HFR: number;
  /** How many stars were found. */
  readonly Stars: number;
  readonly Mean: number; readonly Median: number; readonly StDev: number;
  /** Median absolute deviation. */
  readonly MAD: number;
  /** Total guiding error during the exposure in arcseconds, NaN without guiding. */
  readonly RMS: number;
  readonly FocuserPosition: number; readonly RotatorPosition: number;
  /** Name of the target, or an empty text. */
  readonly Target: string;
  readonly Time: Date;
  /** Where the file was saved. */
  readonly Path: string;
}
