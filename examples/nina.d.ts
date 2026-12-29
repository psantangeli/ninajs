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
   * _NINA.Sequencer_ */
  DeepSkyObjectContainer(settings?: DeepSkyObjectContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  EndAreaContainer(settings?: EndAreaContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  ParallelContainer(settings?: ParallelContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  SequentialContainer(settings?: SequentialContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  StartAreaContainer(settings?: StartAreaContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  TargetAreaContainer(settings?: TargetAreaContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  CenterAfterDriftTrigger(settings?: CenterAfterDriftTriggerSettings): NinaTrigger;
  /** **DitherAfterExposures**
   *
   * _NINA.Sequencer_ */
  DitherAfterExposures(settings?: DitherAfterExposuresSettings): NinaTrigger;
  /** **MeridianFlipTrigger**
   *
   * _NINA.Sequencer_ */
  MeridianFlipTrigger(settings?: MeridianFlipTriggerSettings): NinaTrigger;
  /** **ReconnectOnDownloadFailure**
   *
   * _NINA.Sequencer_ */
  ReconnectOnDownloadFailure(settings?: ReconnectOnDownloadFailureSettings): NinaTrigger;
  /** **ReconnectTrigger**
   *
   * _NINA.Sequencer_ */
  ReconnectTrigger(settings?: ReconnectTriggerSettings): NinaTrigger;
  /** **SynchronizeDomeTrigger**
   *
   * _NINA.Sequencer_ */
  SynchronizeDomeTrigger(settings?: SynchronizeDomeTriggerSettings): NinaTrigger;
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
   * _NINA.Sequencer_ */
  CenterAfterDriftTrigger(settings?: CenterAfterDriftTriggerSettings): NinaTrigger;
  /** **DitherAfterExposures**
   *
   * _NINA.Sequencer_ */
  DitherAfterExposures(settings?: DitherAfterExposuresSettings): NinaTrigger;
  /** **MeridianFlipTrigger**
   *
   * _NINA.Sequencer_ */
  MeridianFlipTrigger(settings?: MeridianFlipTriggerSettings): NinaTrigger;
  /** **ReconnectOnDownloadFailure**
   *
   * _NINA.Sequencer_ */
  ReconnectOnDownloadFailure(settings?: ReconnectOnDownloadFailureSettings): NinaTrigger;
  /** **ReconnectTrigger**
   *
   * _NINA.Sequencer_ */
  ReconnectTrigger(settings?: ReconnectTriggerSettings): NinaTrigger;
  /** **SynchronizeDomeTrigger**
   *
   * _NINA.Sequencer_ */
  SynchronizeDomeTrigger(settings?: SynchronizeDomeTriggerSettings): NinaTrigger;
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
   * _NINA.Sequencer_ */
  DeepSkyObjectContainer(settings?: DeepSkyObjectContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  EndAreaContainer(settings?: EndAreaContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  ParallelContainer(settings?: ParallelContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  SequentialContainer(settings?: SequentialContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  StartAreaContainer(settings?: StartAreaContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
   * _NINA.Sequencer_ */
  TargetAreaContainer(settings?: TargetAreaContainerSettings): Promise<"FINISHED" | "SKIPPED">;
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
  Name?: string;
  /** Starts as `true`. */
  IsExpanded?: boolean;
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
  Filter?: (string & {});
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
