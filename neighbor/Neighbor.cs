using System.ComponentModel.Composition;
using System.Reflection;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Plugin;
using NINA.Plugin.Interfaces;
using NINA.Sequencer.SequenceItem;

[assembly: Guid("b7e0a1f4-0d8c-4b5e-8a55-6f1f0f0c9d21")]
[assembly: AssemblyTitle("JavaScript proof: neighbor")]
[assembly: AssemblyDescription("An unrelated plugin whose instruction the JavaScript proof calls")]
[assembly: AssemblyCompany("Proof of concept")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.2.0.9001")]

namespace NinaJsNeighbor;

[Export(typeof(IPluginManifest))]
public class NeighborPlugin : PluginBase { }

[ExportMetadata("Name", "Neighbor note")]
[ExportMetadata("Description", "Writes a line to the NINA log")]
[ExportMetadata("Icon", "ScriptSVG")]
[ExportMetadata("Category", "JavaScript")]
[Export(typeof(ISequenceItem))]
[JsonObject(MemberSerialization.OptIn)]
public class NeighborNote : SequenceItem {
    [ImportingConstructor] public NeighborNote() { }
    [JsonProperty] public string Text { get; set; } = "";
    [JsonProperty] public int Seconds { get; set; }
    public override object Clone() => new NeighborNote { Icon = Icon, Name = Name, Category = Category, Description = Description, Text = Text, Seconds = Seconds };
    public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) {
        await Task.Delay(TimeSpan.FromSeconds(Seconds), token);
        Logger.Info("Neighbor note: " + Text);
    }
}
