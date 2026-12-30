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
public class Catalog {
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
        return new Catalog(f.Items.Concat(f.Container), f.Triggers, f.Conditions, profile);
    });

    public ISequenceItem Item(string name, string json) => Configure((ISequenceItem)Find(items, name, "instruction").Clone(), json);
    public ISequenceTrigger Trigger(string name, string json) => Configure((ISequenceTrigger)Find(triggers, name, "trigger").Clone(), json);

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
        if (!own.TryGetValue(e, out var json) || ItemUtility.RetrieveContextCoordinates(e.Parent) == null) return;
        Apply(e, json);
        foreach (var flag in new[] { "Inherited", "HasDsoParent" }) if (e.GetType().GetProperty(flag) is { CanWrite: true } p && p.PropertyType == typeof(bool)) p.SetValue(e, false);
    }

    /// <summary>TypeScript declarations for the editor.</summary>
    public string Types() {
        var filters = new List<string>();
        try { filters = profile?.ActiveProfile?.FilterWheelSettings?.FilterWheelFilters?.Select(f => f.Name).Where(n => !string.IsNullOrEmpty(n)).ToList() ?? filters; } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); }
        return new TypeWriter(items, triggers, conditions, filters).Write();
    }

    public string List() => JsonConvert.SerializeObject(
        items.Select(i => Describe(i, "instruction")).Concat(triggers.Select(t => Describe(t, "trigger"))).Concat(conditions.Select(t => Describe(t, "condition"))));

    static object Describe(object o, string kind) => new {
        name = o.GetType().Name, fullName = o.GetType().FullName, kind, plugin = o.GetType().Assembly.GetName().Name,
        settings = Settings(o.GetType()).Select(p => p.Name).Concat(HasSwitches(o) ? ["Switch"] : []).ToArray()
    };

    internal static IEnumerable<System.Reflection.PropertyInfo> Settings(Type t) =>
        t.GetProperties().Where(p => p.CanWrite && p.IsDefined(typeof(JsonPropertyAttribute), true) && p.Name != "Parent");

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

    void Apply(ISequenceEntity entity, string json) {
        var given = JObject.Parse(json); FixSign(given);
        var known = Settings(entity.GetType()).ToDictionary(p => p.Name);
        // A time span starts at one minute. { Seconds: 30 } must not become a minute and a half.
        string[] time = ["Hours", "Minutes", "Seconds"];
        if (time.Any(t => given[t] != null) && time.All(known.ContainsKey)) foreach (var t in time) given[t] ??= 0;
        if (HasSwitches(entity)) {
            if (given["Switch"] != null && given["SwitchIndex"] != null) throw new ArgumentException("Give either Switch or SwitchIndex, not both");
            if ((given["Switch"] ?? given["SwitchIndex"]) is { } which) { given.Remove("Switch"); given["SwitchIndex"] = which.Type == JTokenType.String ? SwitchNumber(entity, (string)which!) : which; }
        }
        foreach (var p in given.Properties().ToList()) {
            if (!known.TryGetValue(p.Name, out var target))
                throw new ArgumentException($"{entity.GetType().Name} has no setting {p.Name}. It has: {string.Join(", ", known.Keys.Concat(HasSwitches(entity) ? ["Switch"] : []))}");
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
