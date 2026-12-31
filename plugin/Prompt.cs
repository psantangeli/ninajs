using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using Newtonsoft.Json;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Container;
using RelayCommand = GalaSoft.MvvmLight.Command.RelayCommand;

namespace NinaJs;

/// <summary>The log on screen: what the prompt did, and what the loaded script did in its last run.</summary>
public sealed class Journal {
    const int Most = 2000;
    public ObservableCollection<ScriptEvent> Lines { get; } = new();
    ScriptMonitor? script; readonly HashSet<ScriptEvent> scripts = new();

    /// <summary>A new run or another script takes the place of the last one's lines. Those of the prompt stay.</summary>
    internal void Script(ScriptMonitor m) {
        if (script != null) script.Events.CollectionChanged -= OfScript;
        Drop(); script = m; foreach (var e in m.Events) Take(e);
        m.Events.CollectionChanged += OfScript;
    }
    void OfScript(object? s, NotifyCollectionChangedEventArgs e) {
        if (e.Action == NotifyCollectionChangedAction.Reset) { Drop(); return; }
        foreach (ScriptEvent x in e.OldItems ?? Array.Empty<ScriptEvent>()) { scripts.Remove(x); Lines.Remove(x); }
        foreach (ScriptEvent x in e.NewItems ?? Array.Empty<ScriptEvent>()) Take(x);
    }
    void Take(ScriptEvent e) { scripts.Add(e); Add(e); }
    void Drop() { foreach (var e in scripts) Lines.Remove(e); scripts.Clear(); }

    internal void Prompt(ScriptMonitor m) => m.Events.CollectionChanged += (_, e) => { foreach (ScriptEvent x in e.NewItems ?? Array.Empty<ScriptEvent>()) Add(x); };
    internal void Add(ScriptEvent e) { while (Lines.Count >= Most) { scripts.Remove(Lines[0]); Lines.RemoveAt(0); } Lines.Add(e); }
    internal void Clear() { Lines.Clear(); scripts.Clear(); }
}

/// <summary>What the prompt needs from the panel around it.</summary>
interface IPromptHost {
    IProfileService Profile { get; }
    Catalog MakeCatalog();
    /// <summary>The script on screen. Its folder is the first place that include looks in.</summary>
    string Script { get; }
    /// <summary>True while a script runs, or starts.</summary>
    bool ScriptRuns { get; }
    /// <summary>Reserves the camera as NINA's own sequencer does, or says why instructions cannot run now.</summary>
    string? Reserve(); void Release();
    /// <summary>For giving it back during a pause.</summary>
    CameraLease Camera { get; }
    void Report(ApplicationStatus s); void Say(string note); void PromptChanged();
    string Folder { get; }
}

public enum Taken { Yes, More, No }

/// <summary>
/// Runs what is typed under the log, one command at a time. All commands share one session, apart from any script,
/// until it is reset.
/// </summary>
public sealed class Prompt : BaseINPC {
    readonly IPromptHost host; readonly Journal journal;
    internal Prompt(IPromptHost host, Journal journal) => (this.host, this.journal) = (host, journal);

    sealed record Session(ScriptContainer Box, ScriptRun Run);
    Task<Session>? session; CancellationTokenSource? cts; bool told, early;

    /// <summary>The instruction set that all commands of this session run in, once there is one.</summary>
    internal ScriptContainer? Box { get; private set; }
    internal ScriptMonitor? Monitor => Box?.Monitor;
    /// <summary>A command is running.</summary>
    public bool Busy { get; private set; }
    /// <summary>The same, but not for one that is over at once, so that the panel does not flicker.</summary>
    internal bool Shown => Busy && told;
    public string Hint => host.ScriptRuns ? "A script is running. The prompt is free when it has ended." : Shown ? "A command is running" : "Type JavaScript and press Enter. Tab completes.";

    async void SetBusy(bool on) {
        Busy = on; early = false; if (!on) { told = false; Tell(); return; }
        await Task.Delay(250); if (Busy && !told) { told = true; Tell(); }
    }
    internal void Tell() { RaisePropertyChanged(nameof(Busy)); RaisePropertyChanged(nameof(Hint)); host.PromptChanged(); }

    async Task<Session> Open() {
        try { return await (session ??= Start()); } catch { session = null; throw; }
        async Task<Session> Start() {
            var box = new ScriptContainer(host.Profile) { Name = "JavaScript prompt" };
            box.Monitor.Session(); journal.Prompt(box.Monitor); box.Monitor.PropertyChanged += (_, e) => { if (Box == box && e.PropertyName is nameof(ScriptMonitor.State) or nameof(ScriptMonitor.HasIncluded) or nameof(ScriptMonitor.IsAhead)) host.PromptChanged(); };
            var run = await Task.Run(() => { Includes.MakeLibrary(); return ScriptRun.Session(box, host.MakeCatalog()); });
            Box = box; return new(box, run);
        }
    }

    /// <summary>Runs a command, or says that it is not finished or cannot run now.</summary>
    public async Task<Taken> Submit(string text) {
        if (string.IsNullOrWhiteSpace(text)) return Taken.Yes;
        if (Refused()) return Taken.No;
        SetBusy(true);
        try {
            var s = await Open(); var typed = await Task.Run(() => s.Run.Read(text));
            if (typed.More) { SetBusy(false); return Taken.More; }
            text = text.TrimEnd(); Remember(text);
            if (typed.Error != null) { s.Box.Monitor.Command(text); s.Box.Monitor.Answer(ScriptState.Failed, typed.Error); SetBusy(false); return Taken.Yes; }
            Logger.Info("JavaScript prompt: " + text); var script = host.Script;
            _ = Execute(s, text, async (p, t, f) => {
                var usable = true; ScriptState how; string answer;
                try { (answer, usable) = await s.Run.Command(typed, script == "" ? null : script, p, t, f); how = t.IsCancellationRequested ? ScriptState.Stopped : ScriptState.Finished; }
                catch (Exception e) { (how, answer) = (ScriptState.Failed, e.Message); }
                if (!usable) { s.Box.AddLog("The command did not stop by itself, so its session was ended. The next command starts a new one."); await s.Run.Shut(p, t, f); }
                s.Box.Monitor.Answer(how, answer); return usable;
            });
            return Taken.Yes;
        } catch (Exception e) { Logger.Error(e); journal.Add(new ScriptEvent(EventKind.Error, "The prompt could not start: " + e.Message, null)); SetBusy(false); return Taken.No; }
    }

    bool Refused() {
        var why = host.ScriptRuns ? "A script is running. The prompt is free when it has ended." : Busy ? "The last command is still running. Stop ends it." : null;
        if (why != null) host.Say(why); return why != null;
    }

    /// <summary>In a sequence of its own, like a script, so that triggers and other plugins find what they expect.</summary>
    async Task Execute(Session s, string text, Func<IProgress<ApplicationStatus>, CancellationToken, CancellationToken, Task<bool>> job) {
        var target = new TargetAreaContainer(); var kept = true; var ran = false; var reserved = false; using var stop = cts = new CancellationTokenSource();
        try {
            if (early) stop.Cancel();
            s.Run.Locked = host.Reserve(); reserved = s.Run.Locked == null;
            var root = new SequenceRootContainer { Name = s.Box.Name, SequenceTitle = s.Box.Name };
            root.Add(new StartAreaContainer()); root.Add(target); root.Add(new EndAreaContainer());
            s.Box.ResetProgress(); target.Add(s.Box); s.Box.Pausing.Reset(); s.Box.Pausing.Camera = reserved ? host.Camera : null; s.Box.Resume(); s.Box.Monitor.Command(text);
            s.Box.Job = async (p, t, f) => { ran = true; kept = await job(p, t, f); };
            await Task.Run(() => root.Run(new Forward(p => { p.Source = "JavaScript"; host.Report(p); }), stop.Token));
        } catch (OperationCanceledException) { } catch (Exception e) { Logger.Error(e); s.Box.Monitor.Answer(ScriptState.Failed, e.Message); ran = true; }
        finally {
            try { target.Remove(s.Box); } catch (Exception e) { Logger.Error(e); }
            cts = null; if (reserved) host.Release(); host.Report(new ApplicationStatus { Source = "JavaScript", Status = "" });
            if (!ran) s.Box.Monitor.Answer(ScriptState.Stopped, ""); // stopped before it began
            if (!kept) Forget();
            SetBusy(false);
        }
    }
    sealed class Forward(Action<ApplicationStatus> to) : IProgress<ApplicationStatus> { public void Report(ApplicationStatus s) => to(s); }
    void Forget() { session = null; Box = null; }

    /// <summary>Ends the command, not the session. A second time, also the cleanup that is still running.</summary>
    internal void Stop() { if (Monitor?.State == ScriptState.Stopping) Box!.ForceStop(); else if (cts is { } c) c.Cancel(); else early = Busy; }

    public ICommand ClearCommand => new RelayCommand(journal.Clear);
    public ICommand ResetCommand => new RelayCommand(async () => await Reset());
    /// <summary>Ends the session, with what was given to nina.atEnd. The next command starts a new one.</summary>
    public async Task Reset() {
        if (Refused()) return;
        if (session != null) {
            SetBusy(true);
            try {
                var s = await Open();
                if (s.Run.HasCleanup) {
                    // It may have to park the mount, so it runs as a command does
                    if (host.Reserve() is { } why) { host.Say(why + ", so what nina.atEnd was given cannot run now"); SetBusy(false); return; }
                    host.Release();
                    await Execute(s, "Reset", async (p, t, f) => { await s.Run.Shut(p, t, f); s.Box.Monitor.Answer(t.IsCancellationRequested ? ScriptState.Stopped : ScriptState.Finished, ""); return false; });
                } else { await Task.Run(() => s.Run.Shut(new Progress<ApplicationStatus>(), CancellationToken.None, CancellationToken.None)); Forget(); SetBusy(false); }
            } catch (Exception e) { Logger.Error(e); Forget(); SetBusy(false); }
        }
        journal.Add(new ScriptEvent(EventKind.Log, "New session", null));
    }

    /// <summary>What could follow the text before the cursor, and where it starts.</summary>
    public async Task<(int From, string[] Options)> Complete(string before) {
        if (Busy || host.ScriptRuns) return (before.Length, []);
        try { var s = await Open(); var script = host.Script; return await Task.Run(() => s.Run.Complete(before, script == "" ? null : script)); }
        catch (Exception e) { Logger.Error(e); return (before.Length, []); }
    }

    // --- What was typed before. It outlives sessions and NINA itself.

    List<string>? past; int at; string draft = "";
    string PastFile => Path.Combine(host.Folder, "prompt-history.json");
    List<string> Past { get { if (past == null) { try { past = File.Exists(PastFile) ? JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(PastFile)) : null; } catch (Exception e) { Logger.Error(e); } past ??= new(); at = past.Count; } return past; } }
    void Remember(string text) {
        Past.Remove(text); Past.Add(text); if (Past.Count > 200) Past.RemoveAt(0); at = Past.Count; draft = "";
        try { Directory.CreateDirectory(host.Folder); File.WriteAllText(PastFile, JsonConvert.SerializeObject(Past)); } catch (Exception e) { Logger.Error(e); }
    }
    /// <summary>The command before or after the one shown, or null when there is none.</summary>
    public string? Older(string now) { var p = Past; if (at == 0) return null; if (at == p.Count) draft = now; return p[--at]; }
    public string? Newer() { var p = Past; return at >= p.Count ? null : ++at == p.Count ? draft : p[at]; }
}
