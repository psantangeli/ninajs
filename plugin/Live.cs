using System.Collections;
using System.Globalization;
using System.Reflection;
using Newtonsoft.Json;
using NINA.Astrometry;
using NINA.Core.Model.Equipment;
using NINA.Equipment.Equipment;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyDome;
using NINA.Equipment.Equipment.MyFilterWheel;
using NINA.Equipment.Equipment.MyFlatDevice;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Equipment.MyRotator;
using NINA.Equipment.Equipment.MySafetyMonitor;
using NINA.Equipment.Equipment.MySwitch;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Equipment.MyWeatherData;
using NINA.Equipment.Interfaces;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.Model;

namespace NinaJs;

/// <summary>What scripts can read from the equipment and from NINA's image history. Nothing here changes anything.</summary>
public class Live {
    /// <summary>Set when NINA loads the plugin.</summary>
    public static Live? Current { get; set; }

    /// <summary>The names scripts use, what NINA calls the device, and where its values come from.</summary>
    static readonly (string Name, string Title, Type Info)[] Known = [
        ("camera", "camera", typeof(CameraInfo)), ("mount", "mount", typeof(TelescopeInfo)), ("focuser", "focuser", typeof(FocuserInfo)), ("filterWheel", "filter wheel", typeof(FilterWheelInfo)),
        ("guider", "guider", typeof(GuiderInfo)), ("rotator", "rotator", typeof(RotatorInfo)), ("dome", "dome", typeof(DomeInfo)), ("flatPanel", "flat panel", typeof(FlatDeviceInfo)),
        ("safetyMonitor", "safety monitor", typeof(SafetyMonitorInfo)), ("weather", "weather source", typeof(WeatherDataInfo)), ("switches", "switch device", typeof(SwitchInfo)) ];

    public Dictionary<string, Func<DeviceInfo?>> Devices { get; init; } = new();
    /// <summary>Puts a filter back after a pause.</summary>
    public Func<NINA.Core.Model.Equipment.FilterInfo, CancellationToken, Task<NINA.Core.Model.Equipment.FilterInfo?>> ChangeFilter { get; set; } = (_, _) => throw new InvalidOperationException("NINA's filter wheel was not found");
    public Func<IImageHistoryVM?> History { get; init; } = () => null;
    /// <summary>How long NINA may take to analyse and save an image.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromMinutes(3);

    /// <summary>Texts NINA makes of other values for its pages are left out, as are its translations.</summary>
    static List<PropertyInfo> Values(Type t) => (t.IsInterface ? t.GetInterfaces().Append(t).SelectMany(i => i.GetProperties()) : t.GetProperties())
        .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && !p.IsDefined(typeof(ObsoleteAttribute)) && !p.Name.StartsWith("Localized")
            && !(p.PropertyType == typeof(string) && (p.Name.EndsWith("String") || p.Name.EndsWith("DMS"))) && !typeof(System.Windows.Input.ICommand).IsAssignableFrom(p.PropertyType))
        .GroupBy(p => p.Name).Select(g => g.Last()).OrderBy(p => p.Name is "Connected" or "Name" ? 0 : 1).ThenBy(p => p.Name).ToList();

    /// <summary>Every device and its values, for the script's own objects.</summary>
    public static string Names() => JsonConvert.SerializeObject(Known.ToDictionary(k => k.Name, k => Values(k.Info).Select(p => p.Name)));

    /// <summary>One value as it is now. Without a connection only that fact is known: the zeros NINA keeps then would mislead a script.</summary>
    public string Read(string device, string name) {
        var (_, title, type) = Known.First(k => k.Name == device);
        var info = Devices.TryGetValue(device, out var get) ? get() : null;
        if (name == "Connected") return Text(info?.Connected == true);
        if (info?.Connected != true) throw new InvalidOperationException($"nina.{device}.{name} is not known, because no {title} is connected");
        var p = Values(type).First(v => v.Name == name);
        return Text(Plain(p.GetValue(info), p.PropertyType, 3));
    }

    // --- Switches by name

    List<ISwitch> Switches() {
        if (Devices.GetValueOrDefault("switches")?.Invoke() is not SwitchInfo { Connected: true } i) throw new InvalidOperationException("No switch device is connected");
        return (i.WritableSwitches ?? Enumerable.Empty<ISwitch>()).Concat(i.ReadonlySwitches ?? Enumerable.Empty<ISwitch>()).ToList();
    }
    public List<string> SwitchNames() { try { return Switches().Select(s => s.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList(); } catch { return []; } }
    public string SwitchValue(string name) {
        var all = Switches();
        var hits = all.Where(s => s.Name == name).ToList();
        if (hits.Count == 0) hits = all.Where(s => string.Equals(s.Name?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (hits.Count > 1) throw new ArgumentException($"Several switches are called \"{name}\". Find the right one in nina.switches.WritableSwitches or nina.switches.ReadonlySwitches");
        return hits.Count == 1 ? Text(hits[0].Value) : throw new ArgumentException($"There is no switch called \"{name}\". There is: {string.Join(", ", all.Select(s => $"\"{s.Name}\""))}");
    }

    // --- Images. NINA analyses and saves an image while the next instruction already runs, and fills in its history when that is done.

    internal List<ImageHistoryPoint> All() {
        var all = History()?.ImageHistory ?? throw new InvalidOperationException("NINA's image history was not found");
        for (var n = 0; ; n++) try { return all.ToList(); } catch (Exception e) when (n < 5 && e is ArgumentException or InvalidOperationException) { Thread.Sleep(5); } // another thread is adding one
    }
    static bool Done(ImageHistoryPoint p) => !string.IsNullOrEmpty(p.LocalPath);

    public string Images(Func<ImageHistoryPoint, bool> skip) => Text(All().Where(p => Done(p) && !skip(p)).Select(Image).ToList());
    public async Task<string> LastImage(CancellationToken stop, Func<ImageHistoryPoint, bool> skip) {
        var p = All().LastOrDefault(p => !skip(p)) ?? throw new InvalidOperationException("NINA has taken no light frame or snapshot yet");
        if (!Done(p)) {
            for (var t = System.Diagnostics.Stopwatch.StartNew(); !Done(p); await Task.Delay(100, stop))
                if (t.Elapsed > Patience) throw new TimeoutException($"NINA has not finished analysing and saving the last image after {Patience.TotalMinutes:0.#} minutes. Its log may say why");
            await Task.Delay(100, stop); // the path is not the last thing NINA fills in
        }
        return Text(Image(p));
    }

    /// <summary>What is known of an image, and NaN for what is not. NINA has 0 there, which would pass for a perfect value.</summary>
    static Dictionary<string, object?> Image(ImageHistoryPoint p) => new() {
        ["Type"] = p.Type, ["Filter"] = p.Filter ?? "", ["Duration"] = p.Duration, ["HFR"] = Number(p.Stars > 0 ? p.HFR : double.NaN), ["Stars"] = p.Stars,
        ["Mean"] = Number(p.Statistics == null ? double.NaN : p.Mean), ["Median"] = Number(p.Statistics == null ? double.NaN : p.Median), ["StDev"] = Number(p.Statistics == null ? double.NaN : p.StDev), ["MAD"] = Number(p.Statistics == null ? double.NaN : p.MAD),
        ["RMS"] = Number(p.RecordedRMS is { DataPoints: > 0 } ? p.Rms : double.NaN), ["FocuserPosition"] = p.FocuserPosition, ["RotatorPosition"] = p.RotatorPosition,
        ["Target"] = p.Target?.Name ?? "", ["Time"] = Date(p.dateTime), ["Path"] = p.LocalPath };

    const string ImageShape = """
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
        """;

    // --- From NINA's objects to plain values. JSON has no NaN and no dates, so the prelude turns { $n } and { $d } into them.

    static string Text(object? v) => JsonConvert.SerializeObject(v);
    static object Number(double d) => double.IsFinite(d) ? d : new Dictionary<string, string> { ["$n"] = d.ToString(CultureInfo.InvariantCulture) switch { "NaN" => "NaN", _ => d > 0 ? "Infinity" : "-Infinity" } };
    static object Date(DateTime d) => new Dictionary<string, long> { ["$d"] = new DateTimeOffset(d.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(d, DateTimeKind.Local) : d == default ? DateTime.UnixEpoch : d).ToUnixTimeMilliseconds() };

    static object? Plain(object? v, Type declared, int depth) {
        switch (v) {
            case null: return null;
            case string or bool: return v;
            case Enum e: return e.ToString();
            case float f: return Number(double.Parse(f.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)); // 12.3, not 12.300000190734863
            case double d: return Number(d);
            case DateTime t: return Date(t);
            case TimeSpan s: return s.TotalSeconds;
            case Coordinates c: { var at = Framed.Write("", c, 0); return new { ra = at.Ra, dec = at.Dec }; }
            case TrackingRate r: return new { TrackingMode = r.TrackingMode.ToString(), r.CustomRightAscensionRate, r.CustomDeclinationRate };
            case ValueTuple<double, double> r: return new[] { Number(r.Item1), Number(r.Item2) };
            case FilterInfo f: return new { f.Name, f.Position, f.FocusOffset };
        }
        if (v.GetType().IsPrimitive || v is decimal) return v;
        if (depth == 0) return null;
        if (v is IEnumerable all) { var of = Element(declared); return all.Cast<object?>().Select(x => Plain(x, of ?? x?.GetType() ?? typeof(object), depth - 1)).ToList(); }
        // As declared: a switch may be an object of a driver, with far more inside than NINA shows
        var result = new Dictionary<string, object?>();
        foreach (var p in Values(declared == typeof(object) ? v.GetType() : Nullable.GetUnderlyingType(declared) ?? declared)) try { result[p.Name] = Plain(p.GetValue(v), p.PropertyType, depth - 1); } catch (TargetInvocationException) { }
        return result;
    }
    static Type? Element(Type t) => t.IsArray ? t.GetElementType() : t.GetInterfaces().Append(t).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];

    // --- The same as TypeScript, for the editor

    static readonly Dictionary<string, string> Units = new() {
        ["camera.Temperature"] = "Sensor temperature in °C, NaN if the camera does not tell.", ["camera.TemperatureSetPoint"] = "Target temperature in °C.", ["camera.CoolerPower"] = "In percent.", ["camera.Battery"] = "In percent.", ["camera.PixelSize"] = "In micrometres.",
        ["camera.ExposureMin"] = "In seconds.", ["camera.ExposureMax"] = "In seconds.", ["camera.LastDownloadTime"] = "In seconds.", ["camera.Gain"] = "What the camera is set to now.",
        ["mount.RightAscension"] = "In hours, in the mount's own coordinate system. `Coordinates` has J2000.", ["mount.Declination"] = "In degrees, in the mount's own coordinate system. `Coordinates` has J2000.", ["mount.Coordinates"] = "Where the mount points, in J2000, the way `nina.target` takes it.",
        ["mount.Altitude"] = "In degrees.", ["mount.Azimuth"] = "In degrees.", ["mount.SiderealTime"] = "In hours.", ["mount.TimeToMeridianFlip"] = "In hours.", ["mount.SiteElevation"] = "In metres.",
        ["focuser.Temperature"] = "In °C, NaN without a sensor.", ["focuser.Position"] = "In steps.", ["focuser.StepSize"] = "In micrometres.",
        ["guider.RMSError"] = "The guiding error that NINA shows. All 0 while nothing has been measured.", ["guider.PixelScale"] = "In arcseconds per pixel.",
        ["rotator.Position"] = "Sky angle in degrees.", ["rotator.MechanicalPosition"] = "In degrees.", ["dome.Azimuth"] = "In degrees.",
        ["weather.CloudCover"] = "In percent.", ["weather.Humidity"] = "In percent.", ["weather.DewPoint"] = "In °C.", ["weather.Temperature"] = "In °C.", ["weather.SkyTemperature"] = "In °C.", ["weather.Pressure"] = "In hPa.", ["weather.RainRate"] = "In mm per hour.",
        ["weather.SkyBrightness"] = "In lux.", ["weather.SkyQuality"] = "In magnitudes per square arcsecond.", ["weather.StarFWHM"] = "In arcseconds.", ["weather.WindDirection"] = "In degrees.", ["weather.WindSpeed"] = "In metres per second.", ["weather.WindGust"] = "In metres per second." };

    /// <summary>The members of nina, and the interfaces they need.</summary>
    internal static (string Members, string Shapes) Types(IEnumerable<string> switches) {
        var members = new System.Text.StringBuilder(); var shapes = new System.Text.StringBuilder();
        foreach (var (name, title, type) in Known) {
            var id = "NinaLive_" + name;
            members.AppendLine($"  /** What the {title} reports now. Each value is read anew when it is used. Without a connection only `Connected` can be read. */\n  readonly {name}: {id};");
            shapes.AppendLine($"interface {id} {{\n{string.Join("\n", Values(type).Select(p => (Units.TryGetValue($"{name}.{p.Name}", out var u) ? $"  /** {u} */\n" : "") + $"  readonly {p.Name}: {Of(p.PropertyType, 3)};"))}\n}}");
        }
        members.AppendLine($"  /** The value of one switch now, by its name: `nina.switchValue(\"Flat Panel\")`. Also those that can only be read. */\n  switchValue(name: {string.Join(" | ", switches.Select(JsonConvert.ToString).Append("(string & {})"))}): number;");
        members.AppendLine("""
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
            """);
        return (members.ToString(), shapes.AppendLine(ImageShape).ToString());
    }
    static string Of(Type t, int depth) {
        t = Nullable.GetUnderlyingType(t) ?? t;
        if (t == typeof(string)) return "string"; if (t == typeof(bool)) return "boolean"; if (t == typeof(DateTime)) return "Date";
        if (t.IsEnum) return string.Join(" | ", Enum.GetNames(t).Select(JsonConvert.ToString));
        if (t.IsPrimitive || t == typeof(decimal) || t == typeof(TimeSpan)) return "number";
        if (t == typeof(Coordinates)) return "{ ra: string; dec: string }"; if (t == typeof(FilterInfo)) return "{ Name: string; Position: number; FocusOffset: number }";
        if (t == typeof(TrackingRate)) return $"{{ TrackingMode: {Of(typeof(TrackingMode), 1)}; CustomRightAscensionRate: number | null; CustomDeclinationRate: number | null }}"; if (t == typeof((double, double))) return "[number, number]";
        if (depth == 0) return "any";
        if (typeof(IEnumerable).IsAssignableFrom(t)) return Element(t) is { } e ? $"({Of(e, depth - 1)})[]" : "any[]";
        return $"{{ {string.Join("; ", Values(t).Select(p => $"{p.Name}: {Of(p.PropertyType, depth - 1)}"))} }}";
    }
}
