// Test equipment only: a camera whose stars blur with the focuser's distance from best focus, and a guider that logs what it is asked to do.
using System.ComponentModel.Composition;
using System.Reflection;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Interfaces;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Plugin;
using NINA.Plugin.Interfaces;
using NINA.Sequencer.SequenceItem;

[assembly: Guid("c3a9d5e2-7b14-4f0a-9d2e-51b6f08e7a34")]
[assembly: AssemblyTitle("JavaScript tests: simulators")]
[assembly: AssemblyDescription("Test-only camera with stars that defocus, and a logging guider")]
[assembly: AssemblyCompany("Proof of concept")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.2.0.9001")]

namespace NinaJsSimulators;

[Export(typeof(IPluginManifest))]
public class SimulatorsPlugin : PluginBase { }

/// <summary>What the simulated sky does right now. Scripts change it with nina.SimulatedSky({...}).</summary>
static class Sky {
    public static double BestFocus = 10000, DriftPerFrame;
    public static bool Clouds;
    public static void Log(string s) => Logger.Info("SIM " + s);
}

[ExportMetadata("Name", "Simulated sky")]
[ExportMetadata("Description", "Sets best focus, focus drift per light frame and clouds for the test camera")]
[ExportMetadata("Icon", "ScriptSVG")]
[ExportMetadata("Category", "JavaScript tests")]
[Export(typeof(ISequenceItem))]
[JsonObject(MemberSerialization.OptIn)]
public class SimulatedSky : SequenceItem {
    [ImportingConstructor] public SimulatedSky() { }
    [JsonProperty] public double BestFocus { get; set; } = 10000;
    [JsonProperty] public double DriftPerFrame { get; set; }
    [JsonProperty] public bool Clouds { get; set; }
    public override object Clone() => new SimulatedSky { Icon = Icon, Name = Name, Category = Category, Description = Description, BestFocus = BestFocus, DriftPerFrame = DriftPerFrame, Clouds = Clouds };
    public override Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) {
        Sky.BestFocus = BestFocus; Sky.DriftPerFrame = DriftPerFrame; Sky.Clouds = Clouds;
        Sky.Log($"sky: best focus {BestFocus}, drift {DriftPerFrame} per light frame, clouds {Clouds}");
        return Task.CompletedTask;
    }
}

[ExportMetadata("Name", "Check focus")]
[ExportMetadata("Description", "Fails when the focuser is too far from the simulated best focus")]
[ExportMetadata("Icon", "ScriptSVG")]
[ExportMetadata("Category", "JavaScript tests")]
[Export(typeof(ISequenceItem))]
[JsonObject(MemberSerialization.OptIn)]
public class CheckFocus : SequenceItem {
    readonly IFocuserMediator focuser;
    [ImportingConstructor] public CheckFocus(IFocuserMediator focuser) { this.focuser = focuser; }
    [JsonProperty] public double Within { get; set; } = 25;
    public override object Clone() => new CheckFocus(focuser) { Icon = Icon, Name = Name, Category = Category, Description = Description, Within = Within };
    public override Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) {
        var p = focuser.GetInfo().Position; var off = p - Sky.BestFocus;
        Sky.Log($"check: focuser at {p}, best focus {Sky.BestFocus:0}, off by {off:0}");
        if (Math.Abs(off) > Within) throw new SequenceEntityFailedException($"Focuser is {off:0} steps from best focus");
        return Task.CompletedTask;
    }
}

[Export(typeof(IEquipmentProvider))]
public class CameraProvider : IEquipmentProvider<ICamera> {
    readonly StarCamera camera;
    [ImportingConstructor] public CameraProvider(IFocuserMediator f, IExposureDataFactory d) { camera = new StarCamera(f, d); }
    public string Name => "JavaScript tests";
    public IList<ICamera> GetEquipment() => new List<ICamera> { camera };
}

[Export(typeof(IEquipmentProvider))]
public class GuiderProvider : IEquipmentProvider<IGuider> {
    readonly LogGuider guider = new();
    public string Name => "JavaScript tests";
    public IList<IGuider> GetEquipment() => new List<IGuider> { guider };
}

public abstract class Device : BaseINPC, IDevice {
    public bool HasSetupDialog => false;
    public abstract string Id { get; }
    public abstract string Name { get; }
    public string DisplayName => Name;
    public string Category => "JavaScript tests";
    public bool Connected { get; private set; }
    public string Description => Name;
    public string DriverInfo => "Test only";
    public string DriverVersion => "0.1";
    public Task<bool> Connect(CancellationToken token) { Connected = true; RaisePropertyChanged(nameof(Connected)); return Task.FromResult(true); }
    public virtual void Disconnect() { Connected = false; RaisePropertyChanged(nameof(Connected)); }
    public void SetupDialog() { }
    public IList<string> SupportedActions => new List<string>();
    public string Action(string actionName, string actionParameters) => throw new NotSupportedException();
    public string SendCommandString(string command, bool raw = true) => throw new NotSupportedException();
    public bool SendCommandBool(string command, bool raw = true) => throw new NotSupportedException();
    public void SendCommandBlind(string command, bool raw = true) => throw new NotSupportedException();
}

public class LogGuider : Device, IGuider {
    public override string Id => "NinaJsLogGuider";
    public override string Name => "Test guider (logs only)";
    string state = "Stopped";
    public string State { get => state; private set { state = value; RaisePropertyChanged(); } }
    public double PixelScale { get; set; } = 1;
    public bool CanClearCalibration => true;
    public bool CanSetShiftRate => false;
    public bool ShiftEnabled => false;
    public bool CanGetLockPosition => false;
    public SiderealShiftTrackingRate ShiftRate => SiderealShiftTrackingRate.Disabled;
#pragma warning disable CS0067
    public event EventHandler<IGuideStep>? GuideEvent;
#pragma warning restore CS0067
    async Task<bool> Do(string what, string? then, CancellationToken t) { Sky.Log("guider: " + what); await Task.Delay(500, t); if (then != null) State = then; return true; }
    public Task<bool> AutoSelectGuideStar() => Do("select guide star", null, default);
    public Task<bool> StartGuiding(bool c, IProgress<ApplicationStatus> p, CancellationToken t) => Do("start guiding", "Guiding", t);
    public Task<bool> StopGuiding(CancellationToken t) => Do("stop guiding", "Stopped", t);
    public Task<bool> Dither(IProgress<ApplicationStatus> p, CancellationToken t) => Do("dither", null, t);
    public Task<bool> ClearCalibration(CancellationToken t) => Do("clear calibration", null, t);
    public Task<bool> SetShiftRate(SiderealShiftTrackingRate r, CancellationToken t) => Task.FromResult(false);
    public Task<bool> StopShifting(CancellationToken t) => Task.FromResult(true);
    public Task<LockPosition> GetLockPosition() => throw new NotSupportedException();
}

public class StarCamera : Device, ICamera {
    readonly IFocuserMediator focuser; readonly IExposureDataFactory factory;
    public StarCamera(IFocuserMediator f, IExposureDataFactory d) { focuser = f; factory = d; }
    public override string Id => "NinaJsStarCamera";
    public override string Name => "Test camera (stars follow the focuser)";
    const int W = 1400, H = 1000;
    DateTime until; string type = ""; int frame;

    public void StartExposure(CaptureSequence s) { type = s.ImageType; until = DateTime.UtcNow.AddSeconds(s.ExposureTime); }
    public async Task WaitUntilExposureIsReady(CancellationToken token) { var left = until - DateTime.UtcNow; if (left > TimeSpan.Zero) await Task.Delay(left, token); }
    public void StopExposure() { }
    public void AbortExposure() { }

    public Task<IExposureData> DownloadExposure(CancellationToken token) => Task.Run<IExposureData>(() => {
        var info = focuser.GetInfo(); var position = info.Connected ? info.Position : Sky.BestFocus;
        var off = position - Sky.BestFocus; var sigma = Math.Sqrt(1.6 * 1.6 + off * off / (80.0 * 80.0));
        Sky.Log($"frame {++frame} ({type}): focuser {position}, best focus {Sky.BestFocus:0}, blur {sigma:0.00}{(Sky.Clouds ? ", clouds" : "")}");
        var image = Render(sigma, Sky.Clouds ? 0 : 90, frame);
        if (type == "LIGHT") Sky.BestFocus += Sky.DriftPerFrame;
        return factory.CreateImageArrayExposureData(image, W, H, 16, false, new ImageMetaData());
    }, token);

    static ushort[] Render(double sigma, int stars, int seed) {
        var px = new double[W * H]; var noise = new Random(seed); var sky = new Random(7);
        for (int i = 0; i < px.Length; i++) px[i] = 1000 + 25 * (noise.NextDouble() + noise.NextDouble() + noise.NextDouble() - 1.5) * 2;
        for (int s = 0; s < stars; s++) {
            double x = 60 + sky.NextDouble() * (W - 120), y = 60 + sky.NextDouble() * (H - 120), flux = 250000 * (1 + 3 * sky.NextDouble());
            int r = (int)Math.Ceiling(sigma * 5); double peak = flux / (2 * Math.PI * sigma * sigma);
            for (int j = Math.Max(0, (int)y - r); j < Math.Min(H, y + r); j++)
                for (int i = Math.Max(0, (int)x - r); i < Math.Min(W, x + r); i++)
                    px[j * W + i] += peak * Math.Exp(-((i - x) * (i - x) + (j - y) * (j - y)) / (2 * sigma * sigma));
        }
        var o = new ushort[px.Length]; for (int i = 0; i < o.Length; i++) o[i] = (ushort)Math.Clamp(px[i], 0, 65535); return o;
    }

    public bool HasShutter => false;
    public double Temperature => double.NaN;
    public double TemperatureSetPoint { get => double.NaN; set { } }
    public short BinX { get => 1; set { } }
    public short BinY { get => 1; set { } }
    public string SensorName => "Test";
    public SensorType SensorType => SensorType.Monochrome;
    public short BayerOffsetX => 0; public short BayerOffsetY => 0;
    public int CameraXSize => W; public int CameraYSize => H;
    public double ExposureMin => 0; public double ExposureMax => 3600;
    public short MaxBinX => 1; public short MaxBinY => 1;
    public double PixelSizeX => 3.76; public double PixelSizeY => 3.76;
    public bool CanSetTemperature => false;
    public bool CoolerOn { get => false; set { } }
    public double CoolerPower => double.NaN;
    public bool HasDewHeater => false;
    public bool DewHeaterOn { get => false; set { } }
    public CameraStates CameraState => CameraStates.Idle;
    public bool CanSubSample => false;
    public bool EnableSubSample { get; set; }
    public int SubSampleX { get; set; }
    public int SubSampleY { get; set; }
    public int SubSampleWidth { get; set; }
    public int SubSampleHeight { get; set; }
    public bool CanShowLiveView => false; public bool LiveViewEnabled => false;
    public bool HasBattery => false; public int BatteryLevel => -1; public int BitDepth => 16;
    public bool CanSetOffset => false; public int Offset { get => -1; set { } } public int OffsetMin => 0; public int OffsetMax => 0;
    public bool CanSetUSBLimit => false; public int USBLimit { get => -1; set { } } public int USBLimitMin => 0; public int USBLimitMax => 0; public int USBLimitStep => 0;
    public bool CanGetGain => false; public bool CanSetGain => false; public int GainMax => 0; public int GainMin => 0; public int Gain { get => -1; set { } }
    public double ElectronsPerADU => double.NaN;
    public IList<string> ReadoutModes => new List<string> { "Default" };
    public short ReadoutMode { get; set; }
    public short ReadoutModeForSnapImages { get; set; }
    public short ReadoutModeForNormalImages { get; set; }
    public IList<int> Gains => new List<int>();
    public AsyncObservableCollection<BinningMode> BinningModes { get; } = new() { new BinningMode(1, 1) };
    public void SetBinning(short x, short y) { }
    public void UpdateSubSampleArea() { }
    public void StartLiveView(CaptureSequence s) => throw new NotSupportedException();
    public Task<IExposureData> DownloadLiveView(CancellationToken token) => throw new NotSupportedException();
    public void StopLiveView() { }
}
