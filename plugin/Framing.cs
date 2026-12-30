using System.Globalization;
using NINA.Astrometry;
using NINA.Core.Locale;
using NINA.WPF.Base.Interfaces.ViewModel;

namespace NinaJs;

/// <summary>One position from NINA's Framing page, written the way nina.target takes it.</summary>
public record FramedTarget(string Name, string Ra, string Dec, double Rotation);

/// <summary>What is framed now: one target, or the panels of a mosaic.</summary>
/// <param name="Mosaic">True for an array, also if it should ever hold one panel.</param>
public record Framed(string Name, bool Mosaic, FramedTarget[] Targets) {
    /// <summary>Null if nothing is framed. Reads the same values as NINA's own "Add target to sequence".</summary>
    public static Framed? From(IFramingAssistantVM? framing) {
        if (framing == null || !framing.RectangleCalculated || framing.CameraRectangles is not { Count: > 0 } all) return null;
        var name = framing.DSO?.Name?.Trim() is { Length: > 0 } n ? n : "Target";
        var panel = Loc.Instance?["LblPanel"] is { Length: > 0 } p && !p.Contains("LblPanel") ? p : "Panel";
        var mosaic = all.Count > 1;
        var targets = all.OrderBy(r => r.Id).Select(r => {
            return Write(r.Id > 0 ? $"{name} {panel} {r.Id}" : name, r.Coordinates, r.DSOPositionAngle);
        }).ToArray();
        return new(name, mosaic, targets);
    }

    internal static FramedTarget Write(string name, Coordinates at, double angle) { var c = at.Transform(Epoch.J2000); return new(name, Hours(c.RA), Degrees(c.Dec), Angle(angle)); }

    // Rounded once, as a whole number of the last digit, so 59.999 seconds never becomes 60
    static string Hours(double hours) { var t = (long)Math.Round(hours * 360000) % 8640000; if (t < 0) t += 8640000; return Parts(t, 100, "00"); }
    static string Degrees(double degrees) => (degrees < 0 ? "-" : "+") + Parts((long)Math.Round(Math.Abs(degrees) * 36000), 10, "0");
    static string Parts(long t, int fraction, string digits) => string.Create(CultureInfo.InvariantCulture, $"{t / (3600 * fraction):00}:{t / (60 * fraction) % 60:00}:{t / fraction % 60:00}.{(t % fraction).ToString(digits, CultureInfo.InvariantCulture)}");
    static double Angle(double degrees) { var a = Math.Round(AstroUtil.EuclidianModulus(degrees, 360), 2); return a >= 360 ? 0 : a; }
}
