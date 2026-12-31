/** Every NINA sequencer instruction, trigger and condition, and a few helpers. */
declare const nina: Nina;
interface Nina extends NinaInstructions {
  /** Triggers fire between instructions, until the block they were added in ends. */
  triggers: NinaTriggers;
  /** Conditions for `nina.loopWhile`. */
  conditions: NinaConditions;
  /** Asks a condition now: `if (nina.when.AboveHorizonCondition())`. A running instruction is not ended when it changes. For that, use `nina.loopWhile`. */
  when: NinaWhen;
  /**
   * Runs the function with a target. Meridian flips, centering, altitude conditions and image file names use it, and triggers added inside end with it.
   * Coordinates are J2000: `ra` in hours, `dec` in degrees, as text or as a number.
   * ```
   * await nina.target("M31", { ra: "00:42:44", dec: "+41:16:09" }, async () => {
   *   nina.triggers.MeridianFlipTrigger();
   *   await nina.Center();
   * });
   * ```
   */
  target<T>(name: string, where: { ra: string | number; dec: string | number; /** Position angle in degrees. */ rotation?: number }, body: () => Promise<T>): Promise<T | undefined>;
  /** Runs the function as an instruction set of its own. Triggers and `nina.atEnd` inside end with it. */
  block<T>(body: () => Promise<T>): Promise<T | undefined>;
  /**
   * Repeats the function while every condition holds, and returns how many passes were completed. Conditions are asked before each pass and each instruction.
   * Those that watch the time, the altitude or safety also end a running instruction.
   * ```
   * await nina.loopWhile(nina.conditions.LoopCondition({ Iterations: 20 }), async pass => { await nina.TakeExposure({ ExposureTime: 60 }); });
   * ```
   */
  loopWhile(conditions: NinaCondition | NinaCondition[], body: (pass: number) => Promise<any>): Promise<number>;
  /** Runs the functions side by side and waits for all of them. */
  parallel(...bodies: (() => Promise<any>)[]): Promise<any[]>;
  /** Runs the function when the current block or the script ends, however it ends. After Stop it may take `minutes`, at first 30. The last one added runs first. */
  atEnd(cleanup: () => Promise<any>, options?: { minutes?: number }): void;
  /** Runs a template saved on NINA's sequencer page, or a sequence file by its full path. Inside `nina.target`, a template with an empty target gets that one. */
  template(name: (string & {})): Promise<"FINISHED" | "SKIPPED">;
  /** The names of the saved templates. */
  templates(): string[];
  /** A target from the target list of NINA's sequencer page: `const imagingTarget = nina.savedTarget("M 42");` */
  savedTarget(name: string): NinaTarget;
  /** Every target of that list. */
  savedTargets(): NinaTarget[];
  /** What is selected now in the planetarium program that NINA's options name, such as Stellarium. */
  planetariumTarget(): Promise<NinaTarget>;
  /** What the camera reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly camera: NinaLive_camera;
  /** What the mount reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly mount: NinaLive_mount;
  /** What the focuser reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly focuser: NinaLive_focuser;
  /** What the filter wheel reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly filterWheel: NinaLive_filterWheel;
  /** What the guider reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly guider: NinaLive_guider;
  /** What the rotator reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly rotator: NinaLive_rotator;
  /** What the dome reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly dome: NinaLive_dome;
  /** What the flat panel reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly flatPanel: NinaLive_flatPanel;
  /** What the safety monitor reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly safetyMonitor: NinaLive_safetyMonitor;
  /** What the weather source reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly weather: NinaLive_weather;
  /** What the switch device reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */
  readonly switches: NinaLive_switches;
  /** The value of one switch now, by its name: `nina.switchValue("Flat Panel")`. Also those that can only be read. */
  switchValue(name: (string & {})): number;
  /**
   * The last light frame or snapshot. NINA analyses and saves an image while the script goes on, so this waits until that is done.
   * Snapshots that you take while the script is paused do not count.
   * ```
   * await nina.TakeExposure({ ExposureTime: 60 });
   * const image = await nina.lastImage();
   * if (image.HFR > 3) await nina.RunAutofocus();
   * ```
   */
  lastImage(): Promise<NinaImage>;
  /** Every finished light frame and snapshot in NINA's image history, the oldest first. Without snapshots that you took while the script was paused. */
  images(): NinaImage[];
  /** Writes to the panel's history and to NINA's log. */
  log(...values: any[]): void;
  /** Fills the panel's progress bar: `nina.progress(3, 10, "Ha")`. */
  progress(done: number, total: number, text?: string): void;
  /** Every element this NINA has, with its plugin and settings. */
  list(): { name: string; fullName: string; kind: "instruction" | "trigger" | "condition"; plugin: string; settings: string[] }[];
  /** The elements that come from NINA.Sequencer. */
  from(plugin: "NINA.Sequencer"): From_NINA_Sequencer;
  /** The elements that come from NinaJsNeighbor. */
  from(plugin: "NinaJsNeighbor"): From_NinaJsNeighbor;
  /** The elements that come from Test. */
  from(plugin: "Test"): From_Test;
}
interface NinaTrigger { /** Takes the trigger away before its block ends. */ remove(): void }
interface NinaTarget { name: string; ra: string; dec: string; rotation: number }
interface NinaCondition { readonly condition: string; readonly settings: object }
interface NinaInstructions {
  /** **Annotation**
   *
   * _NINA.Sequencer_ */
  Annotation(settings?: AnnotationSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **Center**
   *
   * _NINA.Sequencer_ */
  Center(settings?: CenterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CenterAndRotate**
   *
   * _NINA.Sequencer_ */
  CenterAndRotate(settings?: CenterAndRotateSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CloseCover**
   *
   * _NINA.Sequencer_ */
  CloseCover(settings?: CloseCoverSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CloseDomeShutter**
   *
   * _NINA.Sequencer_ */
  CloseDomeShutter(settings?: CloseDomeShutterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ConnectAllEquipment**
   *
   * _NINA.Sequencer_ */
  ConnectAllEquipment(settings?: ConnectAllEquipmentSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ConnectEquipment**
   *
   * _NINA.Sequencer_ */
  ConnectEquipment(settings?: ConnectEquipmentSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CoolCamera**
   *
   * _NINA.Sequencer_ */
  CoolCamera(settings?: CoolCameraSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **DeepSkyObjectContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  DeepSkyObjectContainer(settings?: DeepSkyObjectContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **DewHeater**
   *
   * _NINA.Sequencer_ */
  DewHeater(settings?: DewHeaterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **DisableDomeSynchronization**
   *
   * _NINA.Sequencer_ */
  DisableDomeSynchronization(settings?: DisableDomeSynchronizationSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **Dither**
   *
   * _NINA.Sequencer_ */
  Dither(settings?: DitherSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **EnableDomeSynchronization**
   *
   * _NINA.Sequencer_ */
  EnableDomeSynchronization(settings?: EnableDomeSynchronizationSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **EndAreaContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  EndAreaContainer(settings?: EndAreaContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **ExternalScript**
   *
   * _NINA.Sequencer_ */
  ExternalScript(settings?: ExternalScriptSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **FindHome**
   *
   * _NINA.Sequencer_ */
  FindHome(settings?: FindHomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **FindHomeDome**
   *
   * _NINA.Sequencer_ */
  FindHomeDome(settings?: FindHomeDomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MessageBox**
   *
   * _NINA.Sequencer_ */
  MessageBox(settings?: MessageBoxSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveFocuserAbsolute**
   *
   * _NINA.Sequencer_ */
  MoveFocuserAbsolute(settings?: MoveFocuserAbsoluteSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveFocuserByTemperature**
   *
   * _NINA.Sequencer_ */
  MoveFocuserByTemperature(settings?: MoveFocuserByTemperatureSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveFocuserRelative**
   *
   * _NINA.Sequencer_ */
  MoveFocuserRelative(settings?: MoveFocuserRelativeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveRotatorMechanical**
   *
   * _NINA.Sequencer_ */
  MoveRotatorMechanical(settings?: MoveRotatorMechanicalSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **NeighborNote**
   *
   * _NinaJsNeighbor_ */
  NeighborNote(settings?: NeighborNoteSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **OpenCover**
   *
   * _NINA.Sequencer_ */
  OpenCover(settings?: OpenCoverSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **OpenDomeShutter**
   *
   * _NINA.Sequencer_ */
  OpenDomeShutter(settings?: OpenDomeShutterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ParallelContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  ParallelContainer(settings?: ParallelContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **ParkDome**
   *
   * _NINA.Sequencer_ */
  ParkDome(settings?: ParkDomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ParkScope**
   *
   * _NINA.Sequencer_ */
  ParkScope(settings?: ParkScopeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **RunAutofocus**
   *
   * _NINA.Sequencer_ */
  RunAutofocus(settings?: RunAutofocusSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SaveSequence**
   *
   * _NINA.Sequencer_ */
  SaveSequence(settings?: SaveSequenceSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SequenceRootContainer**
   *
   * _NINA.Sequencer_ */
  SequenceRootContainer(settings?: SequenceRootContainerSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SequentialContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  SequentialContainer(settings?: SequentialContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **SetBrightness**
   *
   * _NINA.Sequencer_ */
  SetBrightness(settings?: SetBrightnessSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetReadoutMode**
   *
   * _NINA.Sequencer_ */
  SetReadoutMode(settings?: SetReadoutModeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetSwitchValue**
   *
   * _NINA.Sequencer_ */
  SetSwitchValue(settings?: SetSwitchValueSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetTracking**
   *
   * _NINA.Sequencer_ */
  SetTracking(settings?: SetTrackingSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetUSBLimit**
   *
   * _NINA.Sequencer_ */
  SetUSBLimit(settings?: SetUSBLimitSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SlewDomeAzimuth**
   *
   * _NINA.Sequencer_ */
  SlewDomeAzimuth(settings?: SlewDomeAzimuthSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SlewScopeToAltAz**
   *
   * _NINA.Sequencer_ */
  SlewScopeToAltAz(settings?: SlewScopeToAltAzSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SlewScopeToRaDec**
   *
   * _NINA.Sequencer_ */
  SlewScopeToRaDec(settings?: SlewScopeToRaDecSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SolveAndRotate**
   *
   * _NINA.Sequencer_ */
  SolveAndRotate(settings?: SolveAndRotateSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SolveAndSync**
   *
   * _NINA.Sequencer_ */
  SolveAndSync(settings?: SolveAndSyncSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **StartAreaContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  StartAreaContainer(settings?: StartAreaContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **StartGuiding**
   *
   * _NINA.Sequencer_ */
  StartGuiding(settings?: StartGuidingSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **StopGuiding**
   *
   * _NINA.Sequencer_ */
  StopGuiding(settings?: StopGuidingSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SwitchFilter**
   *
   * _NINA.Sequencer_ */
  SwitchFilter(settings?: SwitchFilterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SynchronizeDome**
   *
   * _NINA.Sequencer_ */
  SynchronizeDome(settings?: SynchronizeDomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **TakeExposure**
   *
   * _NINA.Sequencer_ */
  TakeExposure(settings?: TakeExposureSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **TakeSubframeExposure**
   *
   * _NINA.Sequencer_ */
  TakeSubframeExposure(settings?: TakeSubframeExposureSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **TargetAreaContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  TargetAreaContainer(settings?: TargetAreaContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **ToggleLight**
   *
   * _NINA.Sequencer_ */
  ToggleLight(settings?: ToggleLightSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **UnparkScope**
   *
   * _NINA.Sequencer_ */
  UnparkScope(settings?: UnparkScopeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForAltitude**
   *
   * _NINA.Sequencer_ */
  WaitForAltitude(settings?: WaitForAltitudeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForMoonAltitude**
   *
   * _NINA.Sequencer_ */
  WaitForMoonAltitude(settings?: WaitForMoonAltitudeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForSunAltitude**
   *
   * _NINA.Sequencer_ */
  WaitForSunAltitude(settings?: WaitForSunAltitudeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForTime**
   *
   * _NINA.Sequencer_ */
  WaitForTime(settings?: WaitForTimeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForTimeSpan**
   *
   * _NINA.Sequencer_ */
  WaitForTimeSpan(settings?: WaitForTimeSpanSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitUntilAboveHorizon**
   *
   * _NINA.Sequencer_ */
  WaitUntilAboveHorizon(settings?: WaitUntilAboveHorizonSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitUntilSafe**
   *
   * _NINA.Sequencer_ */
  WaitUntilSafe(settings?: WaitUntilSafeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WarmCamera**
   *
   * _NINA.Sequencer_ */
  WarmCamera(settings?: WarmCameraSettings): Promise<"FINISHED" | "SKIPPED">;
}
interface NinaTriggers {
  /** **CenterAfterDriftTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  CenterAfterDriftTrigger(settings?: CenterAfterDriftTriggerSettings | (() => any), run?: () => any): NinaTrigger;
  /** **DitherAfterExposures**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  DitherAfterExposures(settings?: DitherAfterExposuresSettings | (() => any), run?: () => any): NinaTrigger;
  /** **MeridianFlipTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  MeridianFlipTrigger(settings?: MeridianFlipTriggerSettings | (() => any), run?: () => any): NinaTrigger;
  /** **ReconnectOnDownloadFailure**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  ReconnectOnDownloadFailure(settings?: ReconnectOnDownloadFailureSettings | (() => any), run?: () => any): NinaTrigger;
  /** **ReconnectTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  ReconnectTrigger(settings?: ReconnectTriggerSettings | (() => any), run?: () => any): NinaTrigger;
  /** **SynchronizeDomeTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  SynchronizeDomeTrigger(settings?: SynchronizeDomeTriggerSettings | (() => any), run?: () => any): NinaTrigger;
}
interface NinaConditions {
  /** **AboveHorizonCondition**
   *
   * _NINA.Sequencer_ */
  AboveHorizonCondition(settings?: AboveHorizonConditionSettings): NinaCondition;
  /** **AltitudeCondition**
   *
   * _NINA.Sequencer_ */
  AltitudeCondition(settings?: AltitudeConditionSettings): NinaCondition;
  /** **LoopCondition**
   *
   * _NINA.Sequencer_ */
  LoopCondition(settings?: LoopConditionSettings): NinaCondition;
  /** **LoopWhileUnsafe**
   *
   * _NINA.Sequencer_ */
  LoopWhileUnsafe(settings?: LoopWhileUnsafeSettings): NinaCondition;
  /** **MoonAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  MoonAltitudeCondition(settings?: MoonAltitudeConditionSettings): NinaCondition;
  /** **MoonIlluminationCondition**
   *
   * _NINA.Sequencer_ */
  MoonIlluminationCondition(settings?: MoonIlluminationConditionSettings): NinaCondition;
  /** **SafetyMonitorCondition**
   *
   * _NINA.Sequencer_ */
  SafetyMonitorCondition(settings?: SafetyMonitorConditionSettings): NinaCondition;
  /** **SunAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  SunAltitudeCondition(settings?: SunAltitudeConditionSettings): NinaCondition;
  /** **TimeCondition**
   *
   * _NINA.Sequencer_ */
  TimeCondition(settings?: TimeConditionSettings): NinaCondition;
  /** **TimeSpanCondition**
   *
   * _NINA.Sequencer_ */
  TimeSpanCondition(settings?: TimeSpanConditionSettings): NinaCondition;
}
interface NinaWhen {
  /** **AboveHorizonCondition**
   *
   * _NINA.Sequencer_ */
  AboveHorizonCondition(settings?: AboveHorizonConditionSettings): boolean;
  /** **AltitudeCondition**
   *
   * _NINA.Sequencer_ */
  AltitudeCondition(settings?: AltitudeConditionSettings): boolean;
  /** **LoopWhileUnsafe**
   *
   * _NINA.Sequencer_ */
  LoopWhileUnsafe(settings?: LoopWhileUnsafeSettings): boolean;
  /** **MoonAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  MoonAltitudeCondition(settings?: MoonAltitudeConditionSettings): boolean;
  /** **MoonIlluminationCondition**
   *
   * _NINA.Sequencer_ */
  MoonIlluminationCondition(settings?: MoonIlluminationConditionSettings): boolean;
  /** **SafetyMonitorCondition**
   *
   * _NINA.Sequencer_ */
  SafetyMonitorCondition(settings?: SafetyMonitorConditionSettings): boolean;
  /** **SunAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  SunAltitudeCondition(settings?: SunAltitudeConditionSettings): boolean;
  /** **TimeCondition**
   *
   * _NINA.Sequencer_ */
  TimeCondition(settings?: TimeConditionSettings): boolean;
}
interface Conditions_NINA_Sequencer {
  /** **AboveHorizonCondition**
   *
   * _NINA.Sequencer_ */
  AboveHorizonCondition(settings?: AboveHorizonConditionSettings): NinaCondition;
  /** **AltitudeCondition**
   *
   * _NINA.Sequencer_ */
  AltitudeCondition(settings?: AltitudeConditionSettings): NinaCondition;
  /** **LoopCondition**
   *
   * _NINA.Sequencer_ */
  LoopCondition(settings?: LoopConditionSettings): NinaCondition;
  /** **LoopWhileUnsafe**
   *
   * _NINA.Sequencer_ */
  LoopWhileUnsafe(settings?: LoopWhileUnsafeSettings): NinaCondition;
  /** **MoonAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  MoonAltitudeCondition(settings?: MoonAltitudeConditionSettings): NinaCondition;
  /** **MoonIlluminationCondition**
   *
   * _NINA.Sequencer_ */
  MoonIlluminationCondition(settings?: MoonIlluminationConditionSettings): NinaCondition;
  /** **SafetyMonitorCondition**
   *
   * _NINA.Sequencer_ */
  SafetyMonitorCondition(settings?: SafetyMonitorConditionSettings): NinaCondition;
  /** **SunAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  SunAltitudeCondition(settings?: SunAltitudeConditionSettings): NinaCondition;
  /** **TimeCondition**
   *
   * _NINA.Sequencer_ */
  TimeCondition(settings?: TimeConditionSettings): NinaCondition;
  /** **TimeSpanCondition**
   *
   * _NINA.Sequencer_ */
  TimeSpanCondition(settings?: TimeSpanConditionSettings): NinaCondition;
}
interface When_NINA_Sequencer {
  /** **AboveHorizonCondition**
   *
   * _NINA.Sequencer_ */
  AboveHorizonCondition(settings?: AboveHorizonConditionSettings): boolean;
  /** **AltitudeCondition**
   *
   * _NINA.Sequencer_ */
  AltitudeCondition(settings?: AltitudeConditionSettings): boolean;
  /** **LoopWhileUnsafe**
   *
   * _NINA.Sequencer_ */
  LoopWhileUnsafe(settings?: LoopWhileUnsafeSettings): boolean;
  /** **MoonAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  MoonAltitudeCondition(settings?: MoonAltitudeConditionSettings): boolean;
  /** **MoonIlluminationCondition**
   *
   * _NINA.Sequencer_ */
  MoonIlluminationCondition(settings?: MoonIlluminationConditionSettings): boolean;
  /** **SafetyMonitorCondition**
   *
   * _NINA.Sequencer_ */
  SafetyMonitorCondition(settings?: SafetyMonitorConditionSettings): boolean;
  /** **SunAltitudeCondition**
   *
   * _NINA.Sequencer_ */
  SunAltitudeCondition(settings?: SunAltitudeConditionSettings): boolean;
  /** **TimeCondition**
   *
   * _NINA.Sequencer_ */
  TimeCondition(settings?: TimeConditionSettings): boolean;
}
interface Triggers_NINA_Sequencer {
  /** **CenterAfterDriftTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  CenterAfterDriftTrigger(settings?: CenterAfterDriftTriggerSettings | (() => any), run?: () => any): NinaTrigger;
  /** **DitherAfterExposures**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  DitherAfterExposures(settings?: DitherAfterExposuresSettings | (() => any), run?: () => any): NinaTrigger;
  /** **MeridianFlipTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  MeridianFlipTrigger(settings?: MeridianFlipTriggerSettings | (() => any), run?: () => any): NinaTrigger;
  /** **ReconnectOnDownloadFailure**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  ReconnectOnDownloadFailure(settings?: ReconnectOnDownloadFailureSettings | (() => any), run?: () => any): NinaTrigger;
  /** **ReconnectTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  ReconnectTrigger(settings?: ReconnectTriggerSettings | (() => any), run?: () => any): NinaTrigger;
  /** **SynchronizeDomeTrigger**
   *
   * With a function, that runs in place of what the trigger does.
   *
   * _NINA.Sequencer_ */
  SynchronizeDomeTrigger(settings?: SynchronizeDomeTriggerSettings | (() => any), run?: () => any): NinaTrigger;
}
interface From_NINA_Sequencer {
  triggers: Triggers_NINA_Sequencer;
  conditions: Conditions_NINA_Sequencer;
  when: When_NINA_Sequencer;
  /** **Annotation**
   *
   * _NINA.Sequencer_ */
  Annotation(settings?: AnnotationSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **Center**
   *
   * _NINA.Sequencer_ */
  Center(settings?: CenterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CenterAndRotate**
   *
   * _NINA.Sequencer_ */
  CenterAndRotate(settings?: CenterAndRotateSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CloseCover**
   *
   * _NINA.Sequencer_ */
  CloseCover(settings?: CloseCoverSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CloseDomeShutter**
   *
   * _NINA.Sequencer_ */
  CloseDomeShutter(settings?: CloseDomeShutterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ConnectAllEquipment**
   *
   * _NINA.Sequencer_ */
  ConnectAllEquipment(settings?: ConnectAllEquipmentSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ConnectEquipment**
   *
   * _NINA.Sequencer_ */
  ConnectEquipment(settings?: ConnectEquipmentSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **CoolCamera**
   *
   * _NINA.Sequencer_ */
  CoolCamera(settings?: CoolCameraSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **DeepSkyObjectContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  DeepSkyObjectContainer(settings?: DeepSkyObjectContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **DewHeater**
   *
   * _NINA.Sequencer_ */
  DewHeater(settings?: DewHeaterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **DisableDomeSynchronization**
   *
   * _NINA.Sequencer_ */
  DisableDomeSynchronization(settings?: DisableDomeSynchronizationSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **Dither**
   *
   * _NINA.Sequencer_ */
  Dither(settings?: DitherSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **EnableDomeSynchronization**
   *
   * _NINA.Sequencer_ */
  EnableDomeSynchronization(settings?: EnableDomeSynchronizationSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **EndAreaContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  EndAreaContainer(settings?: EndAreaContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **ExternalScript**
   *
   * _NINA.Sequencer_ */
  ExternalScript(settings?: ExternalScriptSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **FindHome**
   *
   * _NINA.Sequencer_ */
  FindHome(settings?: FindHomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **FindHomeDome**
   *
   * _NINA.Sequencer_ */
  FindHomeDome(settings?: FindHomeDomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MessageBox**
   *
   * _NINA.Sequencer_ */
  MessageBox(settings?: MessageBoxSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveFocuserAbsolute**
   *
   * _NINA.Sequencer_ */
  MoveFocuserAbsolute(settings?: MoveFocuserAbsoluteSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveFocuserByTemperature**
   *
   * _NINA.Sequencer_ */
  MoveFocuserByTemperature(settings?: MoveFocuserByTemperatureSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveFocuserRelative**
   *
   * _NINA.Sequencer_ */
  MoveFocuserRelative(settings?: MoveFocuserRelativeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **MoveRotatorMechanical**
   *
   * _NINA.Sequencer_ */
  MoveRotatorMechanical(settings?: MoveRotatorMechanicalSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **OpenCover**
   *
   * _NINA.Sequencer_ */
  OpenCover(settings?: OpenCoverSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **OpenDomeShutter**
   *
   * _NINA.Sequencer_ */
  OpenDomeShutter(settings?: OpenDomeShutterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ParallelContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  ParallelContainer(settings?: ParallelContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **ParkDome**
   *
   * _NINA.Sequencer_ */
  ParkDome(settings?: ParkDomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **ParkScope**
   *
   * _NINA.Sequencer_ */
  ParkScope(settings?: ParkScopeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **RunAutofocus**
   *
   * _NINA.Sequencer_ */
  RunAutofocus(settings?: RunAutofocusSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SaveSequence**
   *
   * _NINA.Sequencer_ */
  SaveSequence(settings?: SaveSequenceSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SequenceRootContainer**
   *
   * _NINA.Sequencer_ */
  SequenceRootContainer(settings?: SequenceRootContainerSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SequentialContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  SequentialContainer(settings?: SequentialContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **SetBrightness**
   *
   * _NINA.Sequencer_ */
  SetBrightness(settings?: SetBrightnessSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetReadoutMode**
   *
   * _NINA.Sequencer_ */
  SetReadoutMode(settings?: SetReadoutModeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetSwitchValue**
   *
   * _NINA.Sequencer_ */
  SetSwitchValue(settings?: SetSwitchValueSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetTracking**
   *
   * _NINA.Sequencer_ */
  SetTracking(settings?: SetTrackingSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SetUSBLimit**
   *
   * _NINA.Sequencer_ */
  SetUSBLimit(settings?: SetUSBLimitSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SlewDomeAzimuth**
   *
   * _NINA.Sequencer_ */
  SlewDomeAzimuth(settings?: SlewDomeAzimuthSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SlewScopeToAltAz**
   *
   * _NINA.Sequencer_ */
  SlewScopeToAltAz(settings?: SlewScopeToAltAzSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SlewScopeToRaDec**
   *
   * _NINA.Sequencer_ */
  SlewScopeToRaDec(settings?: SlewScopeToRaDecSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SolveAndRotate**
   *
   * _NINA.Sequencer_ */
  SolveAndRotate(settings?: SolveAndRotateSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SolveAndSync**
   *
   * _NINA.Sequencer_ */
  SolveAndSync(settings?: SolveAndSyncSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **StartAreaContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  StartAreaContainer(settings?: StartAreaContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **StartGuiding**
   *
   * _NINA.Sequencer_ */
  StartGuiding(settings?: StartGuidingSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **StopGuiding**
   *
   * _NINA.Sequencer_ */
  StopGuiding(settings?: StopGuidingSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SwitchFilter**
   *
   * _NINA.Sequencer_ */
  SwitchFilter(settings?: SwitchFilterSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **SynchronizeDome**
   *
   * _NINA.Sequencer_ */
  SynchronizeDome(settings?: SynchronizeDomeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **TakeExposure**
   *
   * _NINA.Sequencer_ */
  TakeExposure(settings?: TakeExposureSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **TakeSubframeExposure**
   *
   * _NINA.Sequencer_ */
  TakeSubframeExposure(settings?: TakeSubframeExposureSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **TargetAreaContainer**
   *
   * The function has the instructions inside.
   *
   * _NINA.Sequencer_ */
  TargetAreaContainer(settings?: TargetAreaContainerSettings | (() => any), run?: () => any): Promise<"FINISHED" | "SKIPPED">;
  /** **ToggleLight**
   *
   * _NINA.Sequencer_ */
  ToggleLight(settings?: ToggleLightSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **UnparkScope**
   *
   * _NINA.Sequencer_ */
  UnparkScope(settings?: UnparkScopeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForAltitude**
   *
   * _NINA.Sequencer_ */
  WaitForAltitude(settings?: WaitForAltitudeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForMoonAltitude**
   *
   * _NINA.Sequencer_ */
  WaitForMoonAltitude(settings?: WaitForMoonAltitudeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForSunAltitude**
   *
   * _NINA.Sequencer_ */
  WaitForSunAltitude(settings?: WaitForSunAltitudeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForTime**
   *
   * _NINA.Sequencer_ */
  WaitForTime(settings?: WaitForTimeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitForTimeSpan**
   *
   * _NINA.Sequencer_ */
  WaitForTimeSpan(settings?: WaitForTimeSpanSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitUntilAboveHorizon**
   *
   * _NINA.Sequencer_ */
  WaitUntilAboveHorizon(settings?: WaitUntilAboveHorizonSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WaitUntilSafe**
   *
   * _NINA.Sequencer_ */
  WaitUntilSafe(settings?: WaitUntilSafeSettings): Promise<"FINISHED" | "SKIPPED">;
  /** **WarmCamera**
   *
   * _NINA.Sequencer_ */
  WarmCamera(settings?: WarmCameraSettings): Promise<"FINISHED" | "SKIPPED">;
}
interface Conditions_NinaJsNeighbor {
}
interface When_NinaJsNeighbor {
}
interface Triggers_NinaJsNeighbor {
}
interface From_NinaJsNeighbor {
  triggers: Triggers_NinaJsNeighbor;
  conditions: Conditions_NinaJsNeighbor;
  when: When_NinaJsNeighbor;
  /** **NeighborNote**
   *
   * _NinaJsNeighbor_ */
  NeighborNote(settings?: NeighborNoteSettings): Promise<"FINISHED" | "SKIPPED">;
}
interface Conditions_Test {
}
interface When_Test {
}
interface Triggers_Test {
}
interface From_Test {
  triggers: Triggers_Test;
  conditions: Conditions_Test;
  when: When_Test;
  /** **TakeExposure**
   *
   * _Test_ */
  TakeExposure(settings?: TakeExposureSettings2): Promise<"FINISHED" | "SKIPPED">;
}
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
type InstructionErrorBehavior = "ContinueOnError" | "SkipInstructionSetOnError" | "AbortOnError" | "SkipToSequenceEndInstructions" | (number & {});
interface AnnotationSettings {
  Text?: string;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface InputCoordinates {
  RAHours?: number;
  RAMinutes?: number;
  RASeconds?: number;
  NegativeDec?: boolean;
  DecDegrees?: number;
  DecMinutes?: number;
  DecSeconds?: number;
}
interface CenterSettings {
  /** Starts as `false`. */
  Inherited?: boolean;
  Coordinates?: InputCoordinates;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface CenterAndRotateSettings {
  /** Starts as `0`. */
  PositionAngle?: number;
  /** Starts as `false`. */
  Inherited?: boolean;
  Coordinates?: InputCoordinates;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface CloseCoverSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface CloseDomeShutterSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface ConnectAllEquipmentSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface ConnectEquipmentSettings {
  /** Starts as `"Camera"`. */
  SelectedDevice?: "Camera" | "Filter Wheel" | "Focuser" | "Rotator" | "Mount" | "Guider" | "Switch" | "Flat Panel" | "Weather" | "Dome" | "Safety Monitor" | (string & {});
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface CoolCameraSettings {
  /** Starts as `0`. */
  Temperature?: number;
  /** Starts as `0`. */
  Duration?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface InputTarget {
  Expanded?: boolean;
  TargetName?: string;
  PositionAngle?: number;
  InputCoordinates?: InputCoordinates;
}
interface DeepSkyObjectContainerSettings {
  Target?: InputTarget;
  /** Starts as `false`. */
  ExposureInfoListExpanded?: boolean;
  ExposureInfoList?: (any)[];
  Name?: string;
  /** Starts as `true`. */
  IsExpanded?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface DewHeaterSettings {
  /** Starts as `false`. */
  OnOff?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface DisableDomeSynchronizationSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface DitherSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface EnableDomeSynchronizationSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface EndAreaContainerSettings {
  Name?: string;
  /** Starts as `true`. */
  IsExpanded?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface ExternalScriptSettings {
  Script?: string;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface FindHomeSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface FindHomeDomeSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface MessageBoxSettings {
  Text?: string;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface MoveFocuserAbsoluteSettings {
  /** Starts as `0`. */
  Position?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface MoveFocuserByTemperatureSettings {
  /** Starts as `1`. */
  Slope?: number;
  /** Starts as `true`. */
  Absolute?: boolean;
  /** Starts as `0`. */
  Intercept?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface MoveFocuserRelativeSettings {
  /** Starts as `0`. */
  RelativePosition?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface MoveRotatorMechanicalSettings {
  /** Starts as `0`. */
  MechanicalPosition?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface NeighborNoteSettings {
  Text?: string;
  /** Starts as `0`. */
  Seconds?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface OpenCoverSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface OpenDomeShutterSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface ParallelContainerSettings {
  Name?: string;
  /** Starts as `true`. */
  IsExpanded?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface ParkDomeSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface ParkScopeSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface RunAutofocusSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SaveSequenceSettings {
  FilePath?: string;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SequenceRootContainerSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SequentialContainerSettings {
  Name?: string;
  /** Starts as `true`. */
  IsExpanded?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SetBrightnessSettings {
  /** Starts as `0`. */
  Brightness?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SetReadoutModeSettings {
  /** Starts as `0`. */
  Mode?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SetSwitchValueSettings {
  /** The switch by its name, instead of SwitchIndex. The names are known while the device is connected. */
  Switch?: (string & {});
  /** Starts as `0`. */
  Value?: number;
  /** Starts as `0`. */
  SwitchIndex?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
type TrackingMode = "Sidereal" | "Lunar" | "Solar" | "King" | "Custom" | "Stopped" | (number & {});
interface SetTrackingSettings {
  /** Starts as `"Sidereal"`. */
  TrackingMode?: TrackingMode;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SetUSBLimitSettings {
  /** Starts as `0`. */
  USBLimit?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SlewDomeAzimuthSettings {
  /** Starts as `0`. */
  AzimuthDegrees?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface InputTopocentricCoordinates {
  AzDegrees?: number;
  AzMinutes?: number;
  AzSeconds?: number;
  AltDegrees?: number;
  AltMinutes?: number;
  AltSeconds?: number;
}
interface SlewScopeToAltAzSettings {
  Coordinates?: InputTopocentricCoordinates;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SlewScopeToRaDecSettings {
  /** Starts as `false`. */
  Inherited?: boolean;
  Coordinates?: InputCoordinates;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SolveAndRotateSettings {
  /** Starts as `false`. */
  Inherited?: boolean;
  /** Starts as `0`. */
  PositionAngle?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SolveAndSyncSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface StartAreaContainerSettings {
  Name?: string;
  /** Starts as `true`. */
  IsExpanded?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface StartGuidingSettings {
  /** Starts as `false`. */
  ForceCalibration?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface StopGuidingSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SwitchFilterSettings {
  Filter?: "L" | "Ha" | (string & {});
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface SynchronizeDomeSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface TakeExposureSettings {
  /** Starts as `0`. */
  ExposureTime?: number;
  /** Starts as `-1`. */
  Gain?: number;
  /** Starts as `-1`. */
  Offset?: number;
  Binning?: { X: number; Y: number };
  /** Starts as `"LIGHT"`. */
  ImageType?: "LIGHT" | "FLAT" | "DARK" | "BIAS" | "SNAPSHOT" | (string & {});
  /** Starts as `0`. */
  ExposureCount?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface TakeSubframeExposureSettings {
  /** Starts as `1`. */
  ROI?: number;
  /** Starts as `0`. */
  ExposureTime?: number;
  /** Starts as `-1`. */
  Gain?: number;
  /** Starts as `-1`. */
  Offset?: number;
  Binning?: { X: number; Y: number };
  /** Starts as `"LIGHT"`. */
  ImageType?: "LIGHT" | "FLAT" | "DARK" | "BIAS" | "SNAPSHOT" | (string & {});
  /** Starts as `0`. */
  ExposureCount?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface TargetAreaContainerSettings {
  Name?: string;
  /** Starts as `true`. */
  IsExpanded?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface ToggleLightSettings {
  /** Starts as `false`. */
  OnOff?: boolean;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface UnparkScopeSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
type ComparisonOperatorEnum = "EQUALS" | "LESS_THAN" | "LESS_THAN_OR_EQUAL" | "GREATER_THAN" | "GREATER_THAN_OR_EQUAL" | "NOT_EQUAL" | (number & {});
interface WaitLoopData {
  Coordinates?: InputCoordinates;
  Offset?: number;
  Comparator?: ComparisonOperatorEnum;
}
interface WaitForAltitudeSettings {
  /** Starts as `">"`. */
  AboveOrBelow?: string;
  /** Starts as `false`. */
  HasDsoParent?: boolean;
  Data?: WaitLoopData;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface WaitForMoonAltitudeSettings {
  Data?: WaitLoopData;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface WaitForSunAltitudeSettings {
  Data?: WaitLoopData;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface WaitForTimeSettings {
  /** Starts as `0`. */
  Hours?: number;
  /** Starts as `0`. */
  Minutes?: number;
  /** Starts as `0`. */
  MinutesOffset?: number;
  /** Starts as `0`. */
  Seconds?: number;
  SelectedProvider?: string;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface WaitForTimeSpanSettings {
  /** Starts as `1`. */
  Time?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface WaitUntilAboveHorizonSettings {
  /** Starts as `false`. */
  HasDsoParent?: boolean;
  Data?: WaitLoopData;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface WaitUntilSafeSettings {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface WarmCameraSettings {
  /** Starts as `0`. */
  Duration?: number;
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
interface CenterAfterDriftTriggerSettings {
  Coordinates?: InputCoordinates;
  /** Starts as `10`. */
  DistanceArcMinutes?: number;
  /** Starts as `1`. */
  AfterExposures?: number;
}
interface DitherAfterExposuresSettings {
  /** Starts as `1`. */
  AfterExposures?: number;
}
interface MeridianFlipTriggerSettings {

}
interface ReconnectOnDownloadFailureSettings {

}
interface ReconnectTriggerSettings {
  /** Starts as `"Camera"`. */
  SelectedDevice?: string;
}
interface SynchronizeDomeTriggerSettings {

}
interface AboveHorizonConditionSettings {
  /** Starts as `false`. */
  HasDsoParent?: boolean;
  Data?: WaitLoopData;
}
interface AltitudeConditionSettings {
  /** Starts as `false`. */
  HasDsoParent?: boolean;
  Data?: WaitLoopData;
}
interface LoopConditionSettings {
  /** Starts as `0`. */
  CompletedIterations?: number;
  /** Starts as `2`. */
  Iterations?: number;
}
interface LoopWhileUnsafeSettings {

}
interface MoonAltitudeConditionSettings {
  Data?: WaitLoopData;
}
interface MoonIlluminationConditionSettings {
  /** Starts as `0`. */
  UserMoonIllumination?: number;
  /** Starts as `"GREATER_THAN"`. */
  Comparator?: ComparisonOperatorEnum;
}
interface SafetyMonitorConditionSettings {

}
interface SunAltitudeConditionSettings {
  Data?: WaitLoopData;
}
interface TimeConditionSettings {
  /** Starts as `0`. */
  Hours?: number;
  /** Starts as `0`. */
  Minutes?: number;
  /** Starts as `0`. */
  MinutesOffset?: number;
  /** Starts as `0`. */
  Seconds?: number;
  SelectedProvider?: string;
}
interface TimeSpanConditionSettings {
  /** Starts as `0`. */
  Hours?: number;
  /** Starts as `1`. */
  Minutes?: number;
  /** Starts as `0`. */
  Seconds?: number;
}
interface TakeExposureSettings2 {
  /** Starts as `"ContinueOnError"`. */
  ErrorBehavior?: InstructionErrorBehavior;
  /** Starts as `1`. */
  Attempts?: number;
}
/** Loads one of Node's modules that exist here: fs, fs/promises or path. Your own files come in with `include`. */
declare function require(module: "fs" | "node:fs"): typeof import("fs");
declare function require(module: "fs/promises" | "node:fs/promises"): typeof import("fs/promises");
declare function require(module: "path" | "node:path"): typeof import("path");
type BufferEncoding = "utf8" | "utf-8" | "utf16le" | "latin1" | "base64" | "hex";
interface Buffer extends Uint8Array { toString(encoding?: BufferEncoding): string }
declare const Buffer: { from(data: string, encoding?: BufferEncoding): Buffer; from(data: ArrayBuffer | ArrayLike<number>): Buffer };
type FileData = string | Uint8Array | ArrayBuffer;
type WriteOptions = BufferEncoding | { encoding?: BufferEncoding; /** `a` adds at the end, `wx` fails if the file exists. */ flag?: "w" | "a" | "wx" | "ax" };
interface Stats { size: number; mtime: Date; mtimeMs: number; birthtime: Date; birthtimeMs: number; isFile(): boolean; isDirectory(): boolean }
interface Dirent { name: string; isFile(): boolean; isDirectory(): boolean }
/** Files, as in Node. A path that is not complete starts at the folder of the main script. File access must be turned on in the plugin's options. */
declare module "fs" {
  export const promises: typeof import("fs/promises");
  export function readFileSync(path: string, options: BufferEncoding | { encoding: BufferEncoding }): string;
  export function readFileSync(path: string): Buffer;
  export function writeFileSync(path: string, data: FileData, options?: WriteOptions): void;
  export function appendFileSync(path: string, data: FileData, options?: WriteOptions): void;
  export function existsSync(path: string): boolean;
  export function statSync(path: string): Stats;
  export function readdirSync(path: string, options: { withFileTypes: true; recursive?: boolean }): Dirent[];
  export function readdirSync(path: string, options?: { recursive?: boolean }): string[];
  export function mkdirSync(path: string, options?: { recursive?: boolean }): void;
  export function unlinkSync(path: string): void;
  export function rmdirSync(path: string): void;
  export function renameSync(from: string, to: string): void;
  export function copyFileSync(from: string, to: string): void;
  const all: typeof import("fs"); export default all;
}
declare module "fs/promises" {
  export function readFile(path: string, options: BufferEncoding | { encoding: BufferEncoding }): Promise<string>;
  export function readFile(path: string): Promise<Buffer>;
  export function writeFile(path: string, data: FileData, options?: WriteOptions): Promise<void>;
  export function appendFile(path: string, data: FileData, options?: WriteOptions): Promise<void>;
  export function access(path: string): Promise<void>;
  export function stat(path: string): Promise<Stats>;
  export function readdir(path: string, options: { withFileTypes: true; recursive?: boolean }): Promise<Dirent[]>;
  export function readdir(path: string, options?: { recursive?: boolean }): Promise<string[]>;
  export function mkdir(path: string, options?: { recursive?: boolean }): Promise<void>;
  export function unlink(path: string): Promise<void>;
  export function rmdir(path: string): Promise<void>;
  export function rename(from: string, to: string): Promise<void>;
  export function copyFile(from: string, to: string): Promise<void>;
  const all: typeof import("fs/promises"); export default all;
}
declare module "path" {
  export const sep: string;
  export function join(...parts: string[]): string; export function resolve(...parts: string[]): string; export function normalize(path: string): string; export function isAbsolute(path: string): boolean;
  export function basename(path: string, ending?: string): string; export function dirname(path: string): string; export function extname(path: string): string;
  const all: typeof import("path"); export default all;
}
declare module "node:fs" { export * from "fs"; export { default } from "fs"; }
declare module "node:fs/promises" { export * from "fs/promises"; export { default } from "fs/promises"; }
declare module "node:path" { export * from "path"; export { default } from "path"; }
type HeadersInit = Headers | Record<string, string> | [string, string][];
interface Headers { get(name: string): string | null; has(name: string): boolean; set(name: string, value: string): void; append(name: string, value: string): void; delete(name: string): void; forEach(f: (value: string, name: string) => void): void; entries(): IterableIterator<[string, string]>; keys(): IterableIterator<string>; values(): IterableIterator<string>; [Symbol.iterator](): IterableIterator<[string, string]> }
declare const Headers: { new(init?: HeadersInit): Headers };
interface URLSearchParams { get(name: string): string | null; getAll(name: string): string[]; has(name: string): boolean; set(name: string, value: string): void; append(name: string, value: string): void; delete(name: string): void; toString(): string; [Symbol.iterator](): IterableIterator<[string, string]> }
declare const URLSearchParams: { new(init?: string | Record<string, any> | [string, any][]): URLSearchParams };
interface AbortSignal { readonly timeout: number }
/** Only a time limit for `fetch` exists here: `signal: AbortSignal.timeout(5000)`. */
declare const AbortSignal: { timeout(milliseconds: number): AbortSignal };
interface Response { /** True for a status from 200 to 299. */ readonly ok: boolean; readonly status: number; readonly statusText: string; readonly url: string; readonly headers: Headers; text(): Promise<string>; json(): Promise<any>; arrayBuffer(): Promise<ArrayBuffer>; bytes(): Promise<Uint8Array> }
/**
 * Asks a web address, as in a browser. Network access must be turned on in the plugin's options. Gives up after five minutes, or after the time in `signal`.
 * ```
 * const answer = await fetch("https://example.com/status");
 * if (answer.ok) nina.log(await answer.json());
 * ```
 */
declare function fetch(url: string, options?: { method?: string; headers?: HeadersInit; body?: string | Uint8Array | ArrayBuffer | URLSearchParams | null; signal?: AbortSignal }): Promise<Response>;
