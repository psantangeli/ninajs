using System.IO;
using NINA.Astrometry;
using NINA.Equipment.Interfaces;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Serialization;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Utility;

namespace NinaJs;

/// <summary>What the user saved on NINA's sequencer page: templates, targets and whole sequences.</summary>
public partial class Catalog {
    /// <summary>NINA's own list of elements, needed to read what it saved.</summary>
    public ISequencerFactory? Factory { get; init; }
    const string TemplateEnd = ".template.json";

    ISequenceContainer Load(string file) {
        var c = new SequenceJsonConverter(Factory ?? throw new InvalidOperationException("NINA's list of sequencer elements was not found")).Deserialize(File.ReadAllText(file)) ?? throw new InvalidDataException(file + " holds no instructions");
        return c;
    }
    static List<string> FilesIn(string? folder, string pattern) { try { return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern, SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase).ToList() : []; } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); return []; } }

    static string NameOf(string file) => Path.GetFileName(file) is var n && n.EndsWith(TemplateEnd, StringComparison.OrdinalIgnoreCase) ? n[..^TemplateEnd.Length] : Path.GetFileNameWithoutExtension(file);
    string? TemplateFolder => profile?.ActiveProfile?.SequenceSettings?.SequencerTemplatesFolder;
    string? TargetFolder => profile?.ActiveProfile?.SequenceSettings?.SequencerTargetsFolder;
    /// <summary>The user's own come first, then the examples that NINA brings along.</summary>
    List<string> TemplateFiles() => FilesIn(TemplateFolder, "*" + TemplateEnd).Concat(FilesIn(Path.Combine(NINA.Core.Utility.CoreUtil.APPLICATIONDIRECTORY, "Sequencer", "Examples"), "*" + TemplateEnd)).ToList();
    public List<string> Templates() => TemplateFiles().Select(NameOf).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    static string Choose(string name, List<string> files, string? folder, string what) {
        var hits = files.Where(f => string.Equals(NameOf(f), name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        // Two folders may each have one with this name: "Galaxies/LRGB" tells them apart
        if (hits.Count == 0 && folder != null) hits = files.Where(f => string.Equals(Path.Combine(Path.GetRelativePath(folder, Path.GetDirectoryName(f)!), NameOf(f)), name.Trim().Replace('/', '\\'), StringComparison.OrdinalIgnoreCase)).ToList();
        if (hits.Count > 1 && folder != null && hits.Where(f => f.StartsWith(folder, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } own) {
            if (own.Count == 1) return own[0];
            throw new ArgumentException($"Several {what}s are called \"{name}\": {string.Join(", ", own.Select(f => Path.GetRelativePath(folder, f)))}. Put the folder in front, such as \"Folder/{name}\"");
        }
        return hits.FirstOrDefault() ?? throw new ArgumentException($"There is no saved {what} called \"{name}\". " + (files.Count == 0 ? "None are saved" : $"There is: {string.Join(", ", files.Select(f => $"\"{NameOf(f)}\"").Distinct())}"));
    }

    /// <summary>A saved template, or any sequence file by its full path, ready to run as one instruction.</summary>
    public ISequenceItem Template(string name, ISequenceContainer parent) {
        var file = Path.IsPathRooted(name) ? File.Exists(name) ? name : throw new FileNotFoundException("There is no file " + name) : Choose(name, TemplateFiles(), TemplateFolder, "template");
        var c = Load(file);
        if (c is ISequenceRootContainer root) {
            // A whole sequence: its start, target and end areas one after the other, under its triggers
            var all = new SequentialContainer();
            foreach (var i in root.GetItemsSnapshot()) { root.Remove(i); all.Add(i); }
            foreach (var t in (root as ITriggerable)?.GetTriggersSnapshot() ?? []) { ((ITriggerable)root).Remove(t); all.Add(t); }
            c = all;
        }
        c.Name = NameOf(file);
        var unknown = Everything(c).Where(e => e.GetType().Name.StartsWith("UnknownSequence")).Select(e => e.Name).Distinct().ToList();
        if (unknown.Count > 0) throw new InvalidOperationException($"\"{c.Name}\" uses elements that this NINA does not have: {string.Join(", ", unknown)}");
        c.ResetAll(); // progress may have been saved with it
        // NINA empties the target of a template when it saves one, for the user to fill in
        if (ItemUtility.RetrieveContextCoordinates(parent) is { } at) {
            var name0 = ""; for (var p = parent; p != null; p = p.Parent) if (p is IDeepSkyObjectContainer d) { name0 = d.Target?.TargetName ?? ""; break; }
            foreach (var d in Inside(c).Prepend(c).OfType<IDeepSkyObjectContainer>().Where(d => d.Target?.InputCoordinates?.Coordinates is { RA: 0, Dec: 0 })) {
                d.Target.TargetName = name0; d.Target.PositionAngle = at.PositionAngle; d.Target.InputCoordinates.Coordinates = at.Coordinates.Transform(Epoch.J2000);
            }
        }
        return c;
    }

    /// <summary>Also what is inside triggers and other elements that hold instructions.</summary>
    static IEnumerable<ISequenceEntity> Everything(ISequenceEntity e) {
        yield return e;
        var inner = e is ISequenceContainer c ? c.GetItemsSnapshot().Cast<ISequenceEntity>().Concat((c as IConditionable)?.GetConditionsSnapshot() ?? []).Concat((c as ITriggerable)?.GetTriggersSnapshot() ?? []) : [];
        var held = Sets(e).Select(p => { try { return p.GetValue(e) as ISequenceContainer; } catch { return null; } }).Append((e as SequenceTrigger)?.TriggerRunner).OfType<ISequenceContainer>().Where(h => h is not ISequenceRootContainer).Distinct();
        foreach (var i in inner.Concat(held)) foreach (var x in Everything(i)) yield return x;
    }

    static FramedTarget Written(InputTarget t, string name) => Framed.Write(string.IsNullOrWhiteSpace(t.TargetName) ? name : t.TargetName, t.InputCoordinates.Coordinates, t.PositionAngle);

    /// <summary>The targets saved in the sequencer's target list, the way nina.target takes them.</summary>
    public List<FramedTarget> Targets() {
        var all = new List<FramedTarget>();
        foreach (var f in FilesIn(TargetFolder, "*.json")) try { if (Load(f) is IDeepSkyObjectContainer { Target: { } t }) all.Add(Written(t, NameOf(f))); } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); }
        return all;
    }
    public FramedTarget Target1(string name) {
        var f = Choose(name, FilesIn(TargetFolder, "*.json"), TargetFolder, "target");
        return Load(f) is IDeepSkyObjectContainer { Target: { } t } ? Written(t, NameOf(f)) : throw new InvalidDataException($"{f} holds no target");
    }

    /// <summary>What is selected in the planetarium program of the profile, as the button on a target in NINA's sequencer page asks for it.</summary>
    public async Task<FramedTarget> Planetarium() {
        var dso = Find(items, "DeepSkyObjectContainer", "instruction");
        var from = dso.GetType().GetField("planetariumFactory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(dso) as IPlanetariumFactory ?? throw new InvalidOperationException("This NINA version keeps its planetarium connection somewhere else");
        var p = from.GetPlanetarium();
        DeepSkyObject? o;
        try { o = await p.GetTarget(); } catch (Exception e) { throw new InvalidOperationException($"{p.Name} gave no target: {(e.GetType().Name.Contains("NotSelected") ? "nothing is selected there" : e.Message)}"); }
        if (o?.Coordinates == null) throw new InvalidOperationException($"{p.Name} gave no target");
        var angle = 0.0; if (p.CanGetRotationAngle && await p.GetRotationAngle() is var a && !double.IsNaN(a)) angle = a;
        return Framed.Write(string.IsNullOrWhiteSpace(o.Name) ? "Target" : o.Name, o.Coordinates, angle);
    }
}
