using System.ComponentModel;
using System.ComponentModel.Composition;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Newtonsoft.Json;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Profile.Interfaces;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Utility;
using NINA.Sequencer.Validations;

namespace NinaJs;

/// <summary>
/// An instruction set whose steps come from a script instead of a fixed list. Each step is a real NINA instruction,
/// and conditions and triggers of this set and every set around it are handled as SequentialStrategy handles them.
/// </summary>
[ExportMetadata("Name", "JavaScript")]
[ExportMetadata("Description", "Runs a JavaScript file. Triggers and conditions around it apply between its steps.")]
[ExportMetadata("Icon", "ScriptSVG")]
[ExportMetadata("Category", "JavaScript")]
[Export(typeof(ISequenceItem))]
[Export(typeof(ISequenceContainer))]
[JsonObject(MemberSerialization.OptIn)]
public class ScriptContainer : SequentialContainer, IValidatable {
    readonly IProfileService profile;
    CancellationTokenSource? cts;
    Task? running;

    [ImportingConstructor]
    public ScriptContainer(IProfileService profile) {
        this.profile = profile;
        scriptFile = Path.Combine(Path.GetDirectoryName(typeof(ScriptContainer).Assembly.Location) ?? "", "demo.js");
    }

    /// <summary>Replaceable so the engine can be tested without NINA's main window.</summary>
    public Func<Catalog>? CatalogSource { get; set; }

    string scriptFile;
    [JsonProperty] public string ScriptFile { get => scriptFile; set { scriptFile = value; RaisePropertyChanged(); Validate(); } }

    string currentStep = "";
    public string CurrentStep { get => currentStep; private set { currentStep = value; RaisePropertyChanged(); } }

    string log = "";
    public string Log { get => log; private set { log = value; RaisePropertyChanged(); } }
    internal void AddLog(string line, bool shown = true) {
        Logger.Info("JavaScript: " + line);
        if (shown) Monitor.Say(line);
        var l = Log + $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}";
        Log = l.Length > 60000 ? l[^40000..] : l; // a whole night must not grow without limit
    }
    internal void SetStep(string s) => CurrentStep = s;

    /// <summary>What the panel shows.</summary>
    public ScriptMonitor Monitor { get; } = new();
    /// <summary>Raised when any script starts, from the panel or inside a NINA sequence.</summary>
    public static event Action<ScriptContainer>? Started;

    // Pausing holds the script before its next instruction. The running instruction always finishes.
    readonly object gateLock = new();
    TaskCompletionSource? gate;
    internal bool GateClosed { get { lock (gateLock) return gate != null; } }
    public void Pause() { lock (gateLock) gate ??= new(TaskCreationOptions.RunContinuationsAsynchronously); Monitor.Pausing(true); }
    public void Resume() { lock (gateLock) { gate?.TrySetResult(); gate = null; } Monitor.Pausing(false); }
    /// <summary>Lets one instruction through and pauses again.</summary>
    public void StepOnce() { lock (gateLock) { var g = gate; gate = new(TaskCreationOptions.RunContinuationsAsynchronously); g?.TrySetResult(); } }
    internal Task WaitAtGate(CancellationToken t) { lock (gateLock) return gate?.Task.WaitAsync(t) ?? Task.CompletedTask; }

    readonly List<ISequenceItem> items = new();
    /// <summary>The first running instruction. There are several only inside nina.parallel.</summary>
    internal ISequenceItem? Item { get { lock (items) return items.FirstOrDefault(); } }
    internal void Begin(ISequenceItem i) { lock (items) items.Add(i); SetStep(i.GetType().Name); }
    internal void Finish(ISequenceItem i) { lock (items) items.Remove(i); SetStep(Item?.GetType().Name ?? ""); }
    /// <summary>Skips what is running, as NINA's own skip button does.</summary>
    public void SkipInstruction() { ISequenceItem[] now; lock (items) now = items.ToArray(); foreach (var i in now) i.Skip(); }

    CancellationTokenSource? force;
    /// <summary>Ends what a stop leaves running: the functions given to nina.atEnd.</summary>
    public void ForceStop() { try { force?.Cancel(); } catch (ObjectDisposedException) { } }

    public ICommand BrowseCommand => new GalaSoft.MvvmLight.Command.RelayCommand(() => {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "JavaScript|*.js", FileName = ScriptFile };
        if (d.ShowDialog() == true) ScriptFile = d.FileName;
    });

    public override object Clone() {
        var c = new ScriptContainer(profile) { Icon = Icon, Name = Name, Category = Category, Description = Description, ScriptFile = ScriptFile, CatalogSource = CatalogSource };
        foreach (var t in GetTriggersSnapshot()) c.Add((ISequenceTrigger)t.Clone());
        foreach (var t in GetConditionsSnapshot()) c.Add((ISequenceCondition)t.Clone());
        return c;
    }

    public override bool Validate() {
        Issues.Clear();
        if (!File.Exists(ScriptFile)) Issues.Add("Script file not found");
        return Issues.Count == 0 & base.Validate();
    }

    public override Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) => running = Task.Run(async () => {
        using (force = new CancellationTokenSource())
        using (cts = CancellationTokenSource.CreateLinkedTokenSource(token)) {
            using var stopping = cts.Token.Register(Monitor.Stopping);
            try { await RunBlock(progress, cts.Token, force.Token); }
            // Interrupted on its own (skipped): ends quietly, as other instruction sets do
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        }
    });

    public override async Task Interrupt() {
        try { cts?.Cancel(); } catch (ObjectDisposedException) { }
        if (running != null) await running;
    }

    /// <summary>A command of the prompt, in place of a script file.</summary>
    internal Func<IProgress<ApplicationStatus>, CancellationToken, CancellationToken, Task>? Job;

    async Task RunBlock(IProgress<ApplicationStatus> progress, CancellationToken token, CancellationToken force) {
        if (Job is { } job) { Iterations = 0; await job(new Tee(progress, Monitor.Live), token, force); SetStep(""); return; }
        Log = "";
        if (!File.Exists(ScriptFile)) throw new FileNotFoundException("Script file not found: " + ScriptFile);
        var code = File.ReadAllText(ScriptFile);
        Monitor.Load(ScriptFile, code); Monitor.Start(GateClosed); Started?.Invoke(this);
        Includes.MakeLibrary();
        progress = new Tee(progress, Monitor.Live);
        Iterations = 0;
        var catalog = CatalogSource?.Invoke() ?? Catalog.FromNina(profile);
        foreach (var e in Entities()) e.SequenceBlockInitialize();
        try {
            // Without conditions this runs the script once; with a loop condition it runs again until the condition ends
            do {
                foreach (var e in Entities()) e.SequenceBlockStarted();
                await new ScriptRun(this, catalog, progress, token, force).Run(code, ScriptFile);
                Iterations++;
                foreach (var e in Entities()) e.SequenceBlockFinished();
            } while (CanContinue(null, null));
            Monitor.End(ScriptState.Finished, "");
        } catch (OperationCanceledException) { Monitor.End(ScriptState.Stopped, ""); throw; }
        catch (Exception ex) { AddLog("Stopped: " + ex.Message, false); Monitor.End(ScriptState.Failed, ex.Message); throw; }
        finally { SetStep(""); foreach (var e in Entities()) e.SequenceBlockTeardown(); }
    }

    IEnumerable<ISequenceEntity> Entities() => GetConditionsSnapshot().Cast<ISequenceEntity>().Concat(GetTriggersSnapshot());

    /// <summary>Same rule as NINA: each set up the chain must allow it, by its conditions or, without any, by being in its first pass.</summary>
    internal bool CanContinue(ISequenceItem? previous, ISequenceItem? next) {
        var ok = true;
        for (ISequenceContainer? c = this; c != null; c = c.Parent) {
            var active = (c as IConditionable)?.GetConditionsSnapshot().Any(x => x.Status != SequenceEntityStatus.DISABLED) == true;
            ok &= active ? ((IConditionable)c).CheckConditions(previous!, next!) : c.Iterations < 1;
        }
        return ok;
    }
    internal static async Task TriggersBefore(ISequenceContainer from, ISequenceItem? previous, ISequenceItem next, IProgress<ApplicationStatus> p, CancellationToken t) {
        for (ISequenceContainer? c = from; c != null; c = c.Parent) if (c is ITriggerable x) await x.RunTriggers(previous!, next, p, t);
    }
    internal static async Task TriggersAfter(ISequenceContainer from, ISequenceItem previous, IProgress<ApplicationStatus> p, CancellationToken t) {
        for (ISequenceContainer? c = from; c != null; c = c.Parent) if (c is ITriggerable x) await x.RunTriggersAfter(previous, null!, p, t);
    }

    static IEnumerable<ISequenceTrigger> TriggersInReach(ISequenceContainer from) {
        for (ISequenceContainer? c = from; c != null; c = c.Parent) if (c is ITriggerable t) foreach (var x in t.GetTriggersSnapshot()) if (x.Status != SequenceEntityStatus.DISABLED) yield return x;
    }
    internal void ShowTriggers(IEnumerable<ISequenceContainer> open) => Monitor.SetTriggers(open.SelectMany(TriggersInReach).Distinct().Select(Describe));
    static string Describe(ISequenceTrigger t) { var s = t.ToString() ?? ""; return s.StartsWith("Trigger: ") ? s[9..] : s; }

    /// <summary>Reports every trigger that fires until disposed.</summary>
    internal IDisposable WatchTriggers(ISequenceContainer from) {
        var watched = TriggersInReach(from).OfType<INotifyPropertyChanged>().ToList(); var open = new Dictionary<object, Action<string>>();
        void Changed(object? s, PropertyChangedEventArgs e) {
            if (e.PropertyName != "Status" || s is not ISequenceTrigger t) return;
            lock (open) {
                if (t.Status == SequenceEntityStatus.RUNNING) open[t] = Monitor.TriggerFired(Describe(t));
                else if (open.Remove(t, out var end)) end(t.Status.ToString());
            }
        }
        foreach (var w in watched) w.PropertyChanged += Changed;
        return new Undo(() => { foreach (var w in watched) w.PropertyChanged -= Changed; });
    }
    sealed class Undo(Action a) : IDisposable { public void Dispose() => a(); }
    sealed class Tee(IProgress<ApplicationStatus>? inner, Action<ApplicationStatus> also) : IProgress<ApplicationStatus> { public void Report(ApplicationStatus s) { also(s); inner?.Report(s); } }

    // The trigger list may be bound to the screen, so it only changes on the UI thread
    internal static void OnUi(Action a) { var d = Application.Current?.Dispatcher; if (d == null || d.CheckAccess()) a(); else d.Invoke(a); }
}
