using System.ComponentModel;
using System.ComponentModel.Composition;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Newtonsoft.Json;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using RelayCommand = GalaSoft.MvvmLight.Command.RelayCommand;

namespace NinaJs;

/// <summary>Loads and runs a script without the sequencer page, and follows any script that runs inside a normal sequence.</summary>
[Export(typeof(IDockableVM))]
public class ScriptPanelVM : DockableVM, IPromptHost {
    readonly IProfileService profile; readonly ICameraMediator camera; readonly IApplicationStatusMediator status; readonly ISequenceMediator sequencer; readonly IFramingAssistantVM framing;
    readonly PluginOptionsAccessor options;
    readonly DispatcherTimer timer;
    ScriptContainer? script;       // the script on screen, if it has run
    CancellationTokenSource? run;  // set while this panel is running a script
    DateTime stamp; bool polling;

    [ImportingConstructor]
    public ScriptPanelVM(IProfileService profile, ICameraMediator camera, IApplicationStatusMediator status, ISequenceMediator sequencer, IFramingAssistantVM framing) : base(profile) {
        (this.profile, this.camera, this.status, this.sequencer, this.framing) = (profile, camera, status, sequencer, framing);
        Title = "JavaScript"; AskWhereToSave = SaveDialog;
        if (Application.Current?.Resources["ScriptSVG"] is GeometryGroup g) ImageGeometry = g;
        options = new PluginOptionsAccessor(profile, Guid.Parse("5d1b8f0e-6c0f-4f0b-9a51-2f3c8a7e41d6"));
        NinaJs.Includes.LibraryChanged += () => { if (opened) _ = SendIncludes(); };
        Prompt = new Prompt(this, Journal); Watch(monitor);
        // Scripts started by the JavaScript instruction in a normal sequence show here too
        ScriptContainer.Started += s => {
            DateTime when = default; try { when = System.IO.File.GetLastWriteTimeUtc(s.ScriptFile); } catch (Exception e) { Logger.Error(e); }
            // It stays on screen, and can be run again, after it ends
            OnUi(() => { if (run == null) ShowRun(); script = s; File = s.ScriptFile; stamp = when; broken = false; notice = null; Monitor = s.Monitor; });
        };
        timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, async (_, _) => { Monitor.Tick(); Prompt.Monitor?.Tick(); Refresh(); await Poll(); }, Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        try { file = options.GetValueString("LastScript", ""); } catch (Exception e) { Logger.Error(e); }
        RestoreDraft();
        timer.Start();
    }

    // --- Edit mode. The editor starts the first time it is opened, so a night of running scripts never pays for it.

    /// <summary>Replaceable so the panel can be tested without a browser.</summary>
    public Func<IScriptEditor> MakeEditor { get; set; } = () => new MonacoEditor();
    /// <summary>Question, then true for yes, false for no, null for cancel.</summary>
    public Func<string, bool?> Ask { get; set; } = q => AskWindows(q) switch { MessageBoxResult.Yes => true, MessageBoxResult.No => false, _ => null };
    // NINA's own message box has no Yes, No and Cancel: it would only show OK
    static MessageBoxResult AskWindows(string q) => Application.Current?.MainWindow is { } w ? MessageBox.Show(w, q, "JavaScript", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Yes) : MessageBox.Show(q, "JavaScript", MessageBoxButton.YesNoCancel);
    public Func<string?> AskWhereToSave { get; set; } = () => null;
    public string DraftFile { get; set; } = Path.Combine(MonacoEditor.DataFolder, "draft.json");

    IScriptEditor? editor; bool opened;
    // An included file can be in the editor while the script that includes it stays the one that Start runs.
    bool inner; DateTime innerStamp;
    string document = "", documentText = NewText; bool newDocument = true; // what the editor holds, and the file it came from
    const string NewText = "// Type nina. to see everything NINA can do. Ctrl+Space shows suggestions, F5 saves and starts.\n\n";

    bool editing, dirty;
    public bool Editing { get => editing; private set { editing = value; RaisePropertyChanged(); RaisePropertyChanged(nameof(Running)); Refresh(); } }
    public bool Running => !editing;
    public bool Dirty { get => dirty; private set { dirty = value; RaisePropertyChanged(); Refresh(); } }
    public FrameworkElement? EditorView => editor?.View;
    string? editorNote;
    public string? EditorNote { get => editorNote; private set { editorNote = value; RaisePropertyChanged(); } }
    public bool CanEdit => !Busy;
    public bool CanSave => dirty || document == "";
    public bool IsInner => inner;
    public string InnerText => inner ? "◀ Back to " + Path.GetFileName(file) : "";
    static DateTime Written(string path) => System.IO.File.Exists(path) ? System.IO.File.GetLastWriteTimeUtc(path) : default;
    /// <summary>From an included file to the script that includes it. Edits are saved first, as when changing to Run.</summary>
    public ICommand BackToMainCommand => new RelayCommand(async () => { if (editing && inner && !Busy && (!dirty || await Save(false))) await Open(file, null); });

    public ICommand EditModeCommand => new RelayCommand(async () => await ShowEditor());
    public ICommand RunModeCommand => new RelayCommand(async () => { if (editing && await KeepEdits()) ShowRun(); });
    public ICommand NewCommand => new RelayCommand(async () => { if (!Busy && await MayDrop()) { Show("", NewText, true, false); await ShowEditor(); } });
    /// <summary>Puts what is framed on NINA's Framing page into the script as imagingTarget, or imagingTargets for a mosaic.</summary>
    public ICommand FramingCommand => new RelayCommand(() => {
        if (!editing || editor == null || !opened) return;
        try {
            if (Framed.From(framing) is { } f) { notice = null; editor.Insert(f); } else Note("Nothing is framed yet. Load an image on NINA's Framing page first.");
        } catch (Exception e) { Logger.Error(e); notice = "Could not read the framing: " + e.Message; }
        Refresh();
    });
    public ICommand SaveCommand => new RelayCommand(async () => await Save(false));
    public ICommand SaveAsCommand => new RelayCommand(async () => await Save(true));
    public ICommand SaveAndStartCommand => new RelayCommand(async () => await SaveAndStart());

    void BelowHint() { if (documentText == NewText) editor!.GoTo(3); }
    void ShowRun() { if (!editing) return; Editing = false; if (opened) editor!.Rest(true); }

    const string Waiting = "Unsaved edits from last time are waiting in Edit";

    public async Task ShowEditor() {
        if (Busy || editing) return;
        // The file in view, at the line where the script failed or was stopped. Unsaved edits come first.
        if (dirty && !inner && document != file && document != "") { var keep = document; await Load(keep, false); }
        await Open(dirty ? document : Code.IncludedPath ?? file, dirty && Code.IncludedPath != (inner ? document : null) ? null : Code.MarkedLine);
    }

    /// <summary>Puts a file in the editor and changes to Edit.</summary>
    async Task Open(string path, int? at) {
        if (path != document && path != "") {
            try {
                var (text, when) = await Task.Run(() => (System.IO.File.ReadAllText(path), Written(path)));
                (document, documentText, newDocument, inner, innerStamp) = (path, text, true, path != file && file != "", when);
                if (file == "") stamp = when; // opened from the prompt, with no script loaded
            } catch (Exception e) { Logger.Error(e); notice = "Could not open the file: " + e.Message; Refresh(); return; }
        }
        try {
            Editing = true;
            if (editor == null) {
                editor = MakeEditor(); RaisePropertyChanged(nameof(EditorView));
                editor.Dirty += d => { Dirty = d; if (!d) DropDraft(); };
                editor.Draft += KeepDraft;
                editor.Includes += async names => { includes = names; await SendIncludes(); };
                editor.Inserted += Note;
                editor.SavePressed += async () => await Save(false);
                editor.RunPressed += async () => await SaveAndStart();
            }
            if (!opened) { EditorNote = "Starting the editor…"; await editor.Open(); opened = true; EditorNote = null; }
            editor.Rest(false);
            if (newDocument) { editor.SetText(documentText, true, dirty); newDocument = false; BelowHint(); }
            if (notice == Waiting) notice = null;
            if (at is { } line) editor.GoTo(line);
            await SendIncludes(); // an included file may have changed meanwhile
            await SendTypes();
        } catch (Exception e) {
            Logger.Error(e); editor = null; opened = false; newDocument = true; RaisePropertyChanged(nameof(EditorView));
            EditorNote = "The editor could not start: " + e.Message + "\nIt needs the Microsoft Edge WebView2 Runtime. Scripts can still be edited in another program and run here.";
        }
        Refresh();
    }

    /// <summary>Says something for a few seconds, in place of the file name.</summary>
    async void Note(string text) { notice = text; Refresh(); await Task.Delay(6000); if (notice == text) { notice = null; Refresh(); } }

    string[] includes = [];
    async Task SendIncludes() {
        try {
            var (names, own, main) = (includes, document, inner ? file : document);
            var (files, missing, available) = await Task.Run(() => { NinaJs.Includes.MakeLibrary(); var f = NinaJs.Includes.Follow(names, own, main); return (f.Files, f.Missing, NinaJs.Includes.Available(main)); });
            if (editor != null && opened && names == includes && own == document) editor.SetIncludes(files, missing.Distinct().ToDictionary(n => n, n => NinaJs.Includes.Missing(n, own == main ? null : own, main)), available.Where(n => n != Path.GetFileName(own)));
        } catch (Exception e) { Logger.Error(e); }
    }

    /// <summary>Made again each time, so it follows the filters of the active profile.</summary>
    async Task SendTypes() {
        try {
            var types = await Task.Run(() => (CatalogSource?.Invoke() ?? Catalog.FromNina(profile)).Types());
            if (editor != null && opened) editor.SetTypes(types);
            // Also useful to an editor outside NINA
            await Task.Run(() => { Directory.CreateDirectory(Path.GetDirectoryName(DraftFile)!); System.IO.File.WriteAllText(Path.Combine(Path.GetDirectoryName(DraftFile)!, "nina.d.ts"), types); });
        } catch (Exception e) { Logger.Error(e); }
    }

    void Show(string path, string text, bool fresh, bool unsaved) {
        (document, documentText, inner) = (path, text, false); Dirty = unsaved; if (path == "") { File = ""; Monitor = new ScriptMonitor(); script = null; broken = false; notice = null; }
        if (editor != null && opened && editing) { editor.SetText(text, fresh, unsaved); newDocument = false; BelowHint(); _ = SendIncludes(); } else newDocument = true;
        if (!unsaved) DropDraft(); Refresh();
    }

    /// <summary>Asks before unsaved edits would be lost.</summary>
    async Task<bool> MayDrop() => !dirty || Ask("Save the changes to " + (document == "" ? "the new script" : Path.GetFileName(document)) + "?") switch { true => await Save(false), false => true, null => false };
    /// <summary>Run mode always shows what is in the file, so edits are saved on the way there.</summary>
    async Task<bool> KeepEdits() => (!dirty && document != "") || (document == "" && !dirty) || await Save(false);

    public async Task<bool> Save(bool elsewhere) {
        if (saving) return false;
        saving = true;
        try {
            var path = document;
            if (path == "" || elsewhere) { path = AskWhereToSave() ?? ""; if (path == "") return false; }
            else if (await Task.Run(() => Written(path)) is var there && there != default && there != (inner ? innerStamp : stamp) && Ask(Path.GetFileName(path) + " was changed by another program. Replace that version with yours?") != true) return false;
            // Edits kept from last time can be saved before the editor has been opened
            var inEditor = editor != null && opened && !newDocument; var (text, version) = inEditor ? await editor!.Current() : (documentText, 0);
            var when = await Task.Run(() => { System.IO.File.WriteAllText(path, text); return System.IO.File.GetLastWriteTimeUtc(path); });
            // Saved under another name, an included file becomes a script of its own
            if (path != document) inner = false; if (inner) innerStamp = when; else stamp = when;
            document = path; documentText = text; if (inEditor) editor!.Saved(version); Dirty = false; DropDraft(); _ = SendIncludes(); // the folder may be another one now
            await Read(inner ? file : path);
            return true;
        } catch (Exception e) { Logger.Error(e); notice = "Could not save the script: " + e.Message; Refresh(); return false; } finally { saving = false; }
    }
    bool saving;

    async Task SaveAndStart() {
        if (Busy || !editing || (dirty || document == "") && !await Save(false)) return;
        ShowRun(); if (!broken) await Run(false);
    }

    /// <summary>Main is the script that includes File, if there is one.</summary>
    record DraftNote(string File, string Text, string? Main = null);
    void KeepDraft(string text) { if (dirty) try { Directory.CreateDirectory(Path.GetDirectoryName(DraftFile)!); System.IO.File.WriteAllText(DraftFile, JsonConvert.SerializeObject(new DraftNote(document, text, inner ? file : null))); } catch (Exception e) { Logger.Error(e); } }
    void DropDraft() { try { System.IO.File.Delete(DraftFile); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    public void RestoreDraft() {
        try {
            if (!System.IO.File.Exists(DraftFile) || JsonConvert.DeserializeObject<DraftNote>(System.IO.File.ReadAllText(DraftFile)) is not { } d) return;
            (document, documentText, newDocument, dirty) = (d.File, d.Text, true, true); if (d.File != "") file = d.Main ?? d.File;
            if (d.Main != null) (inner, innerStamp) = (true, Written(d.File));
            notice = Waiting;
        } catch (Exception e) { Logger.Error(e); }
    }

    // --- Run mode

    /// <summary>Replaceable so the panel can be tested without NINA's main window.</summary>
    public Func<Catalog>? CatalogSource { get; set; }

    ScriptMonitor monitor = new();
    public ScriptMonitor Monitor { get => monitor; private set { monitor.PropertyChanged -= Changed; monitor = value; Watch(value); Prompt.Monitor?.Rest(); RaisePropertyChanged(); Refresh(); } }
    void Watch(ScriptMonitor m) { m.PropertyChanged += Changed; Journal.Script(m); }
    void Changed(object? s, PropertyChangedEventArgs e) {
        if (e.PropertyName is nameof(ScriptMonitor.HasFiles) or nameof(ScriptMonitor.HasIncluded) or nameof(ScriptMonitor.IsAhead)) Bar();
        if (e.PropertyName != nameof(ScriptMonitor.State)) return;
        if (Monitor.State == ScriptState.Stopping) stopped = DateTime.Now; Refresh();
    }

    // --- The prompt under the log. It has a session of its own; the panel shows its command while one runs.

    public Journal Journal { get; } = new();
    public Prompt Prompt { get; }
    /// <summary>What the box at the top speaks of: a command of the prompt while it runs, otherwise the script.</summary>
    public ScriptMonitor Status => Prompt.Shown ? Prompt.Monitor ?? Monitor : Monitor;
    /// <summary>What the code display shows: a file that a command is in, was stopped in or has failed in, otherwise the script.</summary>
    public ScriptMonitor Code => FromPrompt ? Prompt.Monitor! : Monitor;
    bool FromPrompt => Prompt.Monitor is { HasIncluded: true };
    bool PromptAhead => !FromPrompt && Prompt.Monitor is { IsAhead: true };
    public bool HasBar => Code.HasFiles || PromptAhead;
    public bool IsAhead => PromptAhead || Code.IsAhead;
    public string AheadText => PromptAhead ? Prompt.Monitor!.AheadText : Code.AheadText;
    public string BackText => !FromPrompt ? Code.BackText : file == "" ? "◀ Back" : "◀ Back to " + Path.GetFileName(file);
    public string FromText => FromPrompt ? "called from the prompt" : Code.From;
    void Bar() { foreach (var p in new[] { nameof(HasBar), nameof(IsAhead), nameof(AheadText), nameof(BackText), nameof(FromText) }) RaisePropertyChanged(p); }
    ScriptMonitor? wasCode, wasStatus; ScriptState wasState;
    void Views() {
        if (wasStatus != Status) { wasStatus = Status; RaisePropertyChanged(nameof(Status)); }
        if (wasCode != Code) { wasCode = Code; RaisePropertyChanged(nameof(Code)); }
        Bar();
    }
    void IPromptHost.PromptChanged() { if (Prompt.Monitor?.State is { } s && s != wasState) { wasState = s; if (s == ScriptState.Stopping) stopped = DateTime.Now; } Refresh(); }
    IProfileService IPromptHost.Profile => profile;
    Catalog IPromptHost.MakeCatalog() => CatalogSource?.Invoke() ?? Catalog.FromNina(profile);
    string IPromptHost.Script => file;
    bool IPromptHost.ScriptRuns => Monitor.IsActive || run != null;
    string IPromptHost.Folder => Path.GetDirectoryName(DraftFile)!;
    void IPromptHost.Say(string text) => Note(text);
    void IPromptHost.Report(ApplicationStatus s) => status.StatusUpdate(s);
    string? IPromptHost.Reserve() { if (NinaBusy) return "NINA is already running a sequence or an exposure"; camera.RegisterCaptureBlock(this); return null; }
    CameraLease IPromptHost.Camera => new(camera, this);
    void IPromptHost.Release() => camera.ReleaseCaptureBlock(this);
    /// <summary>The same check and the same camera lock as NINA's own sequencer, so only one of them can run.</summary>
    bool NinaBusy => sequencer.Initialized && sequencer.IsAdvancedSequenceRunning() || !camera.IsFreeToCapture(this);

    string file = "";
    public string File { get => file; private set { file = value; RaisePropertyChanged(); RaisePropertyChanged(nameof(Hint)); } }
    string? notice;
    public string Hint => notice ?? (Monitor.IsActive && run == null ? "Running inside NINA's sequence" : editing ? (document == "" ? "New script" : document) + (inner ? $"  (included, Start runs {Path.GetFileName(file)})" : "") + (dirty ? "  (not saved)" : "") : file == "" ? "No script loaded" : file);

    bool Busy => Monitor.IsActive || run != null || Prompt.Busy;
    public bool CanLoad => !Busy;
    public bool CanRun => Status.State is ScriptState.Paused or ScriptState.Pausing || !Busy && file != "" && !broken;
    public bool CanPause => Status.State == ScriptState.Running;
    public bool CanStep => Status.State == ScriptState.Paused || !Busy && file != "" && !broken;
    public bool CanSkip => Busy && Active?.Item != null;
    /// <summary>What the buttons act on.</summary>
    ScriptContainer? Active => Prompt.Busy ? Prompt.Box : script;
    // A second Stop skips the cleanup, so a double click must not count as two
    public bool CanStop => Busy && (Status.State != ScriptState.Stopping || DateTime.Now - stopped > TimeSpan.FromSeconds(1.5));
    public string StopText => Status.State == ScriptState.Stopping ? "Stop now" : "Stop";
    public string StopHint => Status.State == ScriptState.Stopping ? "Stop at once, without the rest of the cleanup" : Prompt.Shown ? "Stop the command. The prompt's session stays." : "Stop the script. Its cleanup still runs.";
    DateTime stopped;
    public string RunText => Status.IsActive ? "Resume" : "Start";
    bool broken;
    void Refresh() { Views(); foreach (var p in new[] { nameof(CanLoad), nameof(CanRun), nameof(CanPause), nameof(CanStep), nameof(CanSkip), nameof(CanStop), nameof(StopText), nameof(StopHint), nameof(RunText), nameof(Hint), nameof(CanEdit), nameof(CanSave), nameof(IsInner), nameof(InnerText) }) RaisePropertyChanged(p); }

    public ICommand LoadCommand => new RelayCommand(async () => {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "JavaScript|*.js;*.mjs", Title = "Load a script" };
        if (System.IO.File.Exists(file)) { d.InitialDirectory = Path.GetDirectoryName(file); d.FileName = Path.GetFileName(file); }
        if (d.ShowDialog() == true && await MayDrop()) await Load(d.FileName);
    });
    public ICommand RunCommand => new RelayCommand(async () => { if (Status.IsActive) Active?.Resume(); else await Run(false); });
    public ICommand PauseCommand => new RelayCommand(() => Active?.Pause());
    public ICommand StepCommand => new RelayCommand(async () => { if (Status.IsActive) Active?.StepOnce(); else await Run(true); });
    public ICommand SkipCommand => new RelayCommand(() => Active?.SkipInstruction());
    public ICommand StopCommand => new RelayCommand(Stop);
    public ICommand BackCommand => new RelayCommand(() => { Code.Back(); Refresh(); });
    public ICommand AheadCommand => new RelayCommand(() => { (PromptAhead ? Prompt.Monitor! : Code).Ahead(); Refresh(); });

    public Task Load(string path) => Load(path, true);
    /// <summary>Shows a script in both modes.</summary>
    async Task Load(string path, bool intoEditor) {
        if (Busy || !await Read(path) || !intoEditor) return;
        Show(path, loaded, document != path, false);
    }
    string loaded = "";

    /// <summary>Reads and checks a script for Run mode.</summary>
    async Task<bool> Read(string path) {
        if (Busy) return false;
        try {
            var (code, when) = await Task.Run(() => (System.IO.File.ReadAllText(path), System.IO.File.GetLastWriteTimeUtc(path)));
            if (Busy) return false;
            stamp = when; File = path; notice = null; loaded = code;
            var m = new ScriptMonitor(); m.Load(path, code); Monitor = m; script = null;
            var error = await Task.Run(() => ScriptRun.Check(code, Path.GetFileName(path)));
            if (Monitor != m) return false;
            broken = error != null; if (broken) m.Problem(error!);
            try { options.SetValueString("LastScript", path); } catch (Exception e) { Logger.Error(e); }
            return true;
        } catch (Exception e) { Logger.Error(e); notice = "Could not load the script: " + e.Message; return false; }
        finally { Refresh(); }
    }

    /// <summary>Shows the last script at start, and shows it again after it is saved in an editor.</summary>
    async Task Poll() {
        if (polling || Busy || file == "") return;
        polling = true;
        try {
            var now = await Task.Run(() => System.IO.File.Exists(file) ? System.IO.File.GetLastWriteTimeUtc(file) : default);
            if (inner && !Busy && !saving) {
                var path = document; var (there, text) = await Task.Run(() => Written(path) is var w && w != default && w != innerStamp ? (w, System.IO.File.ReadAllText(path)) : (default, ""));
                if (there != default && inner && document == path && !Busy && !saving) {
                    if (dirty) notice ??= "This file was also changed by another program";
                    else { (documentText, innerStamp) = (text, there); if (editor != null && opened && !newDocument) editor.SetText(text, false, false); }
                    Refresh();
                }
            }
            if (now == default || now == stamp || Busy || saving) return;
            // Unsaved edits are never replaced: saving asks which version to keep
            if (dirty && document == file) { if (stamp == default) { var had = notice; await Read(file); notice = had; Refresh(); } else if (notice == null) { notice = "This file was also changed by another program"; Refresh(); } }
            else await Load(file, document == file || !dirty && !inner);
        } catch (Exception e) { Logger.Error(e); } finally { polling = false; }
    }

    public async Task Run(bool stepping) {
        if (Busy || file == "") return;
        if (NinaBusy) { notice = "NINA is already running a sequence or an exposure"; Refresh(); return; }
        notice = null;
        using var cts = run = new CancellationTokenSource();
        try {
            camera.RegisterCaptureBlock(this);
            var name = Path.GetFileNameWithoutExtension(file);
            var root = new SequenceRootContainer { Name = name, SequenceTitle = name }; var target = new TargetAreaContainer();
            root.Add(new StartAreaContainer()); root.Add(target); root.Add(new EndAreaContainer());
            var s = new ScriptContainer(profile) { Name = "JavaScript", ScriptFile = file, CatalogSource = CatalogSource };
            s.Pausing.Camera = new(camera, this);
            target.Add(s); script = s; Monitor = s.Monitor;
            if (stepping) s.Pause();
            Logger.Info("JavaScript panel starts " + file);
            await new NINA.Sequencer.Sequencer(root).Start(new Forward(p => { p.Source = "JavaScript"; status.StatusUpdate(p); }), cts.Token, true);
        } catch (Exception e) { Logger.Error(e); notice = e.Message; }
        finally {
            camera.ReleaseCaptureBlock(this); run = null;
            status.StatusUpdate(new ApplicationStatus { Source = "JavaScript", Status = "" });
            Logger.Info("JavaScript panel finished"); Refresh();
        }
    }
    void Stop() {
        if (!CanStop) return;
        if (Prompt.Busy) { if (Status.State != ScriptState.Stopping) stopped = DateTime.Now; Prompt.Stop(); return; }
        if (Monitor.State == ScriptState.Stopping) { script?.ForceStop(); return; }
        stopped = DateTime.Now; if (run != null) run.Cancel(); else if (Monitor.IsActive) sequencer.CancelAdvancedSequence();
    }

    string? SaveDialog() {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = "JavaScript|*.js", DefaultExt = ".js", Title = "Save the script", FileName = document == "" ? "script.js" : Path.GetFileName(document) };
        if (Path.GetDirectoryName(document != "" ? document : options.GetValueString("LastScript", "")) is { Length: > 0 } dir) d.InitialDirectory = dir;
        return d.ShowDialog() == true ? d.FileName : null;
    }

    static void OnUi(Action a) { var d = Application.Current?.Dispatcher; if (d == null || d.CheckAccess()) a(); else d.BeginInvoke(a); }
    sealed class Forward(Action<ApplicationStatus> to) : IProgress<ApplicationStatus> { public void Report(ApplicationStatus s) => to(s); }
}
