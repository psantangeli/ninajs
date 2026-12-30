using System.Collections;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using NINA.Core.Model.Equipment;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;

namespace NinaJs;

/// <summary>
/// Describes everything a script can call as TypeScript declarations, for completion and checking in the editor.
/// It is made from the elements NINA has loaded, so it covers whichever plugins are installed.
/// </summary>
public class TypeWriter(IReadOnlyList<ISequenceItem> items, IReadOnlyList<ISequenceTrigger> triggers, IReadOnlyList<ISequenceCondition> conditions, IReadOnlyList<string> filters, IReadOnlyList<string>? profiles = null, IReadOnlyList<string>? templates = null, IReadOnlyList<string>? switches = null) {
    readonly Dictionary<Type, string> named = new();
    readonly StringBuilder shapes = new();

    public string Write() {
        var b = new StringBuilder();
        var plugins = items.Cast<ISequenceEntity>().Concat(triggers).Concat(conditions).Select(Catalog.Plugin).Distinct().OrderBy(p => p).ToList();
        b.AppendLine("/** Every NINA sequencer instruction, trigger and condition, and a few helpers. */\ndeclare const nina: Nina;");
        b.AppendLine("interface Nina extends NinaInstructions {");
        b.AppendLine("  /** Triggers fire between instructions, until the block they were added in ends. */\n  triggers: NinaTriggers;");
        b.AppendLine("  /** Conditions for `nina.loopWhile`. */\n  conditions: NinaConditions;");
        b.AppendLine("  /** Asks a condition now: `if (nina.when.AboveHorizonCondition())`. A running instruction is not ended when it changes. For that, use `nina.loopWhile`. */\n  when: NinaWhen;");
        b.AppendLine("""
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
            """);
        b.AppendLine($"  /** Runs a template saved on NINA's sequencer page, or a sequence file by its full path. Inside `nina.target`, a template with an empty target gets that one. */\n  template(name: {string.Join(" | ", (templates ?? []).Select(Quote).Append("(string & {})"))}): Promise<\"FINISHED\" | \"SKIPPED\">;");
        b.AppendLine("  /** The names of the saved templates. */\n  templates(): string[];");
        b.AppendLine("  /** A target from the target list of NINA's sequencer page: `const imagingTarget = nina.savedTarget(\"M 42\");` */\n  savedTarget(name: string): NinaTarget;\n  /** Every target of that list. */\n  savedTargets(): NinaTarget[];");
        b.AppendLine("  /** What is selected now in the planetarium program that NINA's options name, such as Stellarium. */\n  planetariumTarget(): Promise<NinaTarget>;");
        var (members, live) = Live.Types(switches ?? []); b.Append(members); shapes.Append(live);
        b.AppendLine("  /** Writes to the panel's history and to NINA's log. */\n  log(...values: any[]): void;");
        b.AppendLine("  /** Fills the panel's progress bar: `nina.progress(3, 10, \"Ha\")`. */\n  progress(done: number, total: number, text?: string): void;");
        b.AppendLine("  /** Every element this NINA has, with its plugin and settings. */\n  list(): { name: string; fullName: string; kind: \"instruction\" | \"trigger\" | \"condition\"; plugin: string; settings: string[] }[];");
        foreach (var p in plugins) b.AppendLine($"  /** The elements that come from {Doc(p)}. */\n  from(plugin: {Quote(p)}): {Id("From_" + p)};");
        b.AppendLine("}\ninterface NinaTrigger { /** Takes the trigger away before its block ends. */ remove(): void }\ninterface NinaTarget { name: string; ra: string; dec: string; rotation: number }\ninterface NinaCondition { readonly condition: string; readonly settings: object }");
        // The plain name is NINA's own element, or the only one with that name: the same rule the script runs by
        Interface(b, "NinaInstructions", Plain(items), "instruction");
        Interface(b, "NinaTriggers", Plain(triggers), "trigger");
        Interface(b, "NinaConditions", Plain(conditions), "condition");
        Interface(b, "NinaWhen", Plain(conditions).Where(Askable), "when");
        foreach (var p in plugins) {
            var own = conditions.Where(t => Catalog.Plugin(t) == p).ToList();
            Interface(b, Id("Conditions_" + p), own, "condition"); Interface(b, Id("When_" + p), own.Where(Askable), "when");
            Interface(b, Id("Triggers_" + p), triggers.Where(t => Catalog.Plugin(t) == p), "trigger");
            Interface(b, Id("From_" + p), items.Where(t => Catalog.Plugin(t) == p), "instruction", $"  triggers: {Id("Triggers_" + p)};\n  conditions: {Id("Conditions_" + p)};\n  when: {Id("When_" + p)};");
        }
        return b.Append(shapes).Append(Access.Types).ToString();
    }

    /// <summary>These count while a loop runs, so asking them once says nothing.</summary>
    static bool Askable(ISequenceCondition c) => c is not (LoopCondition or TimeSpanCondition);

    static IEnumerable<T> Plain<T>(IEnumerable<T> all) where T : notnull =>
        all.GroupBy(x => x.GetType().Name).Select(g => g.Count() == 1 ? g.First() : g.Where(x => Catalog.Plugin(x) == "NINA.Sequencer").ToList() is { Count: 1 } own ? own[0] : default).Where(x => x != null)!;

    void Interface<T>(StringBuilder b, string name, IEnumerable<T> elements, string kind, string? extra = null) where T : notnull {
        b.AppendLine($"interface {name} {{"); if (extra != null) b.AppendLine(extra);
        foreach (var e in elements.GroupBy(x => x.GetType().Name).Select(g => g.First()).OrderBy(x => x.GetType().Name)) {
            var s = (ISequenceEntity)(object)e;
            var doc = new List<string> { "**" + Try(() => s.Name, e.GetType().Name) + "**", Try(() => s.Description, ""), $"_{Catalog.Plugin(e)}{(Try(() => s.Category, "") is { Length: > 0 } c ? ", " + c : "")}_" };
            if (kind is "trigger" or "instruction" && Catalog.TakesFunction(e) is { } use) doc.Insert(Math.Min(2, doc.Count), use);
            b.Append("  /** ").Append(string.Join("\n   *\n   * ", doc.Where(d => d != "").Select(Doc))).AppendLine(" */");
            var result = kind switch { "trigger" => "NinaTrigger", "condition" => "NinaCondition", "when" => "boolean", _ => "Promise<\"FINISHED\" | \"SKIPPED\">" };
            var function = kind is "trigger" or "instruction" && Catalog.TakesFunction(e) != null;
            b.AppendLine($"  {e.GetType().Name}(settings?: {SettingsOf(e)}{(function ? " | (() => any), run?: () => any" : "")}): {result};");
        }
        b.AppendLine("}");
    }

    // Old names kept for loading old sequences, and nested elements, which cannot be written as plain settings yet
    static bool Useful(PropertyInfo p) => !p.Name.StartsWith("Deprecated") && !p.IsDefined(typeof(ObsoleteAttribute)) && !Nested(p.PropertyType)
        && !p.PropertyType.GetInterfaces().Append(p.PropertyType).Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>) && Nested(i.GetGenericArguments()[0]));
    static bool Nested(Type t) => typeof(ISequenceEntity).IsAssignableFrom(t);

    /// <summary>A named shape keeps the editor's hints and messages short.</summary>
    string SettingsOf(object e) {
        if (named.TryGetValue(e.GetType(), out var id)) return id;
        id = named[e.GetType()] = Unique(e.GetType().Name + "Settings");
        var body = string.Join("\n", Catalog.Offered(e).Where(s => Useful(s.Setting)).OrderBy(s => s.Setting.Name is "ErrorBehavior" or "Attempts").Select(s => Setting(s.Setting, s.Of, "  ", s.Of == e ? "" : About(s.Of, s.Setting.Name))));
        foreach (var p in Catalog.Sets(e)) body += $"\n  /** Instructions inside, as a function. */\n  {p.Name}?: () => any;";
        if (Catalog.HasSwitches(e)) body = $"  /** The switch by its name, instead of SwitchIndex. The names are known while the device is connected. */\n  Switch?: {string.Join(" | ", Catalog.SwitchNames(e).Select(Quote).Append("(string & {})"))};\n" + body;
        shapes.AppendLine($"interface {id} {{\n{body}\n}}"); return id;
    }
    string Unique(string name) { var id = Id(name); for (var n = 2; named.ContainsValue(id); n++) id = Id(name) + n; return id; }

    /// <summary>What a setting means that comes from a part of the instruction.</summary>
    static string About(object part, string setting) => (part, setting) switch {
        (LoopCondition, "Iterations") => "How many frames are taken. ",
        (NINA.Sequencer.Trigger.Guider.DitherAfterExposures, "AfterExposures") => "Dithers after this many frames, 0 for never. ",
        (NINA.Sequencer.SequenceItem.FilterWheel.SwitchFilter, "Filter") => "Without it the filter stays as it is. ",
        _ => "" };

    string Setting(PropertyInfo p, object? owner, string indent, string about = "") {
        var start = owner == null ? null : Try(() => Start(p.GetValue(owner)), null);
        return (start == null && about == "" ? "" : $"{indent}/** {(about + (start == null ? "" : $"Starts as `{Doc(start)}`.")).Trim()} */\n") + $"{indent}{p.Name}?: {Of(p, owner)};";
    }
    static string? Start(object? v) => v switch {
        null => null, string s => s.Length is 0 or > 60 ? null : "\"" + s.Replace('`', '\'') + "\"", bool x => x ? "true" : "false", Enum e => "\"" + e + "\"", BinningMode m => $"{{ X: {m.X}, Y: {m.Y} }}",
        IFormattable f when v.GetType().IsPrimitive => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture), _ => null };

    string Of(PropertyInfo p, object? owner) {
        if (p.PropertyType == typeof(string) && owner != null && Choices(p, owner) is { Count: > 0 } c) return string.Join(" | ", c.Select(Quote)) + " | (string & {})";
        if (p.PropertyType == typeof(NINA.Sequencer.Utility.DateTimeProvider.IDateTimeProvider) && owner != null) return Try(() => string.Join(" | ", Catalog.Providers(owner).Select(d => Quote(Catalog.ProviderName(d)))), "") is { Length: > 0 } l ? l : "string";
        if (p.Name == "SelectedProfileId" && profiles is { Count: > 0 }) return string.Join(" | ", profiles.Distinct().Select(Quote)) + " | (string & {})";
        return Of(p.PropertyType);
    }
    /// <summary>NINA keeps the choices of a text setting beside it: ImageType has ImageTypes, SelectedDevice has Devices.</summary>
    static List<string>? Choices(PropertyInfo p, object owner) {
        foreach (var n in new[] { p.Name + "s", p.Name.Replace("Selected", "") + "s" })
            if (Try(() => owner.GetType().GetProperty(n)?.GetValue(owner) as IEnumerable<string>, null) is { } l) return Try(() => l.Where(s => !string.IsNullOrEmpty(s)).Distinct().Take(60).ToList(), null);
        return null;
    }

    string Of(Type t) {
        t = Nullable.GetUnderlyingType(t) ?? t;
        if (t == typeof(string) || t == typeof(char) || t == typeof(Guid) || t == typeof(DateTime) || t == typeof(DateTimeOffset) || t == typeof(TimeSpan)) return "string";
        if (t == typeof(bool)) return "boolean";
        if (t.IsEnum) {
            if (named.TryGetValue(t, out var e)) return e;
            var name = named[t] = Unique(t.Name);
            shapes.AppendLine($"type {name} = {string.Join(" | ", Enum.GetNames(t).Select(Quote))} | (number & {{}});"); return name;
        }
        if (t.IsPrimitive || t == typeof(decimal)) return "number";
        if (t == typeof(FilterInfo)) return string.Join(" | ", filters.Distinct().Select(Quote).Append("(string & {})"));
        if (t == typeof(BinningMode)) return "{ X: number; Y: number }";
        if (t.IsInterface && !typeof(IEnumerable).IsAssignableFrom(t) || typeof(Delegate).IsAssignableFrom(t)) return "any";
        if (typeof(IDictionary).IsAssignableFrom(t)) return "Record<string, any>";
        if (typeof(IEnumerable).IsAssignableFrom(t)) {
            var of = t.IsArray ? t.GetElementType() : t.GetInterfaces().Append(t).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
            return of == null ? "any[]" : $"({Of(of)})[]";
        }
        if (named.TryGetValue(t, out var known)) return known;
        var fields = t.GetProperties().Where(p => p.CanWrite && Useful(p) && p.GetIndexParameters().Length == 0 && p.IsDefined(typeof(JsonPropertyAttribute), true)).ToList();
        if (fields.Count == 0) return named[t] = "any";
        var id = named[t] = Unique(t.Name);
        var body = string.Join("\n", fields.Select(p => Setting(p, null, "  "))); // may add more shapes first
        shapes.AppendLine($"interface {id} {{\n{body}\n}}");
        return id;
    }

    static T Try<T>(Func<T> f, T otherwise) { try { return f() ?? otherwise; } catch { return otherwise; } }
    static string Id(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
    static string Quote(string s) => JsonConvert.ToString(s);
    static string Doc(string s) => s.Replace("*/", "* /").Replace("\r", "").Replace("\n", " ");
}
