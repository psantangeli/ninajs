using System.IO;
using System.Windows;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using NINA.Astrometry;
using NINA.Core.Model.Equipment;
using NINA.Profile.Interfaces;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Utility;
using NINA.Sequencer.Utility.DateTimeProvider;
using NINA.Sequencer.Validations;
using NINA.ViewModel.Sequencer;

namespace NinaJs;

/// <summary>Finds, clones and configures any element registered with the advanced sequencer, including other plugins' elements.</summary>
public partial class Catalog {
    readonly IReadOnlyList<ISequenceItem> items;
    readonly IReadOnlyList<ISequenceTrigger> triggers;
    readonly IReadOnlyList<ISequenceCondition> conditions;
    readonly IProfileService? profile;

    public Catalog(IEnumerable<ISequenceItem> items, IEnumerable<ISequenceTrigger> triggers, IEnumerable<ISequenceCondition> conditions, IProfileService? profile) {
        // Some containers are registered as both item and container
        this.items = items.GroupBy(i => i.GetType()).Select(g => g.First()).ToList(); this.triggers = triggers.ToList(); this.conditions = conditions.ToList(); this.profile = profile;
    }

    /// <summary>NINA does not hand its factory to plugins, so it is read from the main window. Undocumented, public members only.</summary>
    public static Catalog FromNina(IProfileService profile) => Application.Current.Dispatcher.Invoke(() => {
        var vm = Application.Current.MainWindow?.DataContext;
        var nav = vm?.GetType().GetProperty("SequenceNavigationVM")?.GetValue(vm) as ISequenceNavigationVM;
        var f = nav?.Sequence2VM?.SequencerFactory ?? throw new InvalidOperationException("NINA's list of sequencer elements was not found. This NINA version may have moved it.");
        return new Catalog(f.Items.Concat(f.Container), f.Triggers, f.Conditions, profile) { Factory = f };
    });

    readonly Live? live;
    /// <summary>What scripts can read from the equipment.</summary>
    public Live Live { get => live ?? Live.Current ?? throw new InvalidOperationException("NINA gave the plugin no access to the equipment's values"); init => live = value; }

    public ISequenceItem Item(string name, string json) => Item(name, json, null);
    public ISequenceTrigger Trigger(string name, string json) => Trigger(name, json, null);
    internal ISequenceItem Item(string name, string json, IReadOnlyDictionary<string, FunctionItem>? functions) => (ISequenceItem)Fill(Configure((ISequenceItem)Find(items, name, "instruction").Clone(), json), functions);
    internal ISequenceTrigger Trigger(string name, string json, IReadOnlyDictionary<string, FunctionItem>? functions) => (ISequenceTrigger)Fill(Configure((ISequenceTrigger)Find(triggers, name, "trigger").Clone(), json), functions);

    public ISequenceCondition Condition(string name, string json) => Configure((ISequenceCondition)Find(conditions, name, "condition").Clone(), json);

    /// <summary>NINA's own target container, empty but for the target.</summary>
    public IDeepSkyObjectContainer Target(string json) {
        var given = JObject.Parse(json);
        var c = (IDeepSkyObjectContainer)((ISequenceItem)Find(items, "DeepSkyObjectContainer", "instruction")).Clone();
        c.Name = c.Target.TargetName = (string)given["name"]!; c.Target.PositionAngle = (double)given["rotation"]!;
        c.Target.InputCoordinates = new InputCoordinates { Coordinates = new Coordinates(Angle.ByHours((double)given["ra"]!), Angle.ByDegree((double)given["dec"]!), Epoch.J2000) };
        return c;
    }

    // A target gives its position to everything placed in it. Coordinates written in the script are more specific, so they win.
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, string> own = new();
    public void KeepCoordinates(ISequenceEntity e) {
        if (e is FunctionTrigger f) e = f.When;
        if (!own.TryGetValue(e, out var json) || ItemUtility.RetrieveContextCoordinates(e.Parent) == null) return;
        Apply(e, json);
        foreach (var flag in new[] { "Inherited", "HasDsoParent" }) if (e.GetType().GetProperty(flag) is { CanWrite: true } p && p.PropertyType == typeof(bool)) p.SetValue(e, false);
    }

    /// <summary>TypeScript declarations for the editor.</summary>
    public string Types() {
        var filters = new List<string>();
        try { filters = profile?.ActiveProfile?.FilterWheelSettings?.FilterWheelFilters?.Select(f => f.Name).Where(n => !string.IsNullOrEmpty(n)).ToList() ?? filters; } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); }
        var profiles = new List<string>();
        try { profiles = profile?.Profiles?.Select(p => p.Name).Where(n => !string.IsNullOrEmpty(n)).ToList() ?? profiles; } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); }
        return new TypeWriter(items, triggers, conditions, filters, profiles, Templates(), (live ?? Live.Current)?.SwitchNames()).Write();
    }

    public string List() => JsonConvert.SerializeObject(
        items.Select(i => Describe(i, "instruction")).Concat(triggers.Select(t => Describe(t, "trigger"))).Concat(conditions.Select(t => Describe(t, "condition"))));

    static object Describe(object o, string kind) => new {
        name = o.GetType().Name, fullName = o.GetType().FullName, kind, plugin = o.GetType().Assembly.GetName().Name,
        settings = Offered(o).Select(s => s.Setting.Name).Concat(HasSwitches(o) ? ["Switch"] : []).Concat(Sets(o).Select(p => p.Name)).Distinct().ToArray()
    };

    internal static IEnumerable<System.Reflection.PropertyInfo> Settings(Type t) =>
        t.GetProperties().Where(p => p.CanWrite && p.IsDefined(typeof(JsonPropertyAttribute), true) && p.Name != "Parent");

    // --- Some instructions are made of others, which they do not let anyone change: AutoExposureFlat has a filter change, an exposure
    // and a loop inside. NINA's sequencer page shows the settings of those as if they were its own, and so do scripts.

    /// <summary>Settings that such an instruction decides by itself, and what to use instead.</summary>
    static string? Decided(object whole, string name) => (whole.GetType().Name, name) switch {
        ("AutoExposureFlat" or "SkyFlat", "ExposureTime") => "finds the exposure time by itself, between MinExposure and MaxExposure",
        ("AutoBrightnessFlat", "Brightness") => "finds the brightness by itself, between MinBrightness and MaxBrightness",
        ("TrainedFlatExposure" or "TrainedDarkFlatExposure", "ExposureTime" or "Brightness") => $"takes {name} from the trained flats of the profile",
        ("AutoExposureFlat" or "SkyFlat" or "AutoBrightnessFlat" or "TrainedFlatExposure" or "TrainedDarkFlatExposure", "ImageType") => "always sets the image type itself",
        (_, "OnOff") => "switches the light by itself",
        _ => null };

    static IEnumerable<ISequenceEntity> Parts(object whole) => whole is IImmutableContainer and ISequenceContainer c ? Inside(c) : [];
    static IEnumerable<ISequenceEntity> Inside(ISequenceContainer c) => c.GetItemsSnapshot().Cast<ISequenceEntity>().Concat((c as IConditionable)?.GetConditionsSnapshot() ?? []).Concat((c as ITriggerable)?.GetTriggersSnapshot() ?? [])
        .SelectMany(p => p is ISequenceContainer inner ? Inside(inner).Prepend(p) : [p]);

    internal static IEnumerable<ISequenceEntity> WithParts(ISequenceEntity e) => e is ISequenceContainer c and not ScriptContainer ? Inside(c).Prepend(e) : [e];

    /// <summary>The settings of the parts by name, without those that two parts share or that only count along.</summary>
    static Dictionary<string, (System.Reflection.PropertyInfo Setting, ISequenceEntity Of)> PartSettings(object whole) {
        var own = Settings(whole.GetType()).Select(p => p.Name).ToHashSet();
        return Parts(whole).Where(p => p is not ISequenceContainer).SelectMany(p => Settings(p.GetType()).Select(s => (Setting: s, Of: p)))
            .Where(s => !own.Contains(s.Setting.Name) && s.Setting.Name is not ("ExposureCount" or "CompletedIterations")).GroupBy(s => s.Setting.Name).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
    }

    /// <summary>What a script can set, and whose setting it really is.</summary>
    internal static List<(System.Reflection.PropertyInfo Setting, object Of)> Offered(object o) {
        var own = Settings(o.GetType()).Where(p => o is not IImmutableContainer || p.Name is not ("Name" or "IsExpanded" or "Items" or "Conditions" or "Triggers")).Select(p => (p, o));
        return own.Concat(PartSettings(o).Values.Where(s => Decided(o, s.Setting.Name) == null).Select(s => (s.Setting, (object)s.Of))).ToList();
    }

    // --- Switches by name. NINA keeps the number of a switch, which changes when the device lists its switches differently, and shows its name.

    static System.Reflection.PropertyInfo? SwitchList(object o) => o.GetType().GetProperty("SwitchIndex") == null ? null : o.GetType().GetProperty("WritableSwitches");
    internal static bool HasSwitches(object o) => SwitchList(o) != null;
    /// <summary>The names in the order of their numbers, or null when no switch device is connected.</summary>
    static List<string>? Switches(object entity) {
        (entity as IValidatable)?.Validate(); // this is when NINA's element looks at the device
        var all = (SwitchList(entity)?.GetValue(entity) as IEnumerable<NINA.Equipment.Interfaces.IWritableSwitch>)?.ToList();
        // Without a device NINA's element has a list of 20 stand-ins
        return all == null || all.FirstOrDefault()?.GetType().Name == "DummySwitch" ? null : all.Select(s => s.Name ?? "").ToList();
    }
    /// <summary>For completion: a copy is asked, so that NINA's own list of elements stays as it is.</summary>
    internal static List<string> SwitchNames(object prototype) { try { return Switches(((ISequenceEntity)prototype).Clone())?.Where(n => n != "").Distinct().ToList() ?? []; } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); return []; } }
    internal List<string> SwitchNames() => items.FirstOrDefault(i => Plugin(i) == "NINA.Sequencer" && HasSwitches(i)) is { } i ? SwitchNames(i) : [];

    static int SwitchNumber(object entity, string name) {
        var all = Switches(entity) ?? throw new InvalidOperationException($"The switch \"{name}\" cannot be found, because no switch device is connected");
        var hits = Enumerable.Range(0, all.Count).Where(i => all[i] == name).ToList();
        if (hits.Count == 0) hits = Enumerable.Range(0, all.Count).Where(i => string.Equals(all[i].Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (hits.Count == 1) return hits[0];
        if (hits.Count > 1) throw new ArgumentException($"Several switches are called \"{name}\": numbers {string.Join(", ", hits)}. Choose one with SwitchIndex");
        throw new ArgumentException($"There is no switch called \"{name}\" that can be set. There is: {string.Join(", ", all.Select(n => $"\"{n}\""))}");
    }

    static T Find<T>(IEnumerable<T> all, string name, string kind) where T : notnull {
        // "Plugin:Name" names one plugin's element
        var cut = name.IndexOf(':');
        var plugin = cut < 0 ? null : name[..cut];
        var shortName = name[(cut + 1)..];
        var hits = all.Where(x => (plugin == null || Plugin(x) == plugin) && (x.GetType().Name == shortName || x.GetType().FullName == shortName)).ToList();
        // Plugins such as Sequencer Powerups reuse NINA's names. The plain name always means NINA's own.
        if (hits.Count > 1 && plugin == null && hits.Where(x => Plugin(x) == "NINA.Sequencer").ToList() is { Count: 1 } own) hits = own;
        if (hits.Count == 1) return hits[0];
        if (hits.Count == 0) throw new ArgumentException($"NINA has no {kind} called {name}");
        throw new ArgumentException($"Several plugins have a {kind} called {name}. Choose one with nina.from(\"plugin\"): {string.Join(", ", hits.Select(x => Plugin(x)).Distinct())}");
    }
    internal static string Plugin(object o) => o.GetType().Assembly.GetName().Name!;

    static readonly JsonSerializerSettings Json = new() { ObjectCreationHandling = ObjectCreationHandling.Replace, MissingMemberHandling = MissingMemberHandling.Error, ContractResolver = new SettingsOnly() };

    /// <summary>NINA's load callbacks empty a trigger's inner steps before reading them back. Settings alone must not do that.</summary>
    class SettingsOnly : DefaultContractResolver {
        protected override JsonObjectContract CreateObjectContract(Type t) {
            var c = base.CreateObjectContract(t);
            if (typeof(ISequenceEntity).IsAssignableFrom(t)) { c.OnDeserializingCallbacks.Clear(); c.OnDeserializedCallbacks.Clear(); }
            return c;
        }
    }

    /// <summary>NINA adds minutes to the degrees unless NegativeDec was set before, so -5 degrees 30 minutes would become -4.5.</summary>
    static void FixSign(JToken t) {
        foreach (var o in t.SelectTokens("$..*").OfType<JObject>().Where(o => o["DecDegrees"] != null).ToList()) {
            var negative = (bool?)o["NegativeDec"] ?? (double)o["DecDegrees"]! < 0;
            o.Remove("NegativeDec"); o.AddFirst(new JProperty("NegativeDec", negative));
        }
    }

    T Configure<T>(T entity, string json) where T : ISequenceEntity {
        if (json.Contains("Coordinates")) own.Add(entity, json);
        Apply(entity, json); return entity;
    }

    /// <summary>
    /// Some plugins check a setting in the background: Remote Copy looks whether a folder exists. On NINA's sequencer page there is plenty of
    /// time for that, but a script runs an instruction at once, and NINA asks only once whether its settings are good. So this waits for the answer.
    /// Remote Copy also loses the first answer when a second setting comes before it, so texts are set again, one at a time.
    /// NINA's own instructions answer at once.
    /// </summary>
    public static async Task Settle(ISequenceItem item, Action<string> waiting, CancellationToken stop) {
        if (item is not IValidatable v || item is ISequenceContainer || Plugin(item) == "NINA.Sequencer" || v.Validate()) return;
        var texts = Settings(item.GetType()).Where(p => p.PropertyType == typeof(string) && p.Name != "Name" && !string.IsNullOrEmpty((string?)p.GetValue(item))).ToList();
        string Issues() => string.Join(", ", v.Issues ?? []);
        waiting(Issues());
        // True when the settings are good. With "news" it also ends when the answer changes.
        async Task<bool> Good(int ms, bool news) {
            var before = Issues();
            for (var t = System.Diagnostics.Stopwatch.StartNew(); t.ElapsedMilliseconds < ms;) {
                await Task.Delay(50, stop);
                if (v.Validate()) return true;
                if (news && Issues() != before) return false;
            }
            return false;
        }
        if (await Good(texts.Count == 0 ? 2000 : 1000, false)) return;
        for (var total = System.Diagnostics.Stopwatch.StartNew(); texts.Count > 0 && total.ElapsedMilliseconds < 9000;)
            foreach (var p in texts) { p.SetValue(item, p.GetValue(item)); if (await Good(2500, true)) return; }
        // Still not good: NINA fails the instruction and names the reason
    }

    void Apply(ISequenceEntity entity, string json) {
        var given = JObject.Parse(json); FixSign(given);
        var known = Settings(entity.GetType()).ToDictionary(p => p.Name);
        // Settings of its parts go to the parts
        if (entity is IImmutableContainer) {
            var parts = PartSettings(entity);
            foreach (var of in given.Properties().Where(p => !known.ContainsKey(p.Name)).ToList().GroupBy(p => parts.TryGetValue(p.Name, out var s) ? s.Of : null).ToList()) {
                if (of.Select(p => Decided(entity, p.Name)).FirstOrDefault(d => d != null) is { } why) throw new ArgumentException($"{entity.GetType().Name} {why}");
                if (of.Key == null) continue; // refused below
                var its = new JObject(of.Select(p => new JProperty(p.Name, p.Value))); foreach (var p in of) p.Remove();
                Apply(of.Key, its.ToString());
            }
        }
        // A time span starts at one minute. { Seconds: 30 } must not become a minute and a half.
        string[] time = ["Hours", "Minutes", "Seconds"];
        if (time.Any(t => given[t] != null) && time.All(known.ContainsKey)) foreach (var t in time) given[t] ??= 0;
        if (HasSwitches(entity)) {
            if (given["Switch"] != null && given["SwitchIndex"] != null) throw new ArgumentException("Give either Switch or SwitchIndex, not both");
            if ((given["Switch"] ?? given["SwitchIndex"]) is { } which) { given.Remove("Switch"); given["SwitchIndex"] = which.Type == JTokenType.String ? SwitchNumber(entity, (string)which!) : which; }
        }
        // Profiles by name, as NINA shows them
        if (entity.GetType().GetProperty("SelectedProfileId")?.PropertyType == typeof(Guid) && given["SelectedProfileId"] is JValue { Type: JTokenType.String } wanted && !Guid.TryParse((string)wanted!, out _)) {
            var all = profile?.Profiles?.ToList() ?? []; var hits = all.Where(p => string.Equals(p.Name, (string)wanted!, StringComparison.OrdinalIgnoreCase)).ToList();
            if (hits.Count != 1) throw new ArgumentException(hits.Count > 1 ? $"Several profiles are called \"{wanted}\". Give one of them another name in NINA's options" : $"There is no profile called \"{wanted}\". There is: {string.Join(", ", all.Select(p => $"\"{p.Name}\""))}");
            given["SelectedProfileId"] = hits[0].Id.ToString();
        }
        foreach (var p in given.Properties().ToList()) {
            if (!known.TryGetValue(p.Name, out var target))
                throw new ArgumentException($"{entity.GetType().Name} has no setting {p.Name}. It has: {string.Join(", ", Offered(entity).Select(s => s.Setting.Name).Concat(HasSwitches(entity) ? ["Switch"] : []))}");
            // Filters may be given by name
            if (target.PropertyType == typeof(FilterInfo) && p.Value.Type == JTokenType.String) {
                var filters = profile?.ActiveProfile?.FilterWheelSettings?.FilterWheelFilters;
                target.SetValue(entity, filters?.FirstOrDefault(f => f.Name == (string?)p.Value) ?? throw new ArgumentException($"The active profile has no filter called {p.Value}"));
                p.Remove();
            }
            // Dawn, dusk and the like may be given by name
            if (target.PropertyType == typeof(IDateTimeProvider) && p.Value.Type == JTokenType.String) {
                var all = Providers(entity); var name = (string?)p.Value;
                target.SetValue(entity, all.FirstOrDefault(d => ProviderName(d) == name || d.Name == name) ?? throw new ArgumentException($"There is no time called {name}. Choose one of: {string.Join(", ", all.Select(ProviderName))}"));
                p.Remove();
            }
            // Some values need something that only the element's own one has, such as the observing site. These are changed in place; NINA's Clone gave the element its own.
            if (p.Value is JObject o && !target.PropertyType.IsAbstract && target.PropertyType.GetConstructor(Type.EmptyTypes) == null && target.GetValue(entity) is { } mine) {
                if (mine is InputTopocentricCoordinates altAz) altAz.NegativeAlt = (double?)o["AltDegrees"] < 0;
                JsonConvert.PopulateObject(o.ToString(), mine, Json); p.Remove();
            }
        }
        // The same attributes NINA uses to save a sequence. Replace, so a nested object shared with NINA's prototype is never changed.
        JsonConvert.PopulateObject(given.ToString(), entity, Json);
    }

    internal static IReadOnlyList<IDateTimeProvider> Providers(object entity) => (entity.GetType().GetProperty("DateTimeProviders")?.GetValue(entity) as IEnumerable<IDateTimeProvider>)?.ToList() ?? [];
    /// <summary>DawnProvider is "Dawn". The shown names depend on NINA's language.</summary>
    internal static string ProviderName(IDateTimeProvider d) => d.GetType().Name.Replace("Provider", "");
}
