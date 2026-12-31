using System.ComponentModel.Composition;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Plugin;
using NINA.Plugin.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.Interfaces.ViewModel;

[assembly: Guid("5d1b8f0e-6c0f-4f0b-9a51-2f3c8a7e41d6")]
[assembly: AssemblyTitle("JavaScript")]
[assembly: AssemblyDescription(NinaJs.Description.Short)]
[assembly: AssemblyMetadata("LongDescription", NinaJs.Description.Long)]
[assembly: AssemblyCompany("psantangeli")]
[assembly: AssemblyVersion("0.11.6.0")]
[assembly: AssemblyFileVersion("0.11.6.0")]
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.2.0.9001")]
[assembly: AssemblyMetadata("License", "MPL-2.0")]
[assembly: AssemblyMetadata("LicenseURL", "https://www.mozilla.org/en-US/MPL/2.0/")]
[assembly: AssemblyMetadata("Repository", "https://github.com/psantangeli/ninajs")]
[assembly: AssemblyMetadata("Tags", "JavaScript,Scripting,Sequencer")]

namespace NinaJs;

[Export(typeof(IPluginManifest))]
public class NinaJsPlugin : PluginBase {
    /// <summary>NINA hands its equipment to plugins here. Scripts read from it.</summary>
    [ImportingConstructor]
    public NinaJsPlugin(IProfileService profile, ICameraMediator camera, ITelescopeMediator mount, IFocuserMediator focuser, IFilterWheelMediator wheel, IGuiderMediator guider, IRotatorMediator rotator, IDomeMediator dome,
        IFlatDeviceMediator panel, ISafetyMonitorMediator safety, IWeatherDataMediator weather, ISwitchMediator switches, IImageHistoryVM history) {
        Options = new Options(new PluginOptionsAccessor(profile, Guid.Parse(Identifier)), profile);
        Live.Current = new Live {
            Devices = new() { ["camera"] = camera.GetInfo, ["mount"] = mount.GetInfo, ["focuser"] = focuser.GetInfo, ["filterWheel"] = wheel.GetInfo, ["guider"] = guider.GetInfo, ["rotator"] = rotator.GetInfo, ["dome"] = dome.GetInfo,
                ["flatPanel"] = panel.GetInfo, ["safetyMonitor"] = safety.GetInfo, ["weather"] = weather.GetInfo, ["switches"] = switches.GetInfo },
            ChangeFilter = async (f, stop) => await wheel.ChangeFilter(f, stop),
            History = () => history };
    }
    /// <summary>Templates.xaml shows them.</summary>
    public Options Options { get; }
}

[Export(typeof(ResourceDictionary))]
public partial class Templates : ResourceDictionary { public Templates() { InitializeComponent(); } }
