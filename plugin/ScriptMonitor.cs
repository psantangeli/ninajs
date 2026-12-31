using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
using Newtonsoft.Json.Linq;
using NINA.Core.Model;
using NINA.Core.Utility;

namespace NinaJs;

public enum ScriptState { Empty, Ready, Running, Pausing, Paused, Stopping, Finished, Failed, Stopped }
public enum LineMark { None, Caller, Current, Waiting, Stopped, Error }

public class ScriptLine(int number, string text) : BaseINPC {
    public int Number => number;
    public string Text => text;
    LineMark mark;
    public LineMark Mark { get => mark; set { if (mark != value) { mark = value; RaisePropertyChanged(); } } }
    int runs;
    public int Runs { get => runs; set { runs = value; RaisePropertyChanged(); RaisePropertyChanged(nameof(RunsText)); } }
    public string RunsText => runs > 1 ? "×" + runs : runs == 1 ? "✓" : "";
}

public enum EventKind { Step, Trigger, Log, Error, Command, Result }

public class ScriptEvent(EventKind kind, string text, int? line) : BaseINPC {
    internal double? Expected; internal double Seconds => (DateTime.Now - start).TotalSeconds;
    readonly DateTime start = DateTime.Now;
    public EventKind Kind => kind;
    public string Text => text;
    public string Time => start.ToString("HH:mm:ss");
    public string LineText => line == null ? "" : line.ToString()!;
    string result = "";
    /// <summary>Empty while running, then how long it took and how it ended.</summary>
    public string Result { get => result; private set { result = value; RaisePropertyChanged(); } }
    bool active, failed;
    public bool Active { get => active; set { active = value; RaisePropertyChanged(); } }
    public bool Failed { get => failed; private set { failed = value; RaisePropertyChanged(); } }
    internal void End(string status) {
        var s = DateTime.Now - start; var took = s.TotalMinutes >= 1 ? $"{(int)s.TotalMinutes}m {s.Seconds:00}s" : $"{s.TotalSeconds:0.0}s";
        Active = false; Failed = status == "FAILED";
        if (status == "CREATED") status = "STOPPED"; // what NINA sets when a run is cancelled
        if (kind == EventKind.Command && s.TotalSeconds < 1) took = "";
        Result = status == "FINISHED" || kind == EventKind.Command && Failed ? took : $"{status.ToLowerInvariant()} {took}".Trim(); // the error follows a command
    }
}

/// <summary>What the panel shows about one script. Changed only on the UI thread, whichever thread reports.</summary>
public class ScriptMonitor : BaseINPC {
    const int MaxEvents = 1000;
    // The file that the script is in is the one in view, unless the user went back to the main script.
    sealed class Source(string name) { public string Name => name; public ObservableCollection<ScriptLine> Lines { get; } = new(); }
    Source main = new(""), view; readonly Dictionary<string, Source> sources = new();
    public ScriptMonitor() => view = main;
    public ObservableCollection<ScriptLine> Lines => view.Lines;
    public ObservableCollection<ScriptLine> MainLines => main.Lines;
    /// <summary>The included file in view, or empty.</summary>
    public string Included => view == main ? "" : view.Name;
    public bool HasIncluded => view != main;
    void View(Source s) { if (view != s) { view = s; RaisePropertyChanged(nameof(Lines)); } Told(); }
    void Told() { foreach (var p in new[] { nameof(Included), nameof(HasIncluded), nameof(HasFiles), nameof(Viewed), nameof(From), nameof(BackText), nameof(AheadText), nameof(IsAhead) }) RaisePropertyChanged(p); }

    /// <summary>Where the script is, was stopped or has failed: innermost line first. Empty before the first instruction and after a normal end.</summary>
    (string File, int Line)[] here = [];
    bool away; // the user went back to the main script
    int? followed; // with several branches side by side, only one is followed, so the view does not jump between them
    // The place where Stop was pressed or an error happened. It stays marked and in view while the cleanup runs.
    List<((string File, int Line)[] At, LineMark Mark)>? held;
    /// <summary>With one file there is nothing to tell apart.</summary>
    public bool HasFiles => sources.Count > 1;
    public string Viewed => view.Name;
    /// <summary>The path of the included file in view, or null when it is the main script.</summary>
    internal string? IncludedPath { get { if (view == main) return null; lock (names) return paths.GetValueOrDefault(view.Name); } }
    /// <summary>The line in view where the script failed or was stopped.</summary>
    internal int? MarkedLine => LastLine <= view.Lines.Count && LastLine > 0 && view.Lines[LastLine - 1].Mark is LineMark.Error or LineMark.Stopped ? LastLine : null;
    public string From => HasIncluded && MainLine(here) is { } n ? $"called from {main.Name}, line {n}" : "";
    public string BackText => "◀ Back to " + main.Name;
    /// <summary>The main script is in view, but the script is in another file.</summary>
    public bool IsAhead => view == main && here.Length > 0 && here[0].File != main.Name;
    public string AheadText => IsAhead ? $"Go to {here[0].File}, line {here[0].Line} ▶" : "";
    /// <summary>Shows the main script and stays there, until Ahead, an error or the next start.</summary>
    public void Back() { away = true; Reveal(); }
    /// <summary>Shows the file the script is in, and follows it again.</summary>
    public void Ahead() { away = false; Reveal(); }
    void Reveal() {
        if (here.Length == 0) { View(main); return; }
        var old = view; View(!away && sources.TryGetValue(here[0].File, out var s) ? s : main);
        foreach (var p in here) if (p.File == view.Name) { LastLine = p.Line; LineReached?.Invoke(p.Line, old != view || !IsActive); return; }
    }
    void Show((string File, int Line)[] at) { if (at.Length > 0) { here = at; Reveal(); } }
    public ObservableCollection<ScriptEvent> Events { get; } = new();
    public ObservableCollection<string> Triggers { get; } = new();
    string fileName = "";
    public string FileName { get => fileName; private set { fileName = value; RaisePropertyChanged(); } }
    ScriptState state;
    public ScriptState State { get => state; private set { state = value; RaisePropertyChanged(); RaisePropertyChanged(nameof(IsActive)); RaisePropertyChanged(nameof(Badge)); } }
    /// <summary>The state in one word. A script that has failed says so while its cleanup still runs.</summary>
    public string Badge => state is ScriptState.Running && held is [(_, LineMark.Error)] ? "Failed" : state.ToString();
    public bool IsActive => state is ScriptState.Running or ScriptState.Pausing or ScriptState.Paused or ScriptState.Stopping;
    string headline = "Choose New to write a script, or Load to open one", detail = "";
    public string Headline { get => headline; private set { headline = value; RaisePropertyChanged(); } }
    public string Detail { get => detail; private set { detail = value; RaisePropertyChanged(); } }
    double done, total; string progressText = "";
    public double Done { get => done; private set { done = value; RaisePropertyChanged(); } }
    public double Total { get => total; private set { total = value; RaisePropertyChanged(); RaisePropertyChanged(nameof(HasProgress)); } }
    public bool HasProgress => total > 0;
    public string ProgressText { get => progressText; private set { progressText = value; RaisePropertyChanged(); } }
    DateTime started, ended;
    public string Elapsed => started == default ? "" : ((IsActive ? DateTime.Now : ended) - started).ToString(@"h\:mm\:ss");
    DateTime reported; bool triggerRunning;
    // Several run at once only inside nina.parallel. The detail line then speaks of the last one started.
    readonly List<ScriptEvent> steps = new();
    readonly SortedDictionary<int, ((string File, int Line)[] At, LineMark Mark, string Text)> places = new();
    internal void Tick() {
        if (!IsActive) return;
        RaisePropertyChanged(nameof(Elapsed));
        // Many instructions, exposures among them, report to NINA's status bar and not to the sequence, so time is shown for them
        if (steps.Count == 0 || triggerRunning || DateTime.Now - reported < TimeSpan.FromSeconds(3)) return;
        var s = steps[^1].Seconds;
        Detail = steps[^1].Expected is { } of && s <= of ? $"{s:0} of {of:0.#} s" : $"{TimeSpan.FromSeconds(s):h\\:mm\\:ss} so far";
    }

    /// <summary>The line to keep in view, and whether it must be shown even if the user is reading elsewhere in the file.</summary>
    public event Action<int, bool>? LineReached;
    /// <summary>The last of these, for a panel that opens later.</summary>
    public int LastLine { get; private set; } = 1;

    // Files by the names that stack traces use. Read by the script's thread, so kept apart from what is on screen.
    readonly object names = new(); readonly Dictionary<string, string> paths = new(); Regex frame = new("(?!)");

    static readonly object Alone = new(); // tests run without a dispatcher
    // Queued in order, so a slow screen never holds up the sequence
    static void Ui(Action a) { var d = Application.Current?.Dispatcher; if (d == null) lock (Alone) a(); else if (d.CheckAccess()) a(); else d.BeginInvoke(DispatcherPriority.Normal, a); }

    /// <summary>Must be called before anything else; the line numbers come from stack traces that name this file.</summary>
    public void Load(string file, string code) {
        lock (names) { paths.Clear(); paths[Path.GetFileName(file)] = file; Frame(); }
        Ui(() => {
            FileName = Path.GetFileName(file); Events.Clear(); Triggers.Clear(); steps.Clear(); places.Clear();
            here = []; away = false; followed = null; held = null; LastLine = 1; sources.Clear(); sources[FileName] = main = new Source(FileName); Fill(main, code); View(main);
            State = ScriptState.Ready; Headline = "Ready"; Detail = ""; Total = 0; started = default; RaisePropertyChanged(nameof(Elapsed));
        });
    }
    static string Shown(string code) => code.ReplaceLineEndings("\n").Replace("\t", "    ");
    static void Fill(Source s, string code) { var n = 0; foreach (var l in Shown(code).Split('\n')) s.Lines.Add(new ScriptLine(++n, l)); }

    /// <summary>Adds an included file and gives the name to run it under: its own, or with its folder when two files share one.</summary>
    internal string Include(string path, string code) {
        string name;
        lock (names) {
            if (paths.FirstOrDefault(p => string.Equals(p.Value, path, StringComparison.OrdinalIgnoreCase)).Key is { } known) { // a loop or a prompt runs it again, and it may have been corrected since
                Ui(() => { if (sources.TryGetValue(known, out var s) && string.Join("\n", s.Lines.Select(l => l.Text)) != Shown(code)) { s.Lines.Clear(); Fill(s, code); } });
                return known;
            }
            name = Path.GetFileName(path); if (paths.ContainsKey(name)) name = Path.GetFileName(Path.GetDirectoryName(path)) + "/" + name; if (paths.ContainsKey(name)) name = path;
            paths[name] = path; Frame();
        }
        Ui(() => { var s = sources[name] = new Source(name); Fill(s, code); Told(); });
        return name;
    }
    void Frame() => frame = new Regex(@"(?<=\(|\bat |\bat async )(" + string.Join("|", paths.Keys.OrderByDescending(n => n.Length).Select(Regex.Escape)) + @")(?: \[[^\]]*\])?:(\d+):\d+");
    /// <summary>Innermost first.</summary>
    (string File, int Line)[] Places(string trace) { lock (names) return frame.Matches(trace).Select(m => (m.Groups[1].Value, int.Parse(m.Groups[2].Value))).ToArray(); }
    /// <summary>The path of the file that a stack trace starts in.</summary>
    internal string? FileOf(string trace) { var at = Places(trace); lock (names) return at.Length > 0 ? paths[at[0].File] : null; }

    ScriptLine? LineAt((string File, int Line) p) => sources.TryGetValue(p.File, out var s) && p.Line > 0 && p.Line <= s.Lines.Count ? s.Lines[p.Line - 1] : null;
    /// <summary>Marks where the script is: one line in each file it goes through, and the lines that led there.</summary>
    void MarkAt((string File, int Line)[] at, LineMark mark) {
        foreach (var p in at.Reverse()) if (LineAt(p) is { } l) { if (at.First(x => x.File == p.File) == p) l.Mark = mark; else if (l.Mark == LineMark.None) l.Mark = LineMark.Caller; }
    }
    int? MainLine((string File, int Line)[] at) { foreach (var p in at) if (p.File == main.Name) return p.Line; return null; }
    string Inside((string File, int Line)[] at) => at.Length > 0 && at[0].File != main.Name ? $"  ({at[0].File}, line {at[0].Line})" : "";
    IEnumerable<ScriptLine> AllLines => sources.Values.SelectMany(s => s.Lines);

    internal void Problem(string message) => Ui(() => { MarkError(message); State = ScriptState.Failed; Headline = "This script has an error"; Detail = FirstLine(message); });
    internal void Start(bool paused) => Ui(() => { started = DateTime.Now; State = paused ? ScriptState.Pausing : ScriptState.Running; Headline = "Starting"; });
    internal void Pausing(bool on) => Ui(() => { if (IsActive && State != ScriptState.Stopping) State = on ? ScriptState.Pausing : ScriptState.Running; });

    internal void Stopping() => Ui(() => { if (!IsActive) return; held ??= Now(LineMark.Stopped); State = ScriptState.Stopping; Detail = ""; places.Clear(); if (held.Count > 0) MarkAll(); });
    List<((string File, int Line)[] At, LineMark Mark)> Now(LineMark mark) => places.Values.Select(p => (p.At, mark)).ToList();
    /// <summary>The script has failed, but its cleanup still has to run. The error is shown at once.</summary>
    internal void Failing(string message) => Ui(() => {
        Add(EventKind.Error, message, null, false); Detail = "";
        if (Places(message) is not { Length: > 0 } at) return;
        held = [(at, LineMark.Error)]; away = false; places.Clear(); followed = null; MarkAll(); Show(at); RaisePropertyChanged(nameof(Badge)); Headline = "Failed: " + FirstLine(message);
    });

    internal void CameraFree(string trouble) => Ui(() => { if (State == ScriptState.Paused) Detail = trouble != "" ? "Paused again. " + trouble : "Paused before this instruction. The camera is free for snapshots, and Resume puts the filter back. It does not undo other changes, such as where the mount points. Triggers do not run."; });
    internal void FilterBack(string name) => Ui(() => { if (State != ScriptState.Stopping) Detail = $"Putting the filter back to {name}."; });
    internal void CameraBusy() => Ui(() => { if (State != ScriptState.Stopping) Detail = "Waiting for the camera. NINA is still using it, for example for a snapshot or live view."; });

    /// <summary>The block says which of several parallel branches moves on.</summary>
    internal void Next(int block, string trace, bool waiting, string text) { var at = Places(trace); Ui(() => {
        places[block] = (at, waiting ? LineMark.Waiting : LineMark.Current, text + Inside(at)); MarkAll();
        State = State == ScriptState.Stopping ? State : waiting ? ScriptState.Paused : State == ScriptState.Paused ? ScriptState.Running : State;
        Detail = waiting ? "Paused before this instruction. Triggers do not run while paused." : "";
        // The place of a stop or an error stays in view during the cleanup
        if (held != null) return;
        if (waiting || followed is not { } f || f == block || !places.ContainsKey(f)) { followed = block; Show(at); }
    }); }
    /// <summary>The block goes on in a block of its own, or has ended.</summary>
    internal void Leave(int block, bool ended) => Ui(() => {
        if (!places.Remove(block)) return;
        if (places.Count > 0) MarkAll();
        if (followed != block) return;
        followed = null; if (ended && held == null && places.Count > 0) { followed = places.Keys.First(); Show(places[followed.Value].At); }
    });
    void MarkAll() {
        foreach (var l in AllLines) l.Mark = LineMark.None;
        foreach (var p in places.Values) MarkAt(p.At, p.Mark);
        foreach (var p in held ?? []) MarkAt(p.At, p.Mark);
        if (places.Count > 0) Headline = (held is [(_, LineMark.Error)] ? "Cleaning up: " : "") + string.Join("   |   ", places.Values.Select(p => p.Text));
    }
    // --- The prompt. Commands take the place of a script, so only the files they include have lines to show.

    ScriptEvent? command;
    internal void Session() => Ui(() => { sources.Clear(); sources["prompt"] = main = new Source("prompt"); View(main); });
    /// <summary>Forgets where the last command was stopped or failed.</summary>
    internal void Rest() => Ui(() => { if (!IsActive) Forget(); });
    void Forget() { here = []; away = false; followed = null; held = null; places.Clear(); MarkAll(); View(main); }
    internal void Command(string text) => Ui(() => {
        Forget(); Total = 0; Detail = ""; started = DateTime.Now; State = ScriptState.Running; Headline = FirstLine(text); command = Add(EventKind.Command, text, null, true);
    });
    /// <summary>Ends the command, with its result or its error.</summary>
    internal void Answer(ScriptState how, string text) => Ui(() => {
        command?.End(how == ScriptState.Finished ? "FINISHED" : how == ScriptState.Failed ? "FAILED" : "STOPPED"); command = null;
        if (how == ScriptState.Finished && text != "") Add(EventKind.Result, text, null, false);
        End(how, how == ScriptState.Failed ? text : "");
    });

    /// <summary>Returns what to call with the status when it has ended.</summary>
    internal Action<string> StepBegins(string trace, string text, double? seconds) {
        var at = Places(trace); ScriptEvent? step = null;
        Ui(() => { step = Add(EventKind.Step, text + Inside(at), MainLine(at), true); step.Expected = seconds; steps.Add(step); reported = default; });
        return status => Ui(() => {
            step!.End(status); steps.Remove(step); Detail = "";
            foreach (var f in at.GroupBy(p => p.File)) if (LineAt(f.First()) is { } l) { l.Runs++; if (status == "FAILED") l.Mark = LineMark.Error; }
        });
    }
    internal Action<string> TriggerFired(string text) { ScriptEvent? e = null; Ui(() => { e = Add(EventKind.Trigger, text, null, true); Detail = "Trigger: " + text; triggerRunning = true; }); return s => Ui(() => { e!.End(s); Detail = ""; triggerRunning = false; }); }
    internal void SetTriggers(IEnumerable<string> names) { var l = names.ToList(); Ui(() => { Triggers.Clear(); foreach (var n in l) Triggers.Add(n); }); }
    internal void Say(string text) => Ui(() => Add(EventKind.Log, text, null, false));
    internal void Progress(double d, double t, string text) => Ui(() => { Done = d; Total = t; ProgressText = string.IsNullOrEmpty(text) ? $"{d:0.##} of {t:0.##}" : $"{text}: {d:0.##} of {t:0.##}"; });
    internal void Live(ApplicationStatus s) {
        if (string.IsNullOrWhiteSpace(s.Status)) return;
        var t = s.ProgressType == ApplicationStatus.StatusProgressType.Percent ? s.Progress > 0 ? $"{s.Status} {s.Progress:P0}" : s.Status : $"{s.Status} {s.Progress:0} / {s.MaxProgress}";
        Ui(() => { if (steps.Count > 0) { Detail = t; reported = DateTime.Now; } });
    }
    internal void End(ScriptState how, string message) => Ui(() => {
        if (how == ScriptState.Stopped) held ??= Now(LineMark.Stopped);
        ended = DateTime.Now; Triggers.Clear(); steps.Clear(); places.Clear(); State = how;
        foreach (var e in Events) if (e.Active) e.End("STOPPED");
        MarkAll(); Headline = how.ToString(); Detail = FirstLine(message);
        if (how == ScriptState.Finished) { here = []; View(main); }
        if (how == ScriptState.Stopped) Reveal();
        // An error that was already shown leaves the view as the user has it
        if (how == ScriptState.Failed && (main.Name == "prompt" || !Events.Any(e => e.Kind == EventKind.Error && e.Text == message))) { Add(EventKind.Error, message, null, false); MarkError(message); }
        RaisePropertyChanged(nameof(Elapsed));
    });
    void MarkError(string message) { if (Places(message) is not { Length: > 0 } at) return; held = [(at, LineMark.Error)]; away = false; MarkAt(at, LineMark.Error); Show(at); }
    static string FirstLine(string s) => s.Split('\n')[0].Trim();
    ScriptEvent Add(EventKind k, string text, int? line, bool active) {
        while (Events.Count >= MaxEvents) Events.RemoveAt(0);
        var e = new ScriptEvent(k, text, line) { Active = active }; Events.Add(e); return e;
    }

    /// <summary>TakeExposure, {"ExposureTime":2} becomes "TakeExposure  ExposureTime 2".</summary>
    internal static string Describe(string name, string json) {
        var args = string.Join(", ", JObject.Parse(json).Properties().Select(p => $"{p.Name} {(p.Value is JContainer ? p.Value.ToString(Newtonsoft.Json.Formatting.None) : p.Value.ToString())}"));
        if (args.Length > 160) args = args[..160] + "…";
        return args == "" ? name : name + "  " + args;
    }
}
