using System.IO;
using System.Collections.Concurrent;
using System.Reflection;
using NINA.Core.Model;
using NINA.Core.Enum;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Utility;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Trigger.Guider;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NinaJs; using NinaJsNeighbor;

if (args.Length > 0) { MakeFiles(args[0]); MakeRigProfile(args[0], "flip-test"); MakeRigProfile(args[0], "autofocus-test"); MakeRigProfile(args[0], "blocks-test"); MakeRigProfile(args[0], "pause-test"); return; }

// Real NINA 3.2 sequencer and instructions; only the equipment behind them is faked.
var ev = new ConcurrentQueue<string>();
var hist = new List<NINA.WPF.Base.Model.ImageHistoryPoint>();
var history = Fake.Make<IImageHistoryVM>((m, a) => m switch { "get_ImageHistory" => Hist(m), "get_AutoFocusPoints" => Activator.CreateInstance(typeof(IImageHistoryVM).GetProperty("AutoFocusPoints")!.PropertyType), "Add" => Do(() => hist.Add(new NINA.WPF.Base.Model.ImageHistoryPoint(hist.Count + 1, null, "LIGHT"))), _ => null });
object? Do(Action x) { x(); return null; }
object Hist(string _) => typeof(IImageHistoryVM).GetProperty("ImageHistory")!.PropertyType.IsInstanceOfType(hist) ? hist : Activator.CreateInstance(typeof(NINA.Core.Utility.AsyncObservableCollection<>).MakeGenericType(typeof(NINA.WPF.Base.Model.ImageHistoryPoint)), hist)!;
var failNext = false; var exposureMs = 50;
var camera = Fake.Make<ICameraMediator>((m, a) => m == "GetInfo" ? new CameraInfo { Connected = true, CanSetTemperature = true } : null);
var imaging = Fake.Make<IImagingMediator>((m, a) => m == "CaptureImage" && ((CaptureSequence)a![0]!).ImageType == "FLAT" ? Flat((CaptureSequence)a[0]!) : m == "PrepareImage" ? Task.FromResult(Fake.Make<NINA.Image.Interfaces.IRenderedImage>((_, _) => null)) : m == "CaptureImage" ? Capture((CaptureSequence)a![0]!, (CancellationToken)a[1]!) : null);
// A panel that gives 10000 counts per second
Task<NINA.Image.Interfaces.IExposureData> Flat(CaptureSequence s) {
    ev.Enqueue(FormattableString.Invariant($"flat {s.ExposureTime:0.##}s {s.FilterType?.Name} gain {s.Gain} bin {s.Binning.X}"));
    var stat = Fake.Make<NINA.Image.Interfaces.IImageStatistics>((m, _) => m == "get_Mean" ? 10000 * s.ExposureTime : null); var md = new NINA.Image.ImageData.ImageMetaData();
    var data = Fake.Make<NINA.Image.Interfaces.IImageData>((m, _) => m switch { "get_Statistics" => new Nito.AsyncEx.AsyncLazy<NINA.Image.Interfaces.IImageStatistics>(() => Task.FromResult(stat)), "get_MetaData" => md, "get_Properties" => new NINA.Image.ImageData.ImageProperties(10, 10, 16, false, 0, 0), _ => null });
    return Task.FromResult(Fake.Make<NINA.Image.Interfaces.IExposureData>((m, _) => m switch { "get_BitDepth" => 16, "get_MetaData" => md, "ToImageData" => Task.FromResult(data), _ => null }));
}
async Task<NINA.Image.Interfaces.IExposureData> Capture(CaptureSequence s, CancellationToken t) {
    ev.Enqueue($"expose {s.ExposureTime}s"); await Task.Delay(exposureMs, t); if (failNext) { failNext = false; throw new Exception("camera lost"); }
    var md = new NINA.Image.ImageData.ImageMetaData(); return Fake.Make<NINA.Image.Interfaces.IExposureData>((m, a) => m == "get_MetaData" ? md : m == "ToImageData" ? Task.FromException<NINA.Image.Interfaces.IImageData>(new Exception("no image in test")) : null);
}
var guider = Fake.Make<IGuiderMediator>((m, a) => m == "GetInfo" ? new GuiderInfo { Connected = true } : m == "Dither" ? Dither() : null);
Task<bool> Dither() { ev.Enqueue("dither"); return Task.FromResult(true); }
var filters = new NINA.Core.Utility.ObserveAllCollection<NINA.Core.Model.Equipment.FilterInfo>(new[] { new NINA.Core.Model.Equipment.FilterInfo("L", 0, 0), new NINA.Core.Model.Equipment.FilterInfo("Ha", 0, 1) });
var wheel = Fake.Make<IFilterWheelMediator>((m, a) => m == "GetInfo" ? new NINA.Equipment.Equipment.MyFilterWheel.FilterWheelInfo { Connected = true } : m == "ChangeFilter" ? Filter((NINA.Core.Model.Equipment.FilterInfo)a![0]!) : null);
Task<NINA.Core.Model.Equipment.FilterInfo> Filter(NINA.Core.Model.Equipment.FilterInfo f) { ev.Enqueue("filter " + f.Name); return Task.FromResult(f); }
var panel = new NINA.Equipment.Equipment.MyFlatDevice.FlatDeviceInfo { Connected = true, SupportsOpenClose = true, SupportsOnOff = true, MinBrightness = 0, MaxBrightness = 100 };
object? Panel(string m, object?[]? a) {
    switch (m) {
        case "GetInfo": return panel;
        case "SetBrightness": ev.Enqueue("brightness " + a![0]); panel.Brightness = Convert.ToInt32(a[0]); break;
        case "ToggleLight": ev.Enqueue("light " + a![0]); panel.LightOn = (bool)a[0]!; break;
        case "OpenCover" or "CloseCover": ev.Enqueue(m); panel.CoverState = m == "OpenCover" ? NINA.Equipment.Interfaces.CoverState.Open : NINA.Equipment.Interfaces.CoverState.Closed; break;
        default: return null;
    }
    return Task.CompletedTask;
}
var cover = Fake.Make<IFlatDeviceMediator>(Panel);
var saved = Directory.CreateTempSubdirectory().FullName;
var profile = Fake.Make<IProfileService>((m, a) => m == "get_ActiveProfile" ? Fake.Make<IProfile>((m2, _) => m2 == "get_ImageFileSettings" ? Fake.Make<IImageFileSettings>((m3, _) => m3 == "get_FilePath" ? "C:\\" : null) : m2 == "get_FilterWheelSettings" ? Fake.Make<IFilterWheelSettings>((m3, _) => m3 == "get_FilterWheelFilters" ? filters : null) : m2 == "get_SequenceSettings" ? Fake.Make<ISequenceSettings>((m3, _) => m3 == "get_SequencerTemplatesFolder" ? Path.Combine(saved, "templates") : m3 == "get_SequencerTargetsFolder" ? Path.Combine(saved, "targets") : null) : null)
    : m == "get_Profiles" ? new NINA.Core.Utility.AsyncObservableCollection<NINA.Profile.ProfileMeta>(new[] { new NINA.Profile.ProfileMeta { Name = "Thirteen", Id = Guid.Parse("11111111-1111-1111-1111-111111111111") }, new NINA.Profile.ProfileMeta { Name = "Travel", Id = Guid.Parse("22222222-2222-2222-2222-222222222222") } }) : null);
var saver = Fake.Make<IImageSaveMediator>((_, _) => null);

// Named out of order and one name twice, as a real device may have them
string[]? switchNames = null; // null: not connected
System.Collections.ObjectModel.ReadOnlyCollection<NINA.Equipment.Interfaces.IWritableSwitch>? switchList = null;
void Device(params string[]? names) { switchNames = names; switchList = names == null ? null : new(names.Select((n, i) => Fake.Make<NINA.Equipment.Interfaces.IWritableSwitch>((m, _) => m switch { "get_Name" => n, "get_Id" => (short)(i + 5), "get_Maximum" => 12.0, "Equals" => null, _ => null })).ToList()); }
var switches = Fake.Make<ISwitchMediator>((m, a) => m == "GetInfo" ? new NINA.Equipment.Equipment.MySwitch.SwitchInfo { Connected = switchNames != null, WritableSwitches = switchList } : m == "SetSwitchValue" ? Do(() => ev.Enqueue(FormattableString.Invariant($"switch {a![0]} = {a[1]}"))) ?? Task.CompletedTask : null);
string? selected = "M 42"; // in the planetarium program
var stars = Fake.Make<NINA.Equipment.Interfaces.IPlanetariumFactory>((_, _) => Fake.Make<NINA.Equipment.Interfaces.IPlanetarium>((m, _) => m switch { "get_Name" => "Stars", "GetTarget" => selected == null ? Task.FromException<NINA.Astrometry.DeepSkyObject>(new NINA.Equipment.Exceptions.PlanetariumObjectNotSelectedException()) : Task.FromResult(new NINA.Astrometry.DeepSkyObject(selected, new NINA.Astrometry.Coordinates(NINA.Astrometry.Angle.ByHours(5.5), NINA.Astrometry.Angle.ByDegree(-5.25), NINA.Astrometry.Epoch.J2000), null)), _ => null }));
var items = new ISequenceItem[] { new TakeExposure(profile, camera, imaging, saver, history), new WaitForTimeSpan(), new Other.TakeExposure(), new NeighborNote(), new ScriptContainer(profile), new Where(), new Slew(), new CopyStart(), new NINA.Sequencer.SequenceItem.Switch.SetSwitchValue(switches),
    new NINA.Sequencer.SequenceItem.Guider.Dither(guider, profile), new OnceOnly(), new Pick(), new SequentialContainer(), new StartAreaContainer(), new TargetAreaContainer(), new EndAreaContainer(), new SequenceRootContainer(),
    new DeepSkyObjectContainer(profile, Fake.Make<NINA.Astrometry.Interfaces.INighttimeCalculator>((_, _) => null), null!, null!, stars, camera, Fake.Make<IFilterWheelMediator>((m, _) => m == "GetInfo" ? new NINA.Equipment.Equipment.MyFilterWheel.FilterWheelInfo() : null)),
   new NINA.Sequencer.SequenceItem.FlatDevice.AutoExposureFlat(profile, camera, imaging, saver, history, wheel, cover), new SmartExposure(profile, camera, imaging, saver, history, wheel, guider), new TakeManyExposures(profile, camera, imaging, saver, history),
    new NINA.Sequencer.SequenceItem.FlatDevice.TrainedFlatExposure(profile, camera, imaging, saver, history, wheel, cover) };
var trig = new ISequenceTrigger[] { new DitherAfterExposures(guider, history, profile), new WhenLost(), new OwnFlip(), new DIYTrigger(), new NINA.Sequencer.Trigger.Autofocus.AutofocusAfterTimeTrigger(profile, history, camera, wheel, Fake.Make<IFocuserMediator>((m, _) => m == "GetInfo" ? new NINA.Equipment.Equipment.MyFocuser.FocuserInfo { Connected = true } : null), null!) };
var conds = new ISequenceCondition[] { new LoopCondition(), new TimeSpanCondition(), new StopAfter(), new Gate(), new AltitudeCondition(profile), new AboveHorizonCondition(profile) };
var trace = Where.Seen; OwnFlip.Ran = x => ev.Enqueue(x);
// What scripts can read. The camera cools by one degree each time it is asked.
var cold = 0.0; var asked = 0;
var point = new NINA.Equipment.Equipment.MyTelescope.TelescopeInfo { Connected = true, Altitude = 45.5, SideOfPier = NINA.Core.Enum.PierSide.pierWest, TrackingRate = new NINA.Equipment.Interfaces.TrackingRate { TrackingMode = NINA.Equipment.Interfaces.TrackingMode.Lunar }, PrimaryAxisRates = [(0.5, 4)], Coordinates = new NINA.Astrometry.Coordinates(NINA.Astrometry.Angle.ByHours(5.5), NINA.Astrometry.Angle.ByDegree(-5.25), NINA.Astrometry.Epoch.J2000) };
var live = new Live { Patience = TimeSpan.FromSeconds(1.5), History = () => history, Devices = new() {
    ["camera"] = () => { asked++; return new CameraInfo { Connected = true, Name = "Cam", Temperature = cold--, CoolerPower = double.NaN, ExposureEndTime = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc) }; }, ["mount"] = () => point, ["focuser"] = () => new NINA.Equipment.Equipment.MyFocuser.FocuserInfo { Connected = false }, ["rotator"] = () => new NINA.Equipment.Equipment.MyRotator.RotatorInfo { Connected = true, Position = 12.3f },
    ["filterWheel"] = () => new NINA.Equipment.Equipment.MyFilterWheel.FilterWheelInfo { Connected = true, SelectedFilter = filters[1] }, ["guider"] = () => new GuiderInfo { Connected = true, RMSError = new(0.5, 0.25, 1, 1, 0.75, 2) },
    ["switches"] = () => switches.GetInfo() } };
/// Fills in the history as NINA does when an image has been analysed and saved
void Finish(NINA.WPF.Base.Model.ImageHistoryPoint p, double hfr, int count) => p.PopulateProperties(new ImageSavedEventArgs { StarDetectionAnalysis = Fake.Make<NINA.Image.Interfaces.IStarDetectionAnalysis>((m, _) => m == "get_HFR" ? hfr : m == "get_DetectedStars" ? count : null), Filter = "Ha", Duration = 60, PathToImage = new Uri(@"C:\img\a.fits"), MetaData = new NINA.Image.ImageData.ImageMetaData() });
var catalog = new Catalog(items, trig, conds, profile) { Live = live, Factory = new Elements(items, trig, conds) };
int failed = 0;
// Earth's rotation offset normally comes from NINA's database, which the test does not have
typeof(NINA.Astrometry.AstroUtil).GetField("DeltaUTReference", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, DateTime.UtcNow.Date);
foreach (var f in new[] { "DeltaUTToday", "DeltaUTYesterday", "DeltaUTTomorrow" }) typeof(NINA.Astrometry.AstroUtil).GetField(f, BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0.01);
if (Environment.GetEnvironmentVariable("TYPES") is { Length: > 0 } types) {
    // As many real NINA elements as can be made with fake services
    object? Make(Type t) { try { var c = t.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First(); return c.Invoke(c.GetParameters().Select(p => p.ParameterType.IsInterface ? typeof(Fake).GetMethod("Make")!.MakeGenericMethod(p.ParameterType).Invoke(null, new object[] { (Func<string, object?[]?, object?>)((_, _) => null) }) : null).ToArray()); } catch { return null; } }
    var all = typeof(TakeExposure).Assembly.GetTypes().Where(t => t.IsPublic && !t.IsAbstract && t.IsDefined(typeof(System.ComponentModel.Composition.ExportAttribute), false)).Select(Make).Where(x => x != null).ToList();
    var c = new Catalog(all.OfType<ISequenceItem>().Append(new Other.TakeExposure()).Append(new NeighborNote()), all.OfType<ISequenceTrigger>().Where(t => t is not DitherAfterExposures).Append(trig[0]), all.OfType<ISequenceCondition>(), profile);
    File.WriteAllText(types, c.Types()); Console.WriteLine($"{all.Count} elements");
    // Every setting of every element must be accepted back as NINA itself would write it
    int set = 0, bad = 0; var plain = new Newtonsoft.Json.JsonSerializer { ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore };
    foreach (var e in all.OfType<NINA.Sequencer.ISequenceEntity>()) foreach (var p in e.GetType().GetProperties().Where(p => p.CanWrite && p.IsDefined(typeof(Newtonsoft.Json.JsonPropertyAttribute), true) && p.Name != "Parent" && !p.Name.StartsWith("Deprecated"))) {
        object? v; try { v = p.GetValue(e); } catch { continue; } if (v == null || v is NINA.Sequencer.ISequenceEntity || v is System.Collections.IEnumerable and not string) continue;
        string j = ""; try { j = new Newtonsoft.Json.Linq.JObject(new Newtonsoft.Json.Linq.JProperty(p.Name, v is NINA.Sequencer.Utility.DateTimeProvider.IDateTimeProvider d ? d.GetType().Name.Replace("Provider", "") : Newtonsoft.Json.Linq.JToken.FromObject(v, plain))).ToString(Newtonsoft.Json.Formatting.None);
            if (e is ISequenceItem) c.Item("NINA.Sequencer:" + e.GetType().Name, j); else if (e is ISequenceTrigger) c.Trigger("NINA.Sequencer:" + e.GetType().Name, j); else c.Condition("NINA.Sequencer:" + e.GetType().Name, j); set++; }
        catch (Exception x) { bad++; Console.WriteLine($"SETTING {e.GetType().Name}.{p.Name}: {x.GetBaseException().Message.Split('\n')[0]}  {(j.Length > 200 ? j[..200] : j)}"); }
    }
    Console.WriteLine($"{set} settings set, {bad} refused"); Environment.Exit(0);
}
if (Environment.GetEnvironmentVariable("PANEL") is { Length: > 0 } dir) { Device("Mount", "Flat Panel"); exposureMs = 700; PanelTest.Run(dir, profile, catalog); return; }

async Task T(string title, string js, Func<ScriptContainer, string, bool> ok, Action<SequentialContainer, ScriptContainer, CancellationTokenSource>? setup = null) {
    if (Environment.GetEnvironmentVariable("ONLY") is { Length: > 0 } only && !title.Contains(only)) return; // to run a failed test alone, again and again
    for (var again = int.TryParse(Environment.GetEnvironmentVariable("TIMES"), out var times) ? times : 1; again > 0; again--) {
    failNext = false; ev.Clear(); hist.Clear(); Where.Seen.Clear();
    var f = Path.GetTempFileName(); File.WriteAllText(f, js);
    var root = new SequenceRootContainer(); var outer = new SequentialContainer(); root.Add(new StartAreaContainer()); root.Add(outer); root.Add(new EndAreaContainer());
    var sc = new ScriptContainer(profile) { ScriptFile = f, CatalogSource = () => catalog }; sc = (ScriptContainer)sc.Clone(); outer.Add(sc);
    using var cts = new CancellationTokenSource(); setup?.Invoke(outer, sc, cts);
    var sw = System.Diagnostics.Stopwatch.StartNew(); string end;
    try { await root.Run(new Progress<ApplicationStatus>(), cts.Token).WaitAsync(TimeSpan.FromSeconds(20)); end = "ended"; } catch (Exception e) { end = e.GetType().Name; }
    var seq = string.Join(" | ", ev); var pass = ok(sc, seq); if (!pass) failed++;
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {title} [{end}, {sc.Status}, {sw.ElapsedMilliseconds} ms, triggers left {sc.Triggers.Count}, items {sc.Items.Count}]\n   {seq}\n   {sc.Log.Replace(Environment.NewLine, "\n   ")}");
    }
}
bool S(ScriptContainer c, SequenceEntityStatus s) => c.Status == s && c.Triggers.Count == 0 && c.Items.Count == 0;
const string D = "nina.triggers.DitherAfterExposures({AfterExposures:1});", X = "await nina.TakeExposure({ExposureTime:1});";
var demo = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "demo.js"));

await T("demo script", demo, (c, s) => s == "expose 2s | dither | expose 2s | dither | expose 2s" && c.Log.Contains("no setting ExposureTimee") && c.Log.Contains("Done") && S(c, SequenceEntityStatus.FINISHED));
await T("dither trigger on the surrounding set", "for(let i=0;i<3;i++)" + X, (c, s) => s == "expose 1s | dither | expose 1s | dither | expose 1s", (o, c, _) => o.Add((ISequenceTrigger)trig[0].Clone()));
await T("loop condition around the script", X, (c, s) => s == "expose 1s | expose 1s", (o, c, _) => o.Add(new LoopCondition { Iterations = 2 }));
await T("loop condition on the script itself", X, (c, s) => s == "expose 1s | expose 1s | expose 1s", (o, c, _) => c.Add(new LoopCondition { Iterations = 3 }));
await T("condition ends an endless script", "while(true)" + X, (c, s) => s == "expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED), (o, c, _) => o.Add(new StopAfter { Left = 2 }));
await T("instruction failure becomes an exception", "try{" + X + "}catch(e){nina.log('caught '+e.message)}" + X, (c, s) => c.Log.Contains("caught") && c.Log.Contains("camera lost") && s == "expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED), (o, c, _) => failNext = true);
await T("uncaught failure fails the set", X + "\n" + X, (c, s) => s == "expose 1s" && S(c, SequenceEntityStatus.FAILED), (o, c, _) => failNext = true);
await T("script error reports the line", "const a=1;\nnull.foo;", (c, s) => c.Log.Contains(":2:") && S(c, SequenceEntityStatus.FAILED));
await T("missing await is reported", "nina.TakeExposure({ExposureTime:1});", (c, s) => c.Log.Contains("await is missing") && S(c, SequenceEntityStatus.FAILED));
await T("two at once are refused", "await Promise.all([nina.TakeExposure({}),nina.TakeExposure({})]);", (c, s) => c.Log.Contains("Put await") && S(c, SequenceEntityStatus.FAILED));
await T("unknown element", "await nina.TakeExposures({});", (c, s) => c.Log.Contains("no instruction called TakeExposures"));
await T("shared name means NINA's own", "await nina.TakeExposure({ExposureTime:1}); await nina.from('Test').TakeExposure({}); await nina.from('NinaJsNeighbor').NeighborNote({Text:'x'})", (c, s) => s == "expose 1s | other plugin's exposure" && S(c, SequenceEntityStatus.FINISHED), (o, c, _) => Other.TakeExposure.Ran = () => ev.Enqueue("other plugin's exposure"));
await T("lines, counts and triggers are followed", D + "\nasync function shoot() {\n  " + X + "\n}\nnina.progress(1, 2, 'Ha');\nawait shoot();\nawait shoot();", (c, s) => {
    var m = c.Monitor; var steps = m.Events.Where(e => e.Kind == EventKind.Step).ToList();
    return m.State == ScriptState.Finished && m.Lines[2].Runs == 2 && steps.Count == 2 && steps.All(e => e.LineText == "3" && !e.Active) && m.Events.Any(e => e.Kind == EventKind.Trigger && e.Result != "") && m.Done == 1 && m.Total == 2; });
await T("skip one instruction", X + X, (c, s) => s == "expose 1s | expose 1s" && c.Monitor.Events.Any(e => e.Result.StartsWith("skipped")) && S(c, SequenceEntityStatus.FINISHED), (o, c, t) => { exposureMs = 1500; _ = Task.Delay(900).ContinueWith(_ => c.SkipInstruction()); });
exposureMs = 50;
{
    const string Flats = "MinExposure: 0, MaxExposure: 10, HistogramTargetPercentage: 0.38, HistogramTolerancePercentage: 0.1";
    await T("a set of flats", "await nina.AutoExposureFlat({ " + Flats + ", Iterations: 4, Filter: 'Ha', Gain: 100, Binning: { X: 2, Y: 2 }, Brightness: 30, KeepPanelClosed: true });", (c, s) => s == "CloseCover | light True | brightness 30 | flat 5s Ha gain 100 bin 2 | flat 2.49s Ha gain 100 bin 2 | filter Ha | flat 2.49s  gain 100 bin 2 | flat 2.49s  gain 100 bin 2 | flat 2.49s  gain 100 bin 2 | light False" && S(c, SequenceEntityStatus.FINISHED));
    await T("the next one starts afresh", "for (const f of ['L', 'Ha']) await nina.AutoExposureFlat({ " + Flats + ", Iterations: 2, Filter: f }); await nina.AutoExposureFlat({ " + Flats + " });", (c, s) => s.Split("flat 2.49s L ").Length == 2 && s.Split("flat 2.49s Ha ").Length == 2 && s.Split("flat 2.49s  ").Length == 4 && s.Split("OpenCover").Length == 4);
    await T("what it decides by itself is explained", "for (const s of [{ ExposureTime: 2 }, { ImageType: 'DARK' }, { OnOff: true }, { Frames: 3 }]) try { await nina.AutoExposureFlat(s); } catch (e) { nina.log(e.message); }", (c, s) => s == "" && c.Log.Contains("AutoExposureFlat finds the exposure time by itself, between MinExposure and MaxExposure") && c.Log.Contains("sets the image type") && c.Log.Contains("switches the light") && c.Log.Contains("no setting Frames. It has: ") && c.Log.Contains("Iterations"));
    await T("smart exposure", "await nina.SmartExposure({ Iterations: 4, ExposureTime: 3, Filter: 'L', AfterExposures: 2 });", (c, s) => s.Replace(" | filter L", "") == "filter L | expose 3s | expose 3s | dither | expose 3s | expose 3s" && S(c, SequenceEntityStatus.FINISHED));
    await T("many exposures, with a trigger of the script between them", D + "await nina.TakeManyExposures({ Iterations: 3, ExposureTime: 1 });", (c, s) => s.StartsWith("expose 1s | dither | expose 1s | dither | expose 1s") && S(c, SequenceEntityStatus.FINISHED));
    await T("a lost frame is told", "nina.log(await nina.TakeManyExposures({ Iterations: 3, ExposureTime: 1 }));", (c, s) => s == "expose 1s | expose 1s | expose 1s" && c.Log.Contains("TakeExposure failed: camera lost") && c.Log.Contains("FINISHED"), (o, c, _) => failNext = true);
    await T("many exposures in a loop with a condition", "await nina.loopWhile(nina.conditions.LoopCondition({ Iterations: 2 }), () => nina.TakeManyExposures({ Iterations: 2, ExposureTime: 1 }));", (c, s) => s == "expose 1s | expose 1s | expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED));
    { var ts = catalog.Types(); int a = ts.IndexOf("interface AutoExposureFlatSettings"); var shape = ts[a..ts.IndexOf("\n}", a)]; Console.WriteLine(shape);
      await T("the editor knows these settings", "nina.log(nina.list().find(e => e.name === 'AutoExposureFlat').settings)", (c, s) => shape.Contains("Iterations?: number") && shape.Contains("Filter?: \"L\" | \"Ha\"") && shape.Contains("Brightness?") && !shape.Contains("ExposureTime") && !shape.Contains("OnOff") && !shape.Contains("IsExpanded") && c.Log.Contains("Iterations") && !c.Log.Contains("IsExpanded")); }
    // Remote Copy checks its folders in the background, and forgets the first answer when it comes after the second setting
    foreach (var (src, dst) in new[] { (0, 0), (0, 400), (100, 0), (100, 700), (1200, 300), (1500, 1500) })
        await T($"folders checked in the background, {src} and {dst} ms", "await nina.CopyStart({ Src: 'C:/a', Dst: 'C:/b' }); await nina.TakeExposure({ ExposureTime: 1 });", (c, s) => s == "copy C:/a to C:/b | expose 1s" && S(c, SequenceEntityStatus.FINISHED), (o, c, _) => { CopyStart.Ran = x => ev.Enqueue(x); CopyStart.Slow = p => p == "C:/a" ? src : dst; });
    await T("a folder that is not there still fails", "try { await nina.CopyStart({ Src: 'C:/a', Dst: 'C:/missing' }); } catch (e) { nina.log(e.message); }", (c, s) => s == "" && c.Log.Contains("CopyStart failed: destination folder does not exist"), (o, c, _) => CopyStart.Slow = p => 20);
    await T("Stop while a folder is checked", "await nina.CopyStart({ Src: 'C:/a', Dst: 'C:/missing' });", (c, s) => s == "" && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(1500));
    // Functions in place of the instructions that NINA's page lets the user put in
    const string Two = "for (let i = 0; i < 2; i++) " + X;
    await T("a function in place of a trigger's action", "nina.triggers.DitherAfterExposures({ AfterExposures: 2 }, async () => { nina.log('fn'); await nina.Where({ Tag: 'f' }); });\nfor (let i = 0; i < 5; i++) " + X, (c, s) => !s.Contains("dither") && trace.Count == 2 && c.Log.Split(" fn").Length == 3 && S(c, SequenceEntityStatus.FINISHED));
    await T("the function sees the target", "nina.triggers.DitherAfterExposures({ AfterExposures: 1 }, async () => { await nina.Where({ Tag: 'f' }); });\nawait nina.target('M31', { ra: '00:42:44', dec: '+41:16:09' }, async () => { " + Two + "; });", (c, s) => trace.Count == 1 && trace.First().Contains("M31"));
    await T("other triggers wait for a function", D + "\nnina.triggers.WhenLost({ Every: 1, Instructions: async () => { " + X + X + " } });\n" + X + "\n" + X, (c, s) => s == "expose 1s | expose 1s | expose 1s | dither | expose 1s | expose 1s | expose 1s");
    await T("a function as a trigger's own instructions", "nina.triggers.WhenLost({ Every: 1 }, async () => { await nina.Where({ Tag: 'w' }); });\n" + Two, (c, s) => trace.Count >= 1 && s == "expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED));
    await T("a function replaces a plugin's own list", "nina.triggers.OwnFlip(async () => { await nina.Where({ Tag: 'flip' }); });\n" + X, (c, s) => trace.Count == 1 && s == "before flip | after flip | expose 1s" && S(c, SequenceEntityStatus.FINISHED));
    await T("a trigger that holds a trigger is explained", "try { nina.triggers.DIYTrigger(async () => {}); } catch (e) { nina.log(e.message); }", (c, s) => c.Log.Contains("Give the function to the trigger"));
    await T("a time trigger with a function counts from the last autofocus", "nina.triggers.AutofocusAfterTimeTrigger({ Amount: 0.01 }, async () => { await nina.Where({ Tag: 'af' }); });\nfor (let i = 0; i < 2; i++) { await nina.WaitForTimeSpan({ Time: 1 }); " + X + X + " }", (c, s) => trace.Count == 4 && s == "expose 1s | expose 1s | expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED));
    await T("an error in a function is told and the night goes on", "nina.triggers.DitherAfterExposures({ AfterExposures: 1 }, async () => {\n  null.foo;\n});\n" + Two, (c, s) => s == "expose 1s | expose 1s" && c.Log.Contains("The function of DitherAfterExposures failed: TypeError") && c.Log.Contains(":2:") && S(c, SequenceEntityStatus.FINISHED));
    await T("a failed instruction in a function too", "nina.triggers.WhenLost({ Every: 1 }, async () => { nina.log('in'); " + X + " nina.log('BAD'); });\nawait nina.Where({ Tag: 'a' });", (c, s) => c.Log.Contains("camera lost") && !c.Log.Contains("BAD") && S(c, SequenceEntityStatus.FINISHED), (o, c, _) => failNext = true);
    await T("Stop in a function", "nina.atEnd(async () => { await nina.Where({ Tag: 'c' }); });\nnina.triggers.WhenLost({ Every: 1 }, async () => { await nina.WaitForTimeSpan({ Time: 30 }); nina.log('BAD'); });\n" + X, (c, s) => s == "" && trace.Count == 1 && !c.Log.Contains("BAD") && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(700));
    await T("a trigger with a function can be removed", "const t = nina.triggers.WhenLost({ Every: 1 }, async () => { nina.log('fn'); });\n" + X + "\nt.remove();\n" + X, (c, s) => c.Log.Split(" fn").Length == 2 && s == "expose 1s | expose 1s");
    await T("functions inside an instruction", "nina.log(await nina.OnceOnly({ Instructions: async () => { " + X + " nina.log('in'); } }));\nawait nina.OnceOnly(async () => { " + X + " });\nawait nina.SequentialContainer({ Name: 'x' }, async () => { " + X + " });\nnina.log('after');", (c, s) => s == "expose 1s | expose 1s | expose 1s" && c.Log.Contains("in") && c.Log.Contains("after") && S(c, SequenceEntityStatus.FINISHED));
    await T("one of two functions", "await nina.Pick({ Yes: false, Instructions: async () => { nina.log('BAD'); }, ElseInstructions: async () => { nina.log('else'); } });\nawait nina.Pick({ Yes: true }, async () => { nina.log('good'); });", (c, s) => c.Log.Contains("else") && c.Log.Contains("good") && !c.Log.Contains("BAD") && S(c, SequenceEntityStatus.FINISHED));
    await T("functions where there is no place", "for (const f of [() => nina.TakeExposure({ ExposureTime: 1 }, () => {}), () => nina.TakeExposure({ ExposureTime: () => 1 }), () => nina.Pick({ Otherwise: () => {} }), () => nina.conditions.LoopCondition({ Iterations: 1 }, () => {})]) try { await f(); } catch (e) { nina.log(e.message); }", (c, s) => s == "" && c.Log.Contains("TakeExposure takes no function") && c.Log.Contains("no instructions called ExposureTime") && c.Log.Contains("It has: Instructions, ElseInstructions") && c.Log.Contains("LoopCondition takes one object"));
    await T("a condition ends the loop around a function", "await nina.loopWhile(nina.conditions.Gate({ CloseAfterMs: 400 }), async () => { await nina.OnceOnly(async () => { await nina.WaitForTimeSpan({ Time: 20 }); nina.log('BAD'); }); });\nnina.log('after');", (c, s) => c.Log.Contains("after") && !c.Log.Contains("BAD") && S(c, SequenceEntityStatus.FINISHED));
    await T("a function in a cleanup", "nina.atEnd(async () => { await nina.OnceOnly(async () => { await nina.Where({ Tag: 'c' }); }); });\nawait nina.WaitForTimeSpan({ Time: 20 });", (c, s) => trace.Count == 1 && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(400));

    // What is saved on NINA's sequencer page
    { Directory.CreateDirectory(Path.Combine(saved, "templates", "Galaxies")); Directory.CreateDirectory(Path.Combine(saved, "targets"));
      var json = new NINA.Sequencer.Serialization.SequenceJsonConverter(catalog.Factory!); string Q(string p) => Newtonsoft.Json.JsonConvert.ToString(p);
      TakeExposure E(double t) { var e = (TakeExposure)items[0].Clone(); e.ExposureTime = t; return e; }
      var twice = new SequentialContainer { Name = "Twice" }; twice.Add(E(1)); twice.Add(new LoopCondition { Iterations = 2, CompletedIterations = 2 }); twice.Add((ISequenceTrigger)trig[0].Clone());
      File.WriteAllText(Path.Combine(saved, "templates", "Twice.template.json"), json.Serialize(twice));
      var dso = (DeepSkyObjectContainer)items.OfType<DeepSkyObjectContainer>().Single().Clone(); dso.Add(new Where()); dso.Add(E(3));
      foreach (var p in new[] { "LRGB.template.json", "Galaxies/LRGB.template.json", "Galaxies/Dust.template.json" }) File.WriteAllText(Path.Combine(saved, "templates", p), json.Serialize(dso));
      File.WriteAllText(Path.Combine(saved, "templates", "Strange.template.json"), json.Serialize(twice).Replace("Imaging.TakeExposure", "Imaging.TakeMagic"));
      dso.Target.TargetName = "NGC 7000"; dso.Target.PositionAngle = 35.5; dso.Target.InputCoordinates.Coordinates = new NINA.Astrometry.Coordinates(NINA.Astrometry.Angle.ByHours(20.98), NINA.Astrometry.Angle.ByDegree(-0.5), NINA.Astrometry.Epoch.J2000);
      File.WriteAllText(Path.Combine(saved, "targets", "NGC 7000.json"), json.Serialize(dso));
      var whole = new SequenceRootContainer(); foreach (var (a, t) in new (SequentialContainer, double)[] { (new StartAreaContainer(), 4), (new TargetAreaContainer(), 5), (new EndAreaContainer(), 6) }) { a.Add(E(t)); whole.Add(a); } whole.Add((ISequenceTrigger)trig[0].Clone());
      var file = Path.Combine(saved, "night.json"); File.WriteAllText(file, json.Serialize(whole));
      await T("a saved template", "nina.log(nina.templates()); nina.log(await nina.template('twice'));\nawait nina.loopWhile(nina.conditions.LoopCondition({ Iterations: 2 }), async () => { await nina.template('Twice'); });", (c, s) => s.Split("expose 1s").Length == 7 && s.StartsWith("expose 1s | dither | expose 1s") && c.Log.Contains("\"Twice\"") && c.Log.Contains("FINISHED") && S(c, SequenceEntityStatus.FINISHED));
      await T("a template takes the target around it", "await nina.target('M31', { ra: '00:42:44', dec: '+41:16:09' }, async () => { await nina.template('Dust'); });", (c, s) => s == "expose 3s" && trace.Count == 1 && trace.First().Contains("M31"));
      await T("templates that cannot run", "for (const n of ['Nope', 'Strange', 'LRGB', 'C:/nope.json']) try { await nina.template(n); nina.log('ok ' + n); } catch (e) { nina.log(e.message); } await nina.template('Galaxies/LRGB');", (c, s) => c.Log.Contains("There is no saved template called \"Nope\". There is: ") && c.Log.Contains("does not have") && c.Log.Contains("TakeMagic") && c.Log.Contains("Several templates") && c.Log.Contains("There is no file") && s == "expose 3s");
      await T("a whole sequence file", $"await nina.template({Q(file)});", (c, s) => s == "expose 4s | dither | expose 5s | dither | expose 6s" && S(c, SequenceEntityStatus.FINISHED));
      await T("a value is read anew each time", "let n = 0; const c = nina.camera; while (c.Temperature > -5) { n++; await nina.Where({ Tag: 'cool' }); } nina.log('passes', n); nina.log(String(c.CoolerPower), c.ExposureEndTime.toISOString(), c.Name);", (c, s) => trace.Count == 5 && c.Log.Contains("passes 5") && c.Log.Contains("NaN 2026-01-02T03:04:05.000Z Cam"), (_, _, _) => cold = 0);
      await T("values of other devices", "nina.log(nina.mount.Altitude, nina.mount.SideOfPier, nina.rotator.Position, nina.filterWheel.SelectedFilter.Name, nina.guider.RMSError.Total.Arcseconds); await nina.target('here', nina.mount.Coordinates, async () => { await nina.Where({ Tag: 't' }); }); nina.log(nina.rotator); nina.log(nina.focuser); nina.log(nina.mount.TrackingRate.TrackingMode, nina.mount.PrimaryAxisRates);", (c, s) => c.Log.Contains("Lunar [[0.5,4]]") && c.Log.Contains("45.5 \"pierWest\" 12.3 Ha 1.5".Replace("\"", "")) && trace.First().Contains("here 5.5000 -5.2500") && c.Log.Contains("\"Position\":12.3") && c.Log.Contains("{\"Connected\":false}"));
      await T("a device that is not connected, wrong names and writing", "const t = f => { try { f(); } catch (e) { nina.log(e.message); } }; nina.log(nina.focuser.Connected, nina.dome.Connected); t(() => nina.focuser.Position); t(() => nina.camera.Temprature); t(() => { nina.camera.Gain = 5; });", (c, s) => c.Log.Contains("false false") && c.Log.Contains("nina.focuser.Position is not known, because no focuser is connected") && c.Log.Contains("nina.camera has no value Temprature. It has: Connected, Name,") && c.Log.Contains("nina.camera.Gain can only be read"));
      Device("Heater", "Flat Panel"); await T("the value of a switch by name", "nina.log(nina.switchValue('flat panel'), nina.switches.WritableSwitches[1].Name); try { nina.switchValue('Fan'); } catch (e) { nina.log(e.message); }", (c, s) => c.Log.Contains("0 Flat Panel") && c.Log.Contains("There is no switch called \"Fan\". There is: \"Heater\", \"Flat Panel\"")); Device(null);
      hist.Clear(); await T("the last image is waited for", "await nina.block(async () => { await nina.TakeExposure({ ExposureTime: 60 }); const i = await nina.lastImage(); nina.log(i.HFR, i.Stars, i.Filter, i.Path, i.Time instanceof Date, String(i.RMS), String(i.Mean)); if (i.HFR > 2) await nina.Where({ Tag: 'focus' }); }); nina.log(nina.images().length);", (c, s) => c.Log.Contains(@"2.5 120 Ha C:\img\a.fits true NaN NaN") && trace.Count == 1 && c.Log.Contains("\n") && c.Log.TrimEnd().Split('\n').Any(l => l.TrimEnd().EndsWith(" 1")), (_, _, _) => Task.Run(async () => { while (hist.Count == 0) await Task.Delay(10); await Task.Delay(500); Finish(hist[0], 2.5, 120); }));
      hist.Clear(); await T("await: a value used before it is there is an error", "await nina.TakeExposure({ ExposureTime: 60 }); const image = nina.lastImage(); if (image.HFR > 3) nina.log('focus'); nina.log('went on');", (c, s) => !c.Log.Contains("went on") && c.Log.Contains("HFR is not there yet, because await is missing. Write await before nina.lastImage(...)") && c.Status == SequenceEntityStatus.FAILED, (_, _, _) => Task.Run(async () => { while (hist.Count == 0) await Task.Delay(10); Finish(hist[0], 2.5, 120); }));
      hist.Clear(); await T("await: a promise is still a promise", "await nina.TakeExposure({ ExposureTime: 60 }); const p = nina.lastImage(); nina.log(p instanceof Promise, p, `${p}`); const get = async () => nina.lastImage(); const [a, b] = await Promise.all([p, get()]); nina.log('both', a.HFR, b.HFR, await p.then(i => i.Stars).finally(() => {})); try { const { HFR } = nina.lastImage(); } catch (e) { nina.log(e.message); } try { nina.planetariumTarget().ra; } catch (e) { nina.log(e.message); } try { fetch('http://localhost').ok; } catch (e) { nina.log(e.message); } await nina.lastImage();", (c, s) => c.Log.Contains("true {} [object Promise]") && c.Log.Contains("both 2.5 2.5 120") && c.Log.Contains("HFR is not there yet") && c.Log.Contains("ra is not there yet") && c.Log.Contains("ok is not there yet, because await is missing. Write await before fetch(...)"), (_, _, _) => Task.Run(async () => { while (hist.Count == 0) await Task.Delay(10); Finish(hist[0], 2.5, 120); }));
      hist.Clear(); await T("an image without stars has no HFR", "await nina.TakeExposure({ ExposureTime: 60 }); nina.log(String((await nina.lastImage()).HFR));", (c, s) => c.Log.Contains(" NaN"), (_, _, _) => Task.Run(async () => { while (hist.Count == 0) await Task.Delay(10); Finish(hist[0], 0, 0); }));
      hist.Clear(); await T("no image, and one that is never finished", "try { await nina.lastImage(); } catch (e) { nina.log(e.message); } await nina.TakeExposure({ ExposureTime: 60 }); nina.log(nina.images().length); try { await nina.lastImage(); } catch (e) { nina.log(e.message); }", (c, s) => c.Log.Contains("has taken no light frame") && c.Log.Contains("has not finished analysing"));
      hist.Clear(); await T("Stop ends the wait for an image", "await nina.TakeExposure({ ExposureTime: 60 }); await nina.lastImage(); nina.log('went on');", (c, s) => !c.Log.Contains("went on") && !c.Log.Contains("did not stop by itself"), (_, _, cts) => Task.Run(async () => { while (hist.Count == 0) await Task.Delay(10); await Task.Delay(400); cts.Cancel(); }));
      await T("saved targets", "nina.log(nina.savedTargets()); const imagingTarget = nina.savedTarget('ngc 7000'); await nina.target(imagingTarget.name, imagingTarget, async () => { await nina.Where({ Tag: 't' }); }); try { nina.savedTarget('x') } catch (e) { nina.log(e.message); }", (c, s) => c.Log.Contains("\"ra\":\"20:58:48.00\",\"dec\":\"-00:30:00.0\",\"rotation\":35.5") && trace.First().Contains("NGC 7000") && c.Log.Contains("There is no saved target called \"x\". There is: \"NGC 7000\""));
      await T("the planetarium's target", "nina.log(await nina.planetariumTarget());", (c, s) => c.Log.Contains("\"name\":\"M 42\",\"ra\":\"05:30:00.00\",\"dec\":\"-05:15:00.0\""));
      selected = null; await T("nothing selected in the planetarium", "try { await nina.planetariumTarget(); } catch (e) { nina.log(e.message); }", (c, s) => c.Log.Contains("Stars gave no target: nothing is selected there")); selected = "M 42";
      var ts = catalog.Types(); await T("the editor knows templates and functions", "nina.log(nina.list().find(e => e.name === 'WhenLost').settings)", (c, s) => ts.Contains("\"Twice\"") && ts.Contains("ElseInstructions?: () => any") && ts.Contains("DitherAfterExposures(settings?: DitherAfterExposuresSettings | (() => any), run?: () => any): NinaTrigger") && ts.Contains("  TakeExposure(settings?: TakeExposureSettings): ") && c.Log.Contains("Instructions")); }
    { var c0 = new Catalog(new ISequenceItem[] { new NINA.Sequencer.SequenceItem.Connect.SwitchProfile(profile, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!) }, trig, conds, profile);
      var by = (NINA.Sequencer.SequenceItem.Connect.SwitchProfile)c0.Item("SwitchProfile", "{SelectedProfileId:'travel'}"); string no = ""; try { c0.Item("SwitchProfile", "{SelectedProfileId:'Nope'}"); } catch (Exception e) { no = e.Message; }
      await T("a profile by name", "1;", (c, s) => by.SelectedProfileId.ToString().StartsWith("2222") && no.Contains("There is: \"Thirteen\", \"Travel\"") && c0.Types().Contains("SelectedProfileId?: \"Thirteen\" | \"Travel\"")); }

    // What an instruction does when it fails, as NINA's page offers it
    string Fails(string how) => "nina.atEnd(async () => { nina.log('cleaned'); });\nawait nina.block(async () => { await nina.TakeExposure({ ExposureTime: 1, ErrorBehavior: '" + how + "' }); nina.log('BAD'); });\nnina.log('after');\n" + X;
    void Sets(SequentialContainer o, ScriptContainer c, CancellationTokenSource _) { failNext = true; ((ISequenceContainer)o.Parent.Items[2]).Add((ISequenceItem)new Where { Tag = "end area" }); }
    await T("on error: continue means an exception", Fails("ContinueOnError"), (c, s) => s == "expose 1s" && !c.Log.Contains("after") && c.Log.Contains("cleaned") && c.Status == SequenceEntityStatus.FAILED, Sets);
    await T("on error: skip the instruction set", Fails("SkipInstructionSetOnError"), (c, s) => !c.Log.Contains("BAD") && c.Log.Contains("cleaned") && c.Log.Contains("after") && s == "expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED), Sets);
    await T("on error: abort", Fails("AbortOnError"), (c, s) => !c.Log.Contains("BAD") && !c.Log.Contains("after") && c.Log.Contains("cleaned") && s == "expose 1s" && trace.Count == 0, Sets);
    await T("on error: skip to the end instructions", Fails("SkipToSequenceEndInstructions"), (c, s) => !c.Log.Contains("BAD") && !c.Log.Contains("after") && c.Log.Contains("cleaned") && s == "expose 1s" && trace.Count == 1, Sets);
    await T("more attempts", "await nina.TakeExposure({ ExposureTime: 1, Attempts: 3 });", (c, s) => s == "expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED), (o, c, _) => failNext = true);
    Device("Mount", "Flat Panel", "Dew A", "Dew A", "Camera");
    await T("a switch by name", "await nina.SetSwitchValue({ Switch: 'Flat Panel', Value: 10.25 }); await nina.SetSwitchValue({ Value: 1, Switch: 'camera' }); await nina.SetSwitchValue({ SwitchIndex: 2, Value: 3 }); await nina.SetSwitchValue({ Switch: 0, Value: 4 }); await nina.SetSwitchValue({ SwitchIndex: 'Mount', Value: 5 });", (c, s) => s == "switch 1 = 10.25 | switch 4 = 1 | switch 2 = 3 | switch 0 = 4 | switch 0 = 5" && S(c, SequenceEntityStatus.FINISHED));
    await T("switch names that do not work", "for (const s of [{ Switch: 'Flats' }, { Switch: 'Dew A' }, { Switch: 'Mount', SwitchIndex: 2 }, { Switch: 'Mount', Value: 13 }]) try { await nina.SetSwitchValue(s); } catch (e) { nina.log(e.message); }", (c, s) => s == "" && c.Log.Contains("There is no switch called \"Flats\"") && c.Log.Contains("There is: \"Mount\", \"Flat Panel\"") && c.Log.Contains("Several switches are called \"Dew A\": numbers 2, 3") && c.Log.Contains("not both") && c.Log.Contains("SetSwitchValue failed"));
    await T("settings without names are explained", "try { await nina.SetSwitchValue(8, 0); } catch (e) { nina.log(e.message); } try { nina.triggers.DitherAfterExposures(3); } catch (e) { nina.log(e.message); }", (c, s) => s == "" && c.Log.Contains("SetSwitchValue takes one object with named settings") && c.Log.Contains("DitherAfterExposures takes one"));
    await T("the names are offered", "nina.log(nina.list().find(e => e.name === 'SetSwitchValue').settings)", (c, s) => c.Log.Contains("\"Switch\"") && catalog.Types().Contains("Switch?: \"Mount\" | \"Flat Panel\" | \"Dew A\" | \"Camera\" | (string & {})"));
    Device(null);
    await T("a switch name without a device", "await nina.SetSwitchValue({ Switch: 'Mount', Value: 1 });", (c, s) => s == "" && c.Log.Contains("no switch device is connected"));
    Device("Mount", "Flat Panel");
    var home = Directory.CreateTempSubdirectory().FullName; var mainDir = Path.GetTempPath(); Includes.Library = home;
    void W(string name, string code) { var p = Path.Combine(home, name); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, code); }
    // The plugin's options, with a store like NINA's profile
    var kept = new Dictionary<string, object>();
    var store = Fake.Make<NINA.Profile.Interfaces.IPluginOptionsAccessor>((m, a) => m.StartsWith("Get") ? kept.GetValueOrDefault((string)a![0]!, a[1]!) : Do(() => kept[(string)a![0]!] = a[1]!));
    var second = Directory.CreateTempSubdirectory().FullName; var semi = Directory.CreateDirectory(Path.Combine(second, "a;b")).FullName;
    void Check(string title, bool ok) { if (!ok) failed++; Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {title}"); }
    Includes.Search = "x:\\old"; var opts = new Options(store); Check("io: options start with the default folder and everything off", Includes.Library == Includes.Default && opts.ScriptFolders == Includes.Default && !opts.AllowNetwork && !opts.AllowFiles && opts.Note == "");
    opts.ScriptFolders = home; opts.Add(second); opts.Add(semi); Check("io: several folders as in PATH, also one with a semicolon in its name", Includes.Libraries.SequenceEqual([home, second, semi]) && opts.ScriptFolders == $"{home};{second};\"{semi}\"" && opts.Note == "");
    Environment.SetEnvironmentVariable("NJSTEST", second); opts.ScriptFolders = $" {home}\\ ;; %NJSTEST%;Scripts;{home};X:\\none"; Check("io: variables, gaps, doubles and bad entries", Includes.Libraries.SequenceEqual([home, second, "X:\\none"]) && opts.Note.Contains("Scripts is left out") && opts.Note.Contains("X:\\none does not exist"));
    opts.AllowFiles = true; Includes.Search = ""; Options.FilesAllowed = false; new Options(store); Check("io: options are kept", Includes.Libraries.Count == 3 && Options.FilesAllowed && !Options.NetworkAllowed); opts.ScriptFolders = " "; Check("io: an empty box is the default again", Includes.Library == Includes.Default && (string)kept["ScriptFolders"] == ""); opts.AllowFiles = false;
    Includes.Search = $"{home};{second}"; File.WriteAllText(Path.Combine(second, "njs-second.js"), "nina.log('second folder');"); File.WriteAllText(Path.Combine(second, "njs-order.js"), "nina.log('wrong');"); W("njs-order.js", "nina.log('first folder');");
    await T("io: include goes through the folders in order", "include('njs-second'); include('njs-order'); try { include('njs-none'); } catch (e) { nina.log(e.message); }", (c, s) => c.Log.Contains("second folder") && c.Log.Contains("first folder") && !c.Log.Contains("wrong") && c.Log.Contains(home + " and " + second));
    Includes.Library = home;

    var web = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); web.Start(); var at = "http://127.0.0.1:" + ((System.Net.IPEndPoint)web.LocalEndpoint).Port;
    _ = Task.Run(async () => { while (true) { var one = await web.AcceptTcpClientAsync(); _ = Task.Run(async () => { using (one) try {
        var st = one.GetStream(); var got = new MemoryStream(); var buf = new byte[4096]; string head; int cut;
        do { var n = await st.ReadAsync(buf); if (n == 0) return; got.Write(buf, 0, n); head = System.Text.Encoding.Latin1.GetString(got.ToArray()); cut = head.IndexOf("\r\n\r\n"); } while (cut < 0);
        var len = System.Text.RegularExpressions.Regex.Match(head, "content-length: (\\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } lm ? int.Parse(lm.Groups[1].Value) : 0;
        while (got.Length < cut + 4 + len) { var n = await st.ReadAsync(buf); if (n == 0) return; got.Write(buf, 0, n); }
        var said = got.ToArray(); var path = head.Split(' ')[1]; if (path == "/slow") await Task.Delay(20000);
        var body = path == "/echo" ? Newtonsoft.Json.JsonConvert.SerializeObject(new { head = head[..cut], body = System.Text.Encoding.UTF8.GetString(said, cut + 4, len) }) : path == "/bin" ? "\0\u0001ÿ" : "nothing here";
        var bytes = path == "/bin" ? new byte[] { 0, 1, 255 } : System.Text.Encoding.UTF8.GetBytes(body);
        await st.WriteAsync(System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 {(path is "/echo" or "/bin" ? "200 OK" : path == "/moved" ? "302 Found\r\nLocation: /echo" : "404 Not Found")}\r\nX-Test: Yes\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n")); await st.WriteAsync(bytes); } catch { } }); } });
    await T("io: both are off at first", $"const t = async f => {{ try {{ await f(); nina.log('BAD'); }} catch (e) {{ nina.log(e.message); }} }}; await t(() => fetch('{at}/echo')); await t(() => require('fs')); await t(() => require('fs/promises')); nina.log(require('path').join('a', 'b'));", (c, s) => !c.Log.Contains("BAD") && c.Log.Contains("Network access is off for scripts") && c.Log.Split("File access is off for scripts").Length == 3 && c.Log.Contains(@"a\b"));
    await T("io: an import is refused too", "import fs from 'fs';\nfs.writeFileSync('x.txt', '');", (c, s) => c.Log.Contains("File access is off") && S(c, SequenceEntityStatus.FAILED));
    Options.NetworkAllowed = true;
    await T("io: fetch sends and receives", $"const a = await fetch('{at}/echo', {{ method: 'post', headers: {{ 'X-Mine': 'ü'.length + 'a', 'Content-Type': 'application/json' }}, body: JSON.stringify({{ n: 'Größe' }}) }}); const j = await a.json(); nina.log(a.ok, a.status, a.statusText, a.headers.get('x-test'), a.url); nina.log(j.head); nina.log(JSON.parse(j.body).n);", (c, s) => c.Log.Contains("true 200 OK Yes " + at + "/echo") && c.Log.Contains("POST /echo") && c.Log.Contains("x-mine: 1a") && c.Log.Contains("Content-Type: application/json") && c.Log.Contains("User-Agent: NINA-JavaScript") && c.Log.Contains("Größe") && S(c, SequenceEntityStatus.FINISHED));
    await T("io: fetch with forms, bytes, a redirect and an error status", $"let r = await fetch('{at}/echo', {{ method: 'POST', body: new URLSearchParams({{ a: 'x y&z', b: 2 }}) }}); nina.log((await r.json()).body); r = await fetch('{at}/bin'); nina.log([...await r.bytes()], (await r.arrayBuffer()).byteLength); r = await fetch('{at}/moved'); nina.log(r.status, r.url); r = await fetch('{at}/gone'); nina.log(r.ok, r.status, await r.text());", (c, s) => c.Log.Contains("a=x+y%26z&b=2") && c.Log.Contains("[0,1,255] 3") && c.Log.Contains("200 " + at + "/echo") && c.Log.Contains("false 404 nothing here"));
    await T("io: fetch explains what goes wrong", $"const t = async f => {{ try {{ await f(); nina.log('BAD'); }} catch (e) {{ nina.log(e.message); }} }}; await t(() => fetch('/x')); await t(() => fetch('file:///C:/x')); await t(() => fetch('http://127.0.0.1:1/')); await t(() => fetch('{at}/echo', {{ body: 'x' }})); await t(() => fetch('{at}/echo', {{ method: 'POST', body: {{ a: 1 }} }})); await t(() => fetch('{at}/slow', {{ signal: AbortSignal.timeout(300) }}));", (c, s) => !c.Log.Contains("BAD") && c.Log.Contains("not \"/x\"") && c.Log.Contains("not \"file:///C:/x\"") && c.Log.Contains("fetch failed: ") && c.Log.Contains("GET cannot have a body") && c.Log.Contains("use JSON.stringify") && c.Log.Contains("did not answer within 0.3 seconds"));
    await T("io: Stop ends a fetch", $"nina.atEnd(async () => {{ await nina.Where({{ Tag: 'c' }}); }}); await fetch('{at}/slow'); nina.log('went on');", (c, s) => trace.Count == 1 && !c.Log.Contains("went on") && !c.Log.Contains("did not stop by itself"), (o, c, t) => t.CancelAfter(400));
    await T("io: a condition ends a fetch and only its loop", $"await nina.loopWhile(nina.conditions.Gate({{ CloseAfterMs: 400 }}), async () => {{ await fetch('{at}/slow'); }}); nina.log('after');", (c, s) => c.Log.Contains("after") && S(c, SequenceEntityStatus.FINISHED));
    await T("io: fetch beside an exposure", $"const p = fetch('{at}/echo'); await nina.TakeExposure({{ ExposureTime: 1 }}); nina.log((await p).status); await nina.TakeExposure({{ ExposureTime: 1 }});", (c, s) => s == "expose 1s | expose 1s" && c.Log.Contains(" 200"));
    Options.NetworkAllowed = false; Options.FilesAllowed = true; Directory.CreateDirectory(Path.Combine(mainDir, "njs-io")); foreach (var f in Directory.GetFiles(Path.Combine(mainDir, "njs-io"), "*", SearchOption.AllDirectories)) File.Delete(f); if (Directory.Exists(Path.Combine(mainDir, "njs-io", "sub"))) Directory.Delete(Path.Combine(mainDir, "njs-io", "sub"), true);
    await T("io: files, all at once", "const fs = require('fs'), path = require('node:path'); const f = path.join('njs-io', 'a.txt'); fs.writeFileSync(f, 'Größe\\n'); fs.appendFileSync(f, 'two'); nina.log(JSON.stringify(fs.readFileSync(f, 'utf8'))); const b = fs.readFileSync(f); nina.log(b.length, b instanceof Uint8Array, b.toString().length, b.toString('hex').slice(0, 4)); fs.writeFileSync('njs-io/b.bin', new Uint8Array([1, 2, 255])); nina.log([...fs.readFileSync('njs-io/b.bin')]); fs.mkdirSync('njs-io/sub/deep', { recursive: true }); fs.copyFileSync(f, 'njs-io/sub/c.txt'); fs.renameSync('njs-io/b.bin', 'njs-io/d.bin'); nina.log(fs.readdirSync('njs-io')); nina.log(fs.readdirSync('njs-io', { withFileTypes: true }).filter(e => e.isDirectory()).map(e => e.name)); const s = fs.statSync(f); nina.log(s.size, s.isFile(), Math.abs(Date.now() - s.mtime) < 60000); fs.unlinkSync('njs-io/d.bin'); nina.log(fs.existsSync('njs-io/d.bin'), fs.existsSync(f));",
        (c, s) => c.Log.Contains("\"Größe\\ntwo\"") && c.Log.Contains("11 true 9 4772") && c.Log.Contains("[1,2,255]") && c.Log.Contains("[\"a.txt\",\"d.bin\",\"sub\"]") && c.Log.Contains("[\"sub\"]") && c.Log.Contains("11 true true") && c.Log.Contains("false true") && S(c, SequenceEntityStatus.FINISHED));
    await T("io: files with import and await", "import { readFile, writeFile, readdir } from 'node:fs/promises';\nimport fs, { existsSync } from 'fs';\nawait nina.block(async () => { await writeFile('njs-io/p.json', JSON.stringify({ n: 5 })); nina.log(JSON.parse(await readFile('njs-io/p.json')).n + 1, existsSync('njs-io/p.json'), (await fs.promises.stat('njs-io')).isDirectory(), (await readdir('njs-io')).length > 1); await nina.Where({ Tag: 'in' }); });", (c, s) => c.Log.Contains("6 true true true") && trace.Count == 1 && S(c, SequenceEntityStatus.FINISHED));
    await T("io: file errors have Node's codes", "const fs = require('fs'); const t = async f => { try { await f(); nina.log('BAD'); } catch (e) { nina.log(e.code, e.message); } }; await t(() => fs.readFileSync('njs-io/none')); await t(() => fs.promises.readFile('njs-io/none')); await t(() => fs.mkdirSync('njs-io')); await t(() => fs.rmdirSync('njs-io')); await t(() => fs.writeFileSync('njs-io/a.txt', 'x', { flag: 'wx' })); await t(() => fs.readFileSync('njs-io')); await t(() => fs.readFile('x', () => {})); await t(() => require('http'));",
        (c, s) => !c.Log.Contains("BAD") && c.Log.Split("ENOENT ENOENT: no such file or directory, read '").Length == 3 && c.Log.Contains("EEXIST EEXIST: file already exists, mkdir") && c.Log.Contains("ENOTEMPTY ENOTEMPTY") && c.Log.Contains("EISDIR EISDIR") && c.Log.Contains("with a callback does not exist") && c.Log.Contains("Cannot find module \"http\""));
    await T("io: paths", "const p = require('path'); nina.log([p.join('C:\\\\a', '..', 'b/c.txt'), p.normalize('a//./b/../c/'), p.basename('C:/x/y.fits', '.fits'), p.dirname('C:\\\\x\\\\y.fits'), p.dirname('y'), p.dirname('C:\\\\y'), p.extname('m 31.tar.gz'), p.extname('.x'), p.resolve('C:\\\\a', 'b'), p.join('..', 'x'), p.join('\\\\\\\\nas\\\\share', '..', 'q'), p.isAbsolute('x')].join('|'));", (c, s) => c.Log.Contains(@"C:\b\c.txt|a\c\|y|C:\x|.|C:\|.gz||C:\a\b|..\x|\\nas\share\q|false"));
    await T("io: switched off while a script runs", "const fs = require('fs'); await nina.WaitForTimeSpan({ Time: 1 }); try { fs.readdirSync('.'); nina.log('BAD'); } catch (e) { nina.log(e.message); }", (c, s) => !c.Log.Contains("BAD") && c.Log.Contains("File access is off"), (o, c, t) => Task.Delay(500).ContinueWith(_ => Options.FilesAllowed = false));
    Options.FilesAllowed = false; web.Stop();
    W("shoot.js", "const SECONDS = 1;\nfunction label() { return 'lib'; }\nasync function shoot() { await nina.TakeExposure({ ExposureTime: SECONDS }); }\nclass Plan { n = 2 }\nnina.log('loaded once');");
    await T("include shares functions, constants and classes", "include('shoot.js'); include('shoot'); for (let i = 0; i < new Plan().n; i++) await shoot(); nina.log(label(), SECONDS);", (c, s) => s == "expose 1s | expose 1s" && c.Log.Contains("lib 1") && c.Log.Split("loaded once").Length == 2 && S(c, SequenceEntityStatus.FINISHED));
    await T("include again in each pass of a loop", "include('shoot'); await shoot();", (c, s) => s == "expose 1s | expose 1s" && c.Log.Split("loaded once").Length == 3, (o, c, _) => c.Add(new LoopCondition { Iterations = 2 }));
    File.WriteAllText(Path.Combine(mainDir, "njs-both.js"), "nina.log('from script folder');"); W("njs-both.js", "nina.log('from library');");
    await T("the script's folder comes before the library", "include('njs-both');", (c, s) => c.Log.Contains("from script folder") && !c.Log.Contains("from library"));
    W("sub/a.js", "include('b'); include('njs-both'); function a() { include('c'); return fromC; }"); W("sub/b.js", "include('a'); nina.log('b beside a');"); W("b.js", "nina.log('wrong b');"); W("sub/c.js", "const fromC = 'late c';");
    await T("an included file looks beside itself first, circles end", "include('sub/a'); nina.log(a());", (c, s) => c.Log.Contains("b beside a") && !c.Log.Contains("wrong b") && c.Log.Contains("from script folder") && c.Log.Contains("late c") && S(c, SequenceEntityStatus.FINISHED));
    await T("a missing file says where it looked", "\ninclude('nothere');", (c, s) => c.Log.Contains("could not find \"nothere\"") && c.Log.Contains(home) && c.Monitor.Lines[1].Mark == LineMark.Error && S(c, SequenceEntityStatus.FAILED));
    W("broken.js", "const ok = 1;\nlet x = ;\n"); await T("a syntax error names the included file and line", "include('broken');", (c, s) => c.Log.Contains("(broken.js:2:") && c.Monitor.Included == "broken.js" && c.Monitor.Lines[1].Mark == LineMark.Error && c.Monitor.MainLines[0].Mark == LineMark.Error);
    W("throws.js", "\n\nthrow new TypeError('bad plan');"); await T("an included error keeps its place and can be caught", "try { include('throws'); } catch (e) { nina.log(e instanceof TypeError, e.message); }\n" + "include('late');", (c, s) => c.Log.Contains("true bad plan") && S(c, SequenceEntityStatus.FAILED));
    W("throws2.js", "\n\nthrow new TypeError('bad plan');"); await T("uncaught, it is shown in its file", "include('throws2');", (c, s) => c.Monitor.Included == "throws2.js" && c.Monitor.Lines[2].Mark == LineMark.Error);
    W("waits.js", "await nina.TakeExposure({});"); await T("await at the top of an included file is explained", "include('waits');", (c, s) => c.Log.Contains("inside an async function") && s == "");
    W("forever.js", "while (true) {}"); await T("stop an endless included file", "include('forever');", (c, s) => S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(500));
    W("fails.js", "async function go() {\n  " + X + "\n}"); await T("a failed instruction in an included file is marked there", "include('fails');\nawait go();", (c, s) => c.Monitor.MainLines[1].Mark == LineMark.Error, (o, c, _) => failNext = true);
}
await T("stop while paused", X, (c, s) => s == "" && c.Monitor.State == ScriptState.Stopped, (o, c, t) => { c.Pause(); t.CancelAfter(500); });
exposureMs = 60000;
await T("stop during an exposure", D + X + X, (c, s) => s == "expose 1s" && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(500));
await T("stop, script swallows it", "while(true){try{" + X + "}catch(e){}}", (c, s) => s == "expose 1s" && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(500));
await T("stop an endless loop", "while(true){}", (c, s) => S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(500));
await T("skip only the script", X, (c, s) => c.Status != SequenceEntityStatus.RUNNING && c.Triggers.Count == 0, (o, c, t) => Task.Delay(500).ContinueWith(_ => c.Interrupt()));
Console.WriteLine($"catalog prototype untouched: {((TakeExposure)items[0]).ExposureTime == 0}");
// Blocks: targets, conditions, cleanup, parallel
exposureMs = 50; trace.Clear();
const string G = "nina.conditions.Gate({CloseAfterMs:400})", M31 = "nina.target('M31',{ra:'00:42:44',dec:'+41:16:09',rotation:30},async()=>{";
bool Seen(string s) => trace.Contains(s);
await T("a target reaches instructions, and ends with its block", "nina.log('got '+await " + M31 + "await nina.Where({Tag:'in'});return 7;}));await nina.Where({Tag:'out'});", (c, s) => Seen("in M31 0.7122 41.2692 30") && Seen("out none") && c.Log.Contains("got 7") && S(c, SequenceEntityStatus.FINISHED));
await T("an array of framed panels, each its own target", "const p=[{name:'M31 Panel 1',ra:'21:01:31.26',dec:'+51:34:12.3',rotation:330},{name:'M31 Panel 2',ra:'20:56:02.56',dec:'-00:04:30.0',rotation:12}];for(const panel of p){await nina.target(panel.name,panel,async()=>{await nina.Where({Tag:'in'});});}", (c, s) => Seen("in M31 Panel 1 21.0254 51.5701 330") && Seen("in M31 Panel 2 20.9340 -0.0750 12") && S(c, SequenceEntityStatus.FINISHED));
await T("a negative declination, numbers, targets inside helpers", "async function f(){await nina.Where({Tag:'neg'});}await nina.target('S',{ra:5.5,dec:'-00° 30\\' 00\"'},f);await nina.target('N',{ra:'5h 30m',dec:-12.5},f);", (c, s) => Seen("neg S 5.5000 -0.5000 0") && Seen("neg N 5.5000 -12.5000 0"));
await T("a target position that makes no sense", "for(const w of [{ra:'25:00:00',dec:1},{ra:'-1',dec:1},{ra:1,dec:'91'},{ra:1},{ra:'1:75',dec:1}])try{await nina.target('x',w,async()=>{});nina.log('BAD')}catch(e){nina.log(e.message)}", (c, s) => !c.Log.Contains("BAD") && c.Log.Contains("Right ascension is in hours"));
await T("coordinates in the script win over the target's", "await " + M31 + "await nina.Slew({Tag:'own',Coordinates:{RAHours:3,DecDegrees:-5,DecMinutes:30}});await nina.Slew({Tag:'target'});});await nina.Slew({Tag:'alone',Coordinates:{RAHours:4}});", (c, s) => Seen("own 3.0000 -5.5000 False") && Seen("target 0.7122 41.2692 True") && Seen("alone 4.0000 0.0000 False"));
await T("a trigger ends with its block", "await nina.block(async()=>{" + D + X + X + "});" + X + X, (c, s) => s == "expose 1s | dither | expose 1s | expose 1s | expose 1s" && S(c, SequenceEntityStatus.FINISHED));
await T("an outer trigger reaches into blocks", D + "await nina.block(async()=>{" + X + "await nina.block(async()=>{" + X + "});});" + X, (c, s) => s == "expose 1s | dither | expose 1s | dither | expose 1s");
await T("a trigger can be removed", "const t=" + D + X + X + "t.remove();" + X, (c, s) => s == "expose 1s | dither | expose 1s | expose 1s");
await T("loopWhile counts with a loop condition", "nina.log('did '+await nina.loopWhile(nina.conditions.LoopCondition({Iterations:3}),async i=>{nina.log('pass '+i);" + X + "}));" + X, (c, s) => s == "expose 1s | expose 1s | expose 1s | expose 1s" && c.Log.Contains("pass 2") && c.Log.Contains("did 3") && S(c, SequenceEntityStatus.FINISHED));
await T("a condition ends a pass between instructions", "await nina.loopWhile([nina.conditions.LoopCondition({Iterations:9}),nina.conditions.StopAfter({Left:3})],async()=>{" + X + X + "nina.log('pass');});nina.log('after');", (c, s) => s == "expose 1s | expose 1s | expose 1s" && c.Log.Split("pass").Length == 2 && c.Log.Contains("after") && S(c, SequenceEntityStatus.FINISHED));
await T("when asks once, in the current target", "nina.log('open '+nina.when.Gate({})+' '+nina.when.Gate({Shut:true}));try{nina.when.LoopCondition({Iterations:1})}catch(e){nina.log(e.message)}try{nina.when.Gate({Broken:true})}catch(e){nina.log(e.message)}", (c, s) => c.Log.Contains("open true false") && c.Log.Contains("only works in nina.loopWhile") && c.Log.Contains("Gate failed"));
exposureMs = 60000;
await T("a condition's watchdog ends a running instruction", "try{nina.log('n '+await nina.loopWhile(" + G + ",async()=>{await nina.block(async()=>{" + X + "});nina.log('BAD')}));}catch(e){nina.log('BAD '+e)}nina.log('after');", (c, s) => s == "expose 1s" && !c.Log.Contains("BAD") && c.Log.Contains("n 0") && c.Log.Contains("after") && S(c, SequenceEntityStatus.FINISHED));
await T("a script that ignores the end of its loop cannot go on", "await nina.loopWhile(" + G + ",async()=>{for(let i=0;i<5;i++)try{" + X + "}catch{}});nina.log('after');", (c, s) => s == "expose 1s" && c.Log.Contains("after"));
await T("cleanup after a condition", "await nina.loopWhile(" + G + ",async()=>{nina.atEnd(async()=>{await nina.Where({Tag:'clean'})});" + X + "});nina.log('after');", (c, s) => trace.Count(t => t == "clean none") == 1 && c.Log.Contains("after"));
await T("cleanup after Stop, last first, with its target", "nina.atEnd(async()=>{await nina.Where({Tag:'first'})});await " + M31 + "nina.atEnd(async()=>{await nina.Where({Tag:'a'})});nina.atEnd(async()=>{await nina.WaitForTimeSpan({Time:1});await nina.block(async()=>{await nina.Where({Tag:'b'})})});" + X + "});", (c, s) => string.Join(",", trace) == "b M31 0.7122 41.2692 30,a M31 0.7122 41.2692 30,first none" && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(400));
await T("cleanup after an endless loop is stopped", "nina.atEnd(async()=>{await nina.Where({Tag:'c'})});await nina.block(async()=>{nina.atEnd(async()=>{await nina.Where({Tag:'d'})});while(true){}});", (c, s) => string.Join(",", trace) == "d none,c none" && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(400));
await T("cleanup when the script swallows Stop", "nina.atEnd(async()=>{await nina.Where({Tag:'c'})});while(true){try{" + X + "}catch{}}", (c, s) => string.Join(",", trace) == "c none" && s == "expose 1s", (o, c, t) => t.CancelAfter(400));
await T("cleanup time limit after Stop", "nina.atEnd(async()=>{await nina.Where({Tag:'next'})});nina.atEnd(async()=>{await nina.WaitForTimeSpan({Time:60})},{minutes:0.01});" + X, (c, s) => Seen("next none") && c.Log.Contains("after its limit"), (o, c, t) => t.CancelAfter(400));
await T("a second stop skips the cleanup", "nina.atEnd(async()=>{await nina.Where({Tag:'never'})});nina.atEnd(async()=>{await nina.WaitForTimeSpan({Time:60})});" + X, (c, s) => trace.IsEmpty && c.Log.Contains("Cleanup stopped") && c.Monitor.State == ScriptState.Stopped, (o, c, t) => { t.CancelAfter(400); Task.Delay(1500).ContinueWith(_ => c.ForceStop()); });
await T("an endless loop in the cleanup is ended", "nina.atEnd(async()=>{await nina.Where({Tag:'next'})});nina.atEnd(async()=>{while(true){}},{minutes:0.01});" + X, (c, s) => Seen("next none") && c.Log.Contains("Cleanup"), (o, c, t) => t.CancelAfter(400));
await T("nina calls in finally after Stop point to atEnd", "try{" + X + "}finally{try{" + X + "}catch(e){nina.log(e.message)}}", (c, s) => s == "expose 1s" && c.Log.Contains("nina.atEnd"), (o, c, t) => t.CancelAfter(400));
await T("stop inside a target without cleanup", "await " + M31 + X + "});", (c, s) => s == "expose 1s" && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(400));
await T("stop during parallel branches", "nina.atEnd(async()=>{await nina.Where({Tag:'c'})});await nina.parallel(async()=>{" + X + "},async()=>{await nina.WaitForTimeSpan({Time:60})});", (c, s) => Seen("c none") && S(c, SequenceEntityStatus.CREATED), (o, c, t) => t.CancelAfter(400));
exposureMs = 300;
await T("cleanup after an error, the error is kept", "nina.atEnd(async()=>{throw new Error('second')});await nina.block(async()=>{nina.atEnd(async()=>{await nina.Where({Tag:'c'})});\nnull.foo;});", (c, s) => Seen("c none") && c.Log.Contains("null") && c.Log.Contains("Cleanup failed: Error: second") && c.Monitor.MainLines[1].Mark == LineMark.Error && S(c, SequenceEntityStatus.FAILED));
await T("a failed cleanup fails a good script", "nina.atEnd(async()=>{\nthrow new Error('oops')});", (c, s) => c.Log.Contains("Stopped: Error: oops") && S(c, SequenceEntityStatus.FAILED));
await T("cleanup runs in each pass", "for(const n of [1,2])await nina.block(async()=>{nina.atEnd(async()=>nina.log('end '+n));" + X + "});", (c, s) => c.Log.Contains("end 1") && c.Log.Contains("end 2"));
await T("parallel runs side by side and keeps targets apart", "const r=await nina.parallel(async()=>{await " + M31 + X + "await nina.Where({Tag:'p'});});return 1;},async()=>{await nina.WaitForTimeSpan({Time:1});await nina.Where({Tag:'q'});" + X + "return 2;});nina.log(r);", (c, s) => Seen("p M31 0.7122 41.2692 30") && Seen("q none") && c.Log.Contains("[1,2]") && S(c, SequenceEntityStatus.FINISHED));
await T("parallel waits for all, then gives the first failure", "try{await nina.parallel(async()=>{throw new Error('left')},async()=>{" + X + "nina.log('right done')});}catch(e){nina.log('caught '+e.message)}" + X, (c, s) => c.Log.Contains("right done") && c.Log.Contains("caught left") && s == "expose 1s | expose 1s");
await T("one trigger for two branches", D + "await nina.parallel(async()=>{" + X + X + "},async()=>{await nina.Where({Tag:'z'});});", (c, s) => s == "expose 1s | dither | expose 1s" && c.Monitor.Events.Count(e => e.Kind == EventKind.Trigger) == 1);
await T("skip ends both branches' instructions", "await nina.parallel(async()=>{" + X + "},async()=>{await nina.WaitForTimeSpan({Time:60})});", (c, s) => c.Monitor.Events.Count(e => e.Result.StartsWith("skipped")) == 2 && S(c, SequenceEntityStatus.FINISHED), (o, c, t) => { exposureMs = 60000; Task.Delay(700).ContinueWith(_ => c.SkipInstruction()); });
// NINA's own altitude condition, on a site at 0 N, 0 E, where a target on the equator sinks a quarter of a degree a minute
const string SKY = "const d=Date.now()/86400000+2440587.5-2451545,lst=(((18.697374558+24.06570982441908*d)%24)+24)%24,years=Date.now()/31557600000-30,at=(h)=>({ra:(lst-h-years*3.075/3600+48)%24,dec:-years*20.04*Math.cos((lst-h)*15*Math.PI/180)/3600});\n";
exposureMs = 60000;
await T("a target that sinks below its limit ends the exposure", SKY + "await nina.target('West',at(4),async()=>{const c=o=>({Data:{Offset:o}});nina.log('up',nina.when.AltitudeCondition(c(29.95)),nina.when.AltitudeCondition(c(31)),nina.when.AboveHorizonCondition());const t=Date.now();await nina.loopWhile(nina.conditions.AltitudeCondition(c(29.95)),async()=>{" + X + "});nina.log('seconds '+(Date.now()-t>3000&&Date.now()-t<19000));});await nina.target('Down',at(8),async()=>{nina.log('down '+nina.when.AboveHorizonCondition());});", (c, s) => c.Log.Contains("up true false true") && c.Log.Contains("seconds true") && c.Log.Contains("down false") && s == "expose 1s");
exposureMs = 50;
await T("a block without await", "nina.block(async()=>{" + X + "});", (c, s) => c.Log.Contains("await is missing") && S(c, SequenceEntityStatus.FAILED));
await T("a block beside a running instruction", "const a=nina.TakeExposure({ExposureTime:1});try{await nina.block(async()=>{});}catch(e){nina.log(e.message)}await a;", (c, s) => c.Log.Contains("nina.block was started while") && S(c, SequenceEntityStatus.FINISHED));
await T("an instruction left running in a block", "await nina.block(async()=>{nina.TakeExposure({ExposureTime:1})});", (c, s) => c.Log.Contains("await is missing") && S(c, SequenceEntityStatus.FAILED));
await T("an error deep in blocks keeps its line", "await " + M31 + "\nawait nina.loopWhile(nina.conditions.LoopCondition({Iterations:1}),async()=>{\n" + X + "\n});});", (c, s) => c.Monitor.MainLines[2].Mark == LineMark.Error && S(c, SequenceEntityStatus.FAILED), (o, c, _) => failNext = true);
await T("cleanup leaves the failed line marked", "nina.atEnd(async()=>{await nina.Where({Tag:'c'})});\nawait nina.block(async()=>{\n" + X + "\n});", (c, s) => c.Monitor.MainLines[2].Mark == LineMark.Error && c.Monitor.MainLines[1].Mark == LineMark.Caller && c.Log.Contains(":3:") && Seen("c none"), (o, c, _) => failNext = true);
await T("pause inside a target", "await " + M31 + X + "});", (c, s) => s == "expose 1s" && S(c, SequenceEntityStatus.FINISHED), (o, c, t) => { c.Pause(); Task.Delay(500).ContinueWith(_ => c.Resume()); });
await T("a condition outside the script ends its blocks", "await " + M31 + "nina.atEnd(async()=>{await nina.Where({Tag:'c'})});while(true)" + X + "});nina.log('BAD')", (c, s) => s == "expose 1s | expose 1s" && !c.Log.Contains("BAD") && Seen("c M31 0.7122 41.2692 30") && S(c, SequenceEntityStatus.FINISHED), (o, c, _) => o.Add(new StopAfter { Left = 2 }));
await T("time conditions by name", "nina.log(await nina.loopWhile(nina.conditions.TimeSpanCondition({Seconds:3}),async()=>{" + X + "})>2);", (c, s) => c.Log.Contains("true"));
// Settings that need more than a plain value
{
    var night = Fake.Make<NINA.Astrometry.Interfaces.INighttimeCalculator>((_, _) => null);
    var c = new Catalog(new ISequenceItem[] { }, trig, new ISequenceCondition[] { new TimeCondition(new List<NINA.Sequencer.Utility.DateTimeProvider.IDateTimeProvider> { new NINA.Sequencer.Utility.DateTimeProvider.TimeProvider(night), new NINA.Sequencer.Utility.DateTimeProvider.DawnProvider(night) }), new AltitudeCondition(profile), new TimeSpanCondition() }, profile);
    void Check(string title, Func<bool> ok) { bool r; string why = ""; try { r = ok(); } catch (Exception e) { r = false; why = e.ToString(); } if (!r) failed++; Console.WriteLine($"{(r ? "PASS" : "FAIL")} {title} {why}"); }
    Check("dawn by name", () => ((TimeCondition)c.Condition("TimeCondition", "{SelectedProvider:'Dawn',MinutesOffset:-10}")) is { SelectedProvider: NINA.Sequencer.Utility.DateTimeProvider.DawnProvider, MinutesOffset: -10 });
    Check("a wrong name lists the right ones", () => { try { c.Condition("TimeCondition", "{SelectedProvider:'Dwan'}"); return false; } catch (ArgumentException e) { return e.Message.Contains("Time, Dawn"); } });
    Check("altitude limit", () => ((AltitudeCondition)c.Condition("AltitudeCondition", "{Data:{Offset:35}}")).Data.Offset == 35 && ((AltitudeCondition)c.Condition("AltitudeCondition", "{}")).Data.Offset != 35);
    Check("seconds alone are seconds", () => ((TimeSpanCondition)c.Condition("TimeSpanCondition", "{Seconds:5}")).RemainingTime == TimeSpan.FromSeconds(5));
}
// Positions given by a script
{
    var c = new Catalog(new ISequenceItem[] { new NINA.Sequencer.SequenceItem.Telescope.SlewScopeToAltAz(profile, null!, null!), new NINA.Sequencer.SequenceItem.Telescope.SlewScopeToRaDec(null!, null!) }, trig, conds, profile);
    double Dec(string j) => ((NINA.Sequencer.SequenceItem.Telescope.SlewScopeToRaDec)c.Item("SlewScopeToRaDec", "{Coordinates:" + j + "}")).Coordinates.Coordinates.Dec;
    NINA.Astrometry.TopocentricCoordinates Alt(string j) => ((NINA.Sequencer.SequenceItem.Telescope.SlewScopeToAltAz)c.Item("SlewScopeToAltAz", "{Coordinates:" + j + "}")).Coordinates.Coordinates;
    void Check(string title, Func<bool> ok) { bool r; string why = ""; try { r = ok(); } catch (Exception e) { r = false; why = e.Message; } if (!r) failed++; Console.WriteLine($"{(r ? "PASS" : "FAIL")} {title} {why}"); }
    bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;
    Check("dec -5 30 is -5.5", () => Near(Dec("{DecDegrees:-5,DecMinutes:30}"), -5.5));
    Check("dec minutes first", () => Near(Dec("{DecMinutes:30,DecDegrees:-5}"), -5.5));
    Check("dec -0 30 with NegativeDec last", () => Near(Dec("{DecDegrees:0,DecMinutes:30,NegativeDec:true}"), -0.5));
    Check("dec +41 16 9", () => Near(Dec("{DecDegrees:41,DecMinutes:16,DecSeconds:9}"), 41 + 16 / 60.0 + 9 / 3600.0));
    Check("alt az", () => { var a = Alt("{AzDegrees:178,AzMinutes:50,AltDegrees:60}"); return Near(a.Azimuth.Degree, 178 + 50 / 60.0) && Near(a.Altitude.Degree, 60); });
    Check("alt az does not leak into the next call", () => Near(Alt("{AltDegrees:10}").Azimuth.Degree, 0));
    Check("misspelled coordinate", () => { try { Dec("{DecDegree:5}"); return false; } catch (Exception e) { return e.Message.Contains("DecDegree"); } });
}
Console.WriteLine(failed == 0 ? "ALL PASS" : $"{failed} FAILED"); Environment.Exit(failed);

// Writes a simulator-only profile and a sequence that runs the script, using NINA's own serializers
// Profiles for the meridian flip test (survey pictures, plate solving) and the autofocus test (stars that follow the focuser)
static void MakeRigProfile(string dir, string test) {
    var flip = test != "autofocus-test";
    var p = new NINA.Profile.Profile($"JavaScript {test} (simulators only)") { Id = Guid.Parse("0a5c1b52-9f0e-4a57-8d3c-6e2f4b7c9d10") };
    p.CameraSettings.Id = flip ? "4C0BBF74-0D95-41F6-AAD8-D6D58668CF2C" : "NinaJsStarCamera"; p.CameraSettings.PixelSize = 3.76;
    p.TelescopeSettings.Id = "ASCOM.Simulator.Telescope"; p.TelescopeSettings.FocalLength = 500; p.TelescopeSettings.TelescopeLocationSyncDirection = TelescopeLocationSyncDirection.TOAPPLICATION;
    p.FocuserSettings.Id = "ASCOM.Simulator.Focuser"; p.GuiderSettings.GuiderName = "NinaJsLogGuider";
    p.FocuserSettings.AutoFocusStepSize = 100; p.FocuserSettings.AutoFocusInitialOffsetSteps = 4; p.FocuserSettings.AutoFocusExposureTime = 1;
    p.FocuserSettings.AutoFocusCurveFitting = AFCurveFittingEnum.HYPERBOLIC; p.FocuserSettings.AutoFocusDisableGuiding = true;
    var m = p.MeridianFlipSettings; m.MinutesAfterMeridian = 0.5; m.MaxMinutesAfterMeridian = 1; m.SettleTime = 5; m.UseSideOfPier = true; m.Recenter = flip; m.AutoFocusAfterFlip = !flip;
    p.PlateSolveSettings.ASTAPLocation = @"C:\Program Files\astap\astap.exe"; p.PlateSolveSettings.NumberOfAttempts = 2; p.PlateSolveSettings.ReattemptDelay = 0.2;
    p.ImageFileSettings.FilePath = @"C:\NINAJS-test-images";
    if (test == "blocks-test") p.ImageFileSettings.FilePattern = "$$TARGETNAME$$\\$$DATETIME$$_$$FRAMENR$$";
    if (test == "pause-test") {
        // A snapshot with another filter than the script's
        flip = false; p.FilterWheelSettings.Id = "ASCOM.Simulator.FilterWheel"; p.ImageFileSettings.FilePath = @"C:\NINAJS-test\images"; p.ImageFileSettings.FilePattern = "$$DATETIME$$_$$FILTER$$_$$IMAGETYPE$$_$$EXPOSURETIME$$";
        var names = new[] { "L", "Ha", "OIII" }.Select((n, i) => new NINA.Core.Model.Equipment.FilterInfo(n, 0, (short)i)).ToList(); names.ForEach(p.FilterWheelSettings.FilterWheelFilters.Add); p.SnapShotControlSettings.Filter = names[0];
        p.SnapShotControlSettings.ExposureDuration = 25; p.SnapShotControlSettings.Save = true;
    }
    if (flip) p.PluginSettings.SetValue(Guid.Parse("65CA9FD7-8984-4609-B206-86F3F9E8C19D"), "Type", "SKYSURVEY");
    p.PluginSettings.SetValue(Guid.Parse("5d1b8f0e-6c0f-4f0b-9a51-2f3c8a7e41d6"), "LastScript", $@"\\tsclient\NINAJS\{test}.js");
    using var f = File.Create(Path.Combine(dir, test + ".profile")); new System.Runtime.Serialization.DataContractSerializer(typeof(NINA.Profile.Profile)).WriteObject(f, p);
}

static void MakeFiles(string dir) {
    var p = new NINA.Profile.Profile("JavaScript proof (simulators only)") { Id = Guid.Parse("0a5c1b52-9f0e-4a57-8d3c-6e2f4b7c9d10") };
    p.CameraSettings.Id = "4C0BBF74-0D95-41F6-AAD8-D6D58668CF2C"; p.CameraSettings.PixelSize = 3.76;
    p.TelescopeSettings.Id = "ASCOM.Simulator.Telescope"; p.TelescopeSettings.FocalLength = 500; p.TelescopeSettings.TelescopeLocationSyncDirection = TelescopeLocationSyncDirection.NOSYNC;
    p.GuiderSettings.GuiderName = "Direct_Guider"; p.GuiderSettings.SettleTime = 1;
    p.ImageFileSettings.FilePath = @"C:\NINAJS-test-images";
    p.PluginSettings.SetValue(Guid.Parse("5d1b8f0e-6c0f-4f0b-9a51-2f3c8a7e41d6"), "LastScript", @"\\tsclient\NINAJS\panel-demo.js");
    using (var f = File.Create(Path.Combine(dir, p.Id + ".profile"))) new System.Runtime.Serialization.DataContractSerializer(typeof(NINA.Profile.Profile)).WriteObject(f, p);
    var root = new SequenceRootContainer { Name = "JavaScript proof" };
    var target = new TargetAreaContainer(); root.Add(new StartAreaContainer()); root.Add(target); root.Add(new EndAreaContainer());
    target.Add(new ScriptContainer(null!) { Name = "JavaScript", ScriptFile = @"\\tsclient\NINAJS\nina-test.js" });
    File.WriteAllText(Path.Combine(dir, "proof-sequence.json"), new NINA.Sequencer.Serialization.SequenceJsonConverter(Fake.Make<NINA.Sequencer.ISequencerFactory>((_, _) => null)).Serialize(root));
}

public class Where : SequenceItem {
    public static readonly ConcurrentQueue<string> Seen = new();
    [Newtonsoft.Json.JsonProperty] public string Tag { get; set; } = "";
    public override object Clone() => new Where { Tag = Tag };
    public override Task Execute(IProgress<ApplicationStatus> p, CancellationToken t) { var c = NINA.Sequencer.Utility.ItemUtility.RetrieveContextCoordinates(Parent); var n = c == null ? null : Set(Parent); Seen.Enqueue(FormattableString.Invariant($"{Tag} {(c == null ? "none" : $"{n!.Target.TargetName} {c.Coordinates.RA:0.0000} {c.Coordinates.Dec:0.0000} {c.PositionAngle:0}")}")); return Task.CompletedTask; }
    static IDeepSkyObjectContainer Set(ISequenceContainer c) => c as IDeepSkyObjectContainer ?? Set(c.Parent);
}
/// <summary>Takes its position from the target as NINA's SlewScopeToRaDec does.</summary>
/// <summary>Checks its folders exactly as Remote Copy's RobocopyStart does.</summary>
public class CopyStart : SequenceItem, NINA.Sequencer.Validations.IValidatable {
    public static Func<string, int> Slow = _ => 0; public static Action<string> Ran = _ => { };
    string src = "", dst = ""; bool srcExists, dstExists; int counter;
    [Newtonsoft.Json.JsonProperty] public string Src { get => src; set { src = value; Check(src, r => srcExists = r); } }
    [Newtonsoft.Json.JsonProperty] public string Dst { get => dst; set { dst = value; Check(dst, r => dstExists = r); } }
    void Check(string path, Action<bool> set) {
        if (string.IsNullOrEmpty(path)) { set(false); return; }
        counter++;
        Task.Run(() => { int mine = counter; Thread.Sleep(Slow(path)); if (mine == counter) set(!path.Contains("missing")); });
    }
    public IList<string> Issues { get; set; } = new List<string>();
    public bool Validate() { var i = new List<string>(); if (!srcExists) i.Add("source folder does not exist"); if (!dstExists) i.Add("destination folder does not exist"); Issues = i; return i.Count == 0; }
    public override object Clone() => new CopyStart { Src = Src, Dst = Dst };
    public override Task Execute(IProgress<ApplicationStatus> p, CancellationToken t) { Ran($"copy {src} to {dst}"); return Task.CompletedTask; }
}
/// <summary>Like Powerups' When triggers: the user fills Instructions.</summary>
public class WhenLost : SequenceTrigger {
    [Newtonsoft.Json.JsonProperty] public int Every { get; set; } = 1; [Newtonsoft.Json.JsonProperty] public SequentialContainer Instructions { get; protected set; } = new();
    bool busy; ISequenceItem? last;
    public override object Clone() => new WhenLost { Every = Every, Name = Name, Instructions = (SequentialContainer)Instructions.Clone() };
    public override void AfterParentChanged() => Instructions?.AttachNewParent(Parent);
    public override bool ShouldTrigger(ISequenceItem p, ISequenceItem n) { if (busy || ReferenceEquals(last, n) || n is FunctionItemLook) return false; last = n; return true; }
    public override async Task Execute(ISequenceContainer c, IProgress<ApplicationStatus> p, CancellationToken t) { busy = true; try { TriggerRunner = Instructions; Instructions.ResetAll(); await TriggerRunner.Run(p, t); } finally { busy = false; } }
    abstract class FunctionItemLook : SequenceItem { }
}
/// <summary>Like Powerups' own meridian flip: a filled list that the user can change, with work of its own around it.</summary>
public class OwnFlip : SequenceTrigger {
    public class Steps : SequentialContainer { public override object Clone() { var s = new Steps(); foreach (var i in Items) s.Add((ISequenceItem)i.Clone()); return s; } }
    public static Action<string> Ran = _ => { }; bool done;
    public OwnFlip() { TriggerRunner = new Steps(); TriggerRunner.Add((ISequenceItem)new WaitForTimeSpan { Time = 9 }); }
    public override object Clone() => new OwnFlip { TriggerRunner = (SequentialContainer)TriggerRunner.Clone() };
    public override void AfterParentChanged() => TriggerRunner?.AttachNewParent(Parent);
    public override bool ShouldTrigger(ISequenceItem p, ISequenceItem n) => !done;
    public override async Task Execute(ISequenceContainer c, IProgress<ApplicationStatus> p, CancellationToken t) { done = true; Ran("before flip"); await TriggerRunner.Run(p, t); Ran("after flip"); }
}
public class DIYTrigger : SequenceTrigger { public override object Clone() => new DIYTrigger(); public override bool ShouldTrigger(ISequenceItem p, ISequenceItem n) => false; public override Task Execute(ISequenceContainer c, IProgress<ApplicationStatus> p, CancellationToken t) => Task.CompletedTask; }
/// <summary>Like Powerups' instructions that hold others.</summary>
public class OnceOnly : SequenceItem {
    [Newtonsoft.Json.JsonProperty] public SequentialContainer Instructions { get; protected set; } = new();
    public override object Clone() => new OnceOnly { Instructions = (SequentialContainer)Instructions.Clone() };
    public override void AfterParentChanged() => Instructions?.AttachNewParent(Parent);
    public override Task Execute(IProgress<ApplicationStatus> p, CancellationToken t) => Instructions.Run(p, t);
}
public class Pick : SequenceItem {
    [Newtonsoft.Json.JsonProperty] public bool Yes { get; set; } [Newtonsoft.Json.JsonProperty] public SequentialContainer Instructions { get; protected set; } = new(); [Newtonsoft.Json.JsonProperty] public SequentialContainer ElseInstructions { get; protected set; } = new();
    public override object Clone() => new Pick { Yes = Yes, Instructions = (SequentialContainer)Instructions.Clone(), ElseInstructions = (SequentialContainer)ElseInstructions.Clone() };
    public override void AfterParentChanged() { Instructions?.AttachNewParent(Parent); ElseInstructions?.AttachNewParent(Parent); }
    public override Task Execute(IProgress<ApplicationStatus> p, CancellationToken t) => (Yes ? Instructions : ElseInstructions).Run(p, t);
}
public class Elements(IEnumerable<ISequenceItem> items, IEnumerable<ISequenceTrigger> triggers, IEnumerable<ISequenceCondition> conditions) : NINA.Sequencer.ISequencerFactory {
    public IList<ISequenceCondition> Conditions { get; } = conditions.ToList(); public IList<ISequenceContainer> Container { get; } = items.OfType<ISequenceContainer>().ToList(); public IList<ISequenceItem> Items { get; } = items.ToList(); public IList<ISequenceTrigger> Triggers { get; } = triggers.ToList();
    public IList<NINA.Sequencer.Utility.DateTimeProvider.IDateTimeProvider> DateTimeProviders { get; } = [];
    public System.ComponentModel.ICollectionView ItemsView => null!; public System.ComponentModel.ICollectionView InstructionsView => null!; public System.ComponentModel.ICollectionView ConditionsView => null!; public System.ComponentModel.ICollectionView TriggersView => null!; public string ViewFilter { get; set; } = "";
    static T Get<T>(System.Collections.IEnumerable all) => all.OfType<T>().Where(x => x!.GetType() == typeof(T)).Select(x => (T)((ICloneable)x!).Clone()).FirstOrDefault()!;
    public T GetCondition<T>() where T : ISequenceCondition => Get<T>(Conditions); public T GetContainer<T>() where T : ISequenceContainer => Get<T>(Container); public T GetItem<T>() where T : ISequenceItem => Get<T>(Items); public T GetTrigger<T>() where T : ISequenceTrigger => Get<T>(Triggers);
}
public class Slew : SequenceItem {
    [Newtonsoft.Json.JsonProperty] public string Tag { get; set; } = ""; [Newtonsoft.Json.JsonProperty] public bool Inherited { get; set; }
    [Newtonsoft.Json.JsonProperty] public NINA.Astrometry.InputCoordinates Coordinates { get; set; } = new();
    public override object Clone() => new Slew { Tag = Tag };
    public override void AfterParentChanged() { if (NINA.Sequencer.Utility.ItemUtility.RetrieveContextCoordinates(Parent) is { } c) { Coordinates.Coordinates = c.Coordinates; Inherited = true; } else Inherited = false; }
    public override Task Execute(IProgress<ApplicationStatus> p, CancellationToken t) { Where.Seen.Enqueue(FormattableString.Invariant($"{Tag} {Coordinates.Coordinates.RA:0.0000} {Coordinates.Coordinates.Dec:0.0000} {Inherited}")); return Task.CompletedTask; }
}
/// <summary>Like NINA's time and safety conditions: ends its set by itself.</summary>
public class Gate : SequenceCondition {
    [Newtonsoft.Json.JsonProperty] public int CloseAfterMs { get; set; } [Newtonsoft.Json.JsonProperty] public bool Shut { get; set; } [Newtonsoft.Json.JsonProperty] public bool Broken { get; set; }
    public override object Clone() => new Gate { CloseAfterMs = CloseAfterMs, Shut = Shut, Broken = Broken };
    public override void SequenceBlockInitialize() { if (CloseAfterMs > 0) Task.Delay(CloseAfterMs).ContinueWith(_ => { Shut = true; if (Parent?.Status == SequenceEntityStatus.RUNNING && NINA.Sequencer.Utility.ItemUtility.IsInRootContainer(Parent)) Parent.Interrupt(); }); }
    public override bool Check(ISequenceItem p, ISequenceItem n) => Broken ? throw new Exception("no sensor") : !Shut;
}
public class StopAfter : SequenceCondition { [Newtonsoft.Json.JsonProperty] public int Left { get; set; }  public override object Clone() => new StopAfter { Left = Left }; public override bool Check(ISequenceItem p, ISequenceItem n) { if (n is TakeExposure) Left--; return Left >= 0; } }
public class Fake : DispatchProxy {
    Func<string, object?[]?, object?> f = null!;
    public static T Make<T>(Func<string, object?[]?, object?> f) where T : class { var p = Create<T, Fake>(); ((Fake)(object)p).f = f; return p; }
    protected override object? Invoke(MethodInfo? m, object?[]? a) {
        var r = f(m!.Name, a); if (r != null || m.ReturnType == typeof(void)) return r;
        if (m.ReturnType == typeof(Task)) return Task.CompletedTask;
        if (m.ReturnType.IsInterface && !m.ReturnType.IsGenericType) return typeof(Fake).GetMethod("Make")!.MakeGenericMethod(m.ReturnType).Invoke(null, new object[] { (Func<string, object?[]?, object?>)((_, _) => null) });
        return m.ReturnType.IsValueType ? Activator.CreateInstance(m.ReturnType) : null;
    }
}

namespace Other { public class TakeExposure : SequenceItem { public static Action Ran = () => { }; public override object Clone() => new TakeExposure(); public override Task Execute(IProgress<ApplicationStatus> p, CancellationToken t) { Ran(); return Task.CompletedTask; } } }
