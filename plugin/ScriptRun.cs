using System.Collections.Concurrent;
using System.IO;
using Microsoft.ClearScript;
using Microsoft.ClearScript.JavaScript;
using Microsoft.ClearScript.V8;
using Newtonsoft.Json.Linq;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Utility;
using NINA.Sequencer.Validations;

namespace NinaJs;

/// <summary>One pass of one script.</summary>
public partial class ScriptRun(ScriptContainer owner, Catalog catalog, IProgress<ApplicationStatus> progress, CancellationToken token, CancellationToken force) {
    static readonly TimeSpan Grace = TimeSpan.FromSeconds(3);
    Catalog Known => catalog;
    const string Stopped = "The sequence was stopped", BlockEnded = "A condition ended this instruction set";

    V8ScriptEngine engine = null!; ScriptObject hooks = null!; string main = "";
    readonly HashSet<string> included = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentDictionary<int, Scope> scopes = new(); Scope top = null!; int lastId, begun;
    // Triggers of two parallel branches never run at the same time, or both could flip the mount
    readonly SemaphoreSlim triggerTurn = new(1);
    int cleaning, stepping;
    volatile bool abandoned; // the script ignored Stop: whatever it still calls never answers

    public async Task Run(string code, string file) {
        main = Path.GetFullPath(file); included.Add(main); var fileName = Path.GetFileName(file);
        top = new Scope { Id = 0, Container = owner, Cts = CancellationTokenSource.CreateLinkedTokenSource(token) }; scopes[0] = top;
        ShowTriggers();
        engine = new V8ScriptEngine(V8ScriptEngineFlags.EnableTaskPromiseConversion); AddModules(engine);
        Exception? failure = null;
        try {
            hooks = (ScriptObject)((ScriptObject)engine.Evaluate("prelude.js", Text("prelude.js"))).InvokeAsFunction(new HostApi(this));
            var script = Task.Run(async () => {
                if (engine.Evaluate(new DocumentInfo(fileName) { Category = ModuleCategory.Standard }, code) is Task t) await t;
            });
            if (!await Leaves(script, token)) { owner.AddLog("The script did not stop by itself and was ended"); }
            else try { await script; }
                catch when (token.IsCancellationRequested) { }
                catch when (top.Ended) { owner.AddLog("A condition ended this instruction set"); }
                catch (Exception ex) when (ex is IScriptEngineException s) { NINA.Core.Utility.Logger.Error(ex); failure = new SequenceEntityFailedException(Readable(Stack(s) ?? s.ErrorDetails ?? ex.Message)); }
            if (failure == null && !token.IsCancellationRequested && (top.Step is { IsCompleted: false } || top.Open.Count > 0)) {
                failure = new SequenceEntityFailedException("The script ended while an instruction was still running. An await is missing.");
                if (top.Step is { } last) try { await last; } catch { }
                abandoned = true;
            }
            if (failure != null) owner.Monitor.Failing(failure.Message);
            foreach (var s in scopes.Values.OrderByDescending(s => s.Id)) try { await Close(s); } catch (Exception e) { failure ??= e; }
            token.ThrowIfCancellationRequested();
            if (failure != null) throw failure;
        } finally { abandoned = true; engine.Dispose(); }
    }

    /// <summary>
    /// Waits for part of the script. After a stop it gets time to end the running instruction, leave its blocks and clean up.
    /// One that does neither for a few seconds is ended, and false returned.
    /// </summary>
    async Task<bool> Leaves(Task part, CancellationToken stop) {
        var stopped = new TaskCompletionSource(); using var reg = stop.Register(() => stopped.TrySetResult());
        if (await Task.WhenAny(part, stopped.Task) == part) return true;
        var quiet = DateTime.UtcNow; var before = Volatile.Read(ref cleaning);
        while (!part.IsCompleted) {
            if (Volatile.Read(ref stepping) > 0 || Volatile.Read(ref cleaning) > before) quiet = DateTime.UtcNow;
            else if (DateTime.UtcNow - quiet > Grace) {
                if (before == 0) abandoned = true; engine.Interrupt(); await Task.WhenAny(part, Task.Delay(500, CancellationToken.None)); engine.CancelInterrupt();
                _ = part.ContinueWith(t => t.Exception, TaskScheduler.Default); return false;
            }
            await Task.WhenAny(part, Task.Delay(100, CancellationToken.None));
        }
        return true;
    }

    /// <summary>The error's own stack, which also has the lines that led there through an await. Null when it names no file of the script.</summary>
    string? Stack(IScriptEngineException e) { try { return e.ScriptExceptionAsObject is ScriptObject o && o["stack"] is string t && owner.Monitor.FileOf(t) != null ? t : null; } catch { return null; } }

    /// <summary>Without the frames of this plugin's own prelude.</summary>
    static string Readable(string s) => string.Join("\n", s.Replace(" [temp]", "").Split('\n').Where(l => !l.Contains("prelude.js") && !l.Contains("HostDelegate.<anonymous>") && !l.Contains("V8ScriptEngine [internal]")));

    /// <summary>Null, or the syntax error. Runs nothing.</summary>
    public static string? Check(string code, string fileName) {
        using var engine = new V8ScriptEngine();
        try { using var _ = engine.Compile(new DocumentInfo(fileName) { Category = ModuleCategory.Standard }, code); return null; }
        catch (Exception ex) when (ex is IScriptEngineException s) { return s.ErrorDetails ?? ex.Message; }
    }

    static string Text(string resource) { using var r = new StreamReader(typeof(ScriptRun).Assembly.GetManifestResourceStream(resource)!); return r.ReadToEnd(); }

    /// <summary>Null, or why this block can run nothing more.</summary>
    Exception? Refusal(Scope s) {
        Scope? c = s; var ended = false;
        for (; c != null; c = c.Parent) { ended |= c.Ended; if (c.Cleanup) break; }
        if (c != null) { if (c.Token.IsCancellationRequested || c.Closing != null) return new InvalidOperationException("The cleanup was stopped"); }
        else if (idle) return new InvalidOperationException("Nothing runs between two commands of the prompt. An await is missing.");
        else if (abandoned || token.IsCancellationRequested) return new InvalidOperationException(Stopped + ". Instructions that must still run belong in nina.atEnd(...)");
        if (ended) return new InvalidOperationException(BlockEnded);
        return s.Closing != null ? new InvalidOperationException("This block has already ended. An await is missing.") : null;
    }
    /// <summary>Between two commands of the prompt.</summary>
    volatile bool idle;
    Scope At(int ctx) => scopes.TryGetValue(ctx, out var s) ? s : throw new InvalidOperationException("This block has already ended. An await is missing.");
    void CheckAlive(Scope s) { if (Refusal(s) is { } e) throw e; }
    /// <summary>Late, so that a script which tries again and again cannot keep the engine busy.</summary>
    async Task<T> Refuse<T>(Exception e) { await Task.Delay(100); if (abandoned) await new TaskCompletionSource().Task; throw e; }
    static bool Cleaning(Scope? s) { for (; s != null; s = s.Parent) if (s.Cleanup) return true; return false; }
    /// <summary>True when the block, or one around it, was ended by a condition and not by Stop.</summary>
    static bool HasEnded(Scope? s) { for (; s != null; s = s.Parent) { if (s.Ended) return true; if (s.Cleanup) return false; } return false; }

    void End(Scope s, string why) {
        if (s.Ended || s.Closing != null) return;
        s.Ended = true; if (s != top) owner.AddLog(why);
        try { s.Cts.Cancel(); } catch (ObjectDisposedException) { }
    }

    // --- Blocks

    static readonly ISequenceCondition[] None = [];

    Task<int> Open(int ctx, string kind, string json) {
        var outer = At(ctx);
        if (Refusal(outer) is { } no) return Refuse<int>(no);
        bool busy; lock (outer.Open) busy = outer.Step is { IsCompleted: false } || outer.Open.Any(o => !(o.Parallel && kind == "parallel"));
        if (busy) throw new InvalidOperationException($"nina.{kind} was started while something else was running. Put await before each instruction and block.");
        var conditions = kind == "loopWhile" ? JArray.Parse(json).Select(c => catalog.Condition((string)c["condition"]!, c["settings"]!.ToString())).ToArray() : None;
        var target = kind == "target" ? catalog.Target(json) : null;
        var s = Add(outer, target, conditions, false); s.Parallel = kind == "parallel";
        owner.Monitor.Leave(ctx, false);
        if (target != null) owner.AddLog("Target " + target.Target.TargetName);
        return Ready();
        // Later than this call, so that the script takes it up in a turn of its own and always knows its block
        async Task<int> Ready() { await Task.Delay(1); return s.Id; }
    }

    Scope Add(Scope outer, IDeepSkyObjectContainer? target, ISequenceCondition[] conditions, bool cleanup) {
        var block = new Block { Name = "JavaScript", Status = SequenceEntityStatus.RUNNING };
        var s = new Scope { Id = Interlocked.Increment(ref lastId), Parent = outer, Container = block, Target = target, Cleanup = cleanup, Cts = CancellationTokenSource.CreateLinkedTokenSource(cleanup ? force : outer.Token) };
        block.Interrupted = () => End(s, "The instruction set was ended early");
        if (target != null) { target.Status = SequenceEntityStatus.RUNNING; target.AttachNewParent(outer.Container); }
        block.AttachNewParent(target ?? outer.Container);
        lock (outer.Open) outer.Open.Add(s);
        scopes[s.Id] = s;
        foreach (var c in conditions) { s.Conditions.Add(c); block.Add(c); catalog.KeepCoordinates(c); }
        foreach (var c in conditions) { c.Initialize(); c.SequenceBlockInitialize(); }
        return s;
    }

    /// <summary>Before each pass of a loop: finishes the last one and asks the conditions.</summary>
    bool Again(int ctx) {
        var s = At(ctx);
        if (Refusal(s) is { } no) { if (HasEnded(s) && (Cleaning(s) || !token.IsCancellationRequested)) return false; throw no; }
        var all = s.Conditions.Cast<ISequenceEntity>().Concat(s.Triggers).ToList();
        if (s.Passes++ > 0) foreach (var e in all) e.SequenceBlockFinished();
        if (!Allows(s, null)) return false;
        foreach (var e in all) e.SequenceBlockStarted();
        return true;
    }
    /// <summary>A condition that cannot tell is an error in the script. NINA would end the loop as if it had been met.</summary>
    static bool Allows(Scope s, ISequenceItem? next) {
        var go = true;
        foreach (var c in s.Conditions) {
            if (c.RunCheck(s.Previous!, next!)) continue;
            if (c.Status == SequenceEntityStatus.FAILED) throw Failed(c);
            c.Status = SequenceEntityStatus.FINISHED; go = false;
        }
        return go;
    }
    static SequenceEntityFailedException Failed(ISequenceCondition c) => new($"{c.GetType().Name} failed: {((c as IValidatable)?.Issues is { Count: > 0 } i ? string.Join(", ", i) : "see the NINA log")}");

    /// <summary>nina.when: asks a condition once, here and now.</summary>
    bool When(int ctx, string name, string json) {
        var s = At(ctx); CheckAlive(s);
        var c = catalog.Condition(name, json);
        if (c is LoopCondition or TimeSpanCondition) throw new ArgumentException($"{c.GetType().Name} counts while a loop runs, so it only works in nina.loopWhile(nina.conditions.{c.GetType().Name}(...), ...)");
        // In a set of its own, which is not running: some conditions end the set they are in as soon as they fail
        var probe = new Block(); probe.AttachNewParent(s.Container);
        c.AttachNewParent(probe); catalog.KeepCoordinates(c);
        try { var yes = c.RunCheck(null!, null!); if (c.Status == SequenceEntityStatus.FAILED) throw Failed(c); return yes; }
        finally { c.SequenceBlockTeardown(); c.AttachNewParent(null); probe.AttachNewParent(null); }
    }

    int EnsureOpen(int ctx) { CheckAlive(At(ctx)); return ctx; }
    int AtEnd(int ctx, double minutes) { var s = At(EnsureOpen(ctx)); if (!(minutes > 0)) throw new ArgumentException("nina.atEnd: minutes must be more than 0"); s.AtEnd.Add(minutes); if (prompt != null && s == top) owner.AddLog("This runs when the session is reset"); return s.AtEnd.Count - 1; }

    /// <summary>Whether a block may swallow this error: it is only the news that a condition ended the block.</summary>
    bool Swallow(int ctx, string message) => scopes.TryGetValue(ctx, out var s) && s.Ended && !(token.IsCancellationRequested && !Cleaning(s)) && message.Contains(BlockEnded);

    Task Close(int ctx) => scopes.TryGetValue(ctx, out var s) ? Close(s) : Task.CompletedTask;
    Task Close(Scope s) { lock (s) return s.Closing ??= Task.Run(() => DoClose(s)); }

    async Task DoClose(Scope s) {
        Exception? failure = null;
        List<Scope> left; lock (s.Open) left = s.Open.ToList();
        var early = !Refused(s); // a script that was stopped or ended may leave things open
        if (early && (left.Count > 0 || s.Step is { IsCompleted: false })) failure = new SequenceEntityFailedException("A block ended while something in it was still running. An await is missing.");
        foreach (var o in left) { o.Cts.Cancel(); try { await Close(o); } catch (Exception e) { failure ??= e; } }
        if (s.Step is { IsCompleted: false } step) { s.Cts.Cancel(); try { await step; } catch { } }
        for (var n = s.AtEnd.Count - 1; n >= 0; n--)
            try { await CleanUp(s, n); }
            catch (Exception e) { owner.AddLog("Cleanup failed: " + e.Message.Split('\n')[0]); NINA.Core.Utility.Logger.Error(e); failure ??= e is IScriptEngineException x ? new SequenceEntityFailedException(Readable(Stack(x) ?? x.ErrorDetails ?? e.Message)) : e; }
        ScriptContainer.OnUi(() => { foreach (var t in s.Triggers.ToList()) Drop(s, t); });
        foreach (var c in s.Conditions) { c.SequenceBlockTeardown(); ((Block)s.Container).Remove(c); }
        if (s.Parent is { } p) {
            s.Container.Status = SequenceEntityStatus.FINISHED; if (s.Target != null) s.Target.Status = SequenceEntityStatus.FINISHED;
            p.Previous = (ISequenceItem?)s.Target ?? s.Container; lock (p.Open) p.Open.Remove(s);
            scopes.TryRemove(s.Id, out _); owner.Monitor.Leave(s.Id, true);
        }
        s.Cts.Dispose(); ShowTriggers();
        if (failure != null) throw failure;
    }

    bool Refused(Scope s) => HasEnded(s) || s.Token.IsCancellationRequested;

    /// <summary>One function given to nina.atEnd. Stop does not end it, but starts its time limit. A second Stop does end it.</summary>
    async Task CleanUp(Scope s, int n) {
        if (force.IsCancellationRequested) { owner.AddLog("Cleanup skipped"); return; }
        var c = Add(s, null, None, true);
        Interlocked.Increment(ref cleaning); owner.AddLog("Cleaning up");
        using var limit = token.Register(() => { try { c.Cts.CancelAfter(TimeSpan.FromMinutes(s.AtEnd[n])); } catch (ObjectDisposedException) { } });
        try {
            var work = Task.Run(async () => { if (hooks.InvokeMethod("runAtEnd", s.Id, n, c.Id) is Task t) await t; });
            if (!await Leaves(work, c.Token)) throw new TimeoutException("it did not end by itself");
            await work;
        } catch when (c.Token.IsCancellationRequested) { owner.AddLog(force.IsCancellationRequested ? "Cleanup stopped" : $"Cleanup ended after its limit of {s.AtEnd[n]:0.##} minutes"); }
        finally { limit.Dispose(); try { await Close(c); } finally { Interlocked.Decrement(ref cleaning); } }
    }

    // --- Instructions

    Task<string> Start(int ctx, string name, string json, string trace, string functions) =>
        Start(ctx, name, _ => catalog.Item(name, json, Functions(functions, name, false)), ScriptMonitor.Describe(name[(name.IndexOf(':') + 1)..], json), trace);
    Task<string> Template(int ctx, string name, string trace) => Start(ctx, "Template", s => catalog.Template(name, s.Container), "Template  " + name, trace);

    Task<string> Start(int ctx, string name, Func<Scope, ISequenceItem> make, string text, string trace) {
        var s = At(ctx);
        if (Refusal(s) is { } no) return Refuse<string>(no);
        if (Locked is { } why) throw new InvalidOperationException(why);
        bool busy; lock (s.Open) busy = s.Step is { IsCompleted: false } || s.Open.Count > 0;
        if (busy) throw new InvalidOperationException($"{name} was started while another instruction was running. Put await before each instruction, or use nina.parallel to run several at once.");
        begun++; var t = Step(s, make(s), text, trace); s.Step = t; return t;
    }

    Dictionary<string, FunctionItem>? Functions(string json, string who, bool trigger) => json == "{}" ? null : JObject.Parse(json).Properties().ToDictionary(p => p.Name, p => {
        var n = (int)p.Value; return new FunctionItem((item, stop) => Call(n, item.Parent, trigger, who[(who.IndexOf(':') + 1)..], stop)) { Name = "JavaScript function" }; });

    /// <summary>NINA has come to a function of the script. It runs in a block of its own, while the script waits for an instruction.</summary>
    async Task Call(int n, ISequenceContainer? at, bool trigger, string who, CancellationToken stop) {
        Scope? outer = null;
        for (var c = at; c != null && outer == null; c = c.Parent) outer = scopes.Values.FirstOrDefault(s => ReferenceEquals(s.Container, c));
        outer ??= top; stop.ThrowIfCancellationRequested();
        if (Refusal(outer) is { } no) throw new OperationCanceledException(no.Message);
        var before = outer.Previous; var s = Add(outer, null, None, false); s.Quiet = trigger;
        using var link = stop.Register(() => { try { s.Cts.Cancel(); } catch (ObjectDisposedException) { } });
        var token = s.Token;
        try {
            var work = Task.Run(async () => { if (hooks.InvokeMethod("call", n, s.Id) is Task t) await t; });
            if (!await Leaves(work, token)) throw new TimeoutException("it did not end by itself");
            await work;
        }
        // Skipped or stopped, or an instruction in it ended this block only
        catch when (token.IsCancellationRequested) { stop.ThrowIfCancellationRequested(); if (!s.Ended) throw new OperationCanceledException(); }
        catch (Exception e) {
            var why = e is IScriptEngineException x ? Readable(Stack(x) ?? x.ErrorDetails ?? e.Message) : e.Message;
            NINA.Core.Utility.Logger.Error(e); owner.AddLog($"The function of {who} failed: {why}"); throw new SequenceEntityFailedException(why.Split('\n')[0]);
        }
        finally { try { await Close(s); } finally { outer.Previous = before; } }
    }
    static bool Quiet(Scope? s) { for (; s != null; s = s.Parent) if (s.Quiet) return true; return false; }

    async Task<string> Step(Scope s, ISequenceItem item, string text, string trace) {
        Interlocked.Increment(ref stepping);
        try { return await StepNow(s, item, text, trace); }
        catch (OperationCanceledException) when (HasEnded(s) && (Cleaning(s) || !token.IsCancellationRequested)) { throw new InvalidOperationException(BlockEnded); }
        finally { Interlocked.Decrement(ref stepping); }
    }

    async Task<string> StepNow(Scope s, ISequenceItem item, string text, string trace) {
        await Task.Delay(1); // leave the script's thread
        var m = owner.Monitor; var stop = s.Token; var free = Cleaning(s);
        var pausing = owner.Pausing; pausing.Live = catalog.Live;
        if (free) await pausing.EnterCleanup(Catalog.WithParts(item).Any(e => e is NINA.Sequencer.Interfaces.IExposureItem), stop); else await pausing.Enter(() => m.Next(s.Id, trace, true, text), stop);
        try { return await RunNow(s, item, text, trace, stop, free); } finally { await pausing.Leave(); }
    }

    async Task<string> RunNow(Scope s, ISequenceItem item, string text, string trace, CancellationToken stop, bool free) {
        CheckAlive(s); var m = owner.Monitor;
        m.Next(s.Id, trace, false, text);
        // Attached but not listed: the item sees its target and root, and nothing is saved into the sequence
        item.AttachNewParent(s.Container); catalog.KeepCoordinates(item);
        var quiet = free || Quiet(s);
        if (!quiet && Blocking(s, item) is { } full) { End(full, "Loop ended by its condition"); CheckAlive(s); }
        foreach (var e in Catalog.WithParts(item)) e.Initialize();
        item.SequenceBlockInitialize(); item.SequenceBlockStarted();
        Exception? failure = null;
        var root = ItemUtility.GetRootContainer(owner);
        Task OnFailure(object from, SequenceEntityFailureEventArgs e) { 
            if (ReferenceEquals(from, item)) failure = e.Exception;
            else if (from is ISequenceTrigger t) owner.AddLog($"{((t as FunctionTrigger)?.When ?? t).GetType().Name} failed: {e.Exception.Message.Split('\n')[0]}");
            else if (from is FunctionItem) { } // told already
            // One frame of many: NINA goes on with the next, so the script is not interrupted, but it should be known
            else if (from is ISequenceEntity part && Within(part, item)) owner.AddLog($"{part.GetType().Name} failed: {e.Exception.Message.Split('\n')[0]}");
            return Task.CompletedTask; }
        if (root != null) root.FailureEvent += OnFailure;
        try {
            if (!quiet) await Triggers(s.Container, () => ScriptContainer.TriggersBefore(s.Container, s.Previous, item, progress, stop), stop);
            await Catalog.Settle(item, why => progress.Report(new ApplicationStatus { Source = "JavaScript", Status = $"Waiting for {item.GetType().Name}: {why}" }), stop);
            stop.ThrowIfCancellationRequested();
            owner.Begin(item); var ends = m.StepBegins(trace, text, (item as NINA.Sequencer.SequenceItem.Imaging.TakeExposure)?.ExposureTime);
            try { await item.Run(progress, stop); } finally { owner.Finish(item); ends(item.Status.ToString()); }
            s.Previous = item;
            if (!quiet) await Triggers(s.Container, () => ScriptContainer.TriggersAfter(s.Container, item, progress, stop), stop);
            stop.ThrowIfCancellationRequested();
        } finally { if (root != null) root.FailureEvent -= OnFailure; item.SequenceBlockFinished(); item.SequenceBlockTeardown(); foreach (var e in Catalog.WithParts(item)) e.Teardown(); }
        // NINA records a failure and carries on. A script gets an exception instead.
        if (item.Status == SequenceEntityStatus.FAILED) {
            var issues = (item as IValidatable)?.Issues is { Count: > 0 } i ? string.Join(", ", i) : null;
            throw new SequenceEntityFailedException($"{item.GetType().Name} failed: {failure?.Message ?? issues ?? "see the NINA log"}");
        }
        return item.Status.ToString();
    }

    bool TestShot(NINA.WPF.Base.Model.ImageHistoryPoint p) { var all = owner.Pausing.TestShots; lock (all) return all.Contains(p); }

    static bool Within(ISequenceEntity part, ISequenceItem whole) { for (var c = part.Parent; c != null; c = c.Parent) if (ReferenceEquals(c, whole)) return true; return false; }

    async Task Triggers(ISequenceContainer from, Func<Task> run, CancellationToken stop) { await triggerTurn.WaitAsync(stop); try { using var watch = owner.WatchTriggers(from); await run(); } finally { triggerTurn.Release(); } }

    /// <summary>The outermost block whose conditions do not allow another instruction. The script's own stands for every set around it.</summary>
    Scope? Blocking(Scope s, ISequenceItem next) {
        Scope? full = null;
        for (var c = s; c != top; c = c.Parent!) if (!Allows(c, next)) full = c;
        return owner.CanContinue(s.Previous, next) ? full : top;
    }

    /// <summary>Null, or the error to throw in the script. Passing the error itself on keeps the place where it happened.</summary>
    object? Include(int ctx, string name, string trace) {
        CheckAlive(At(ctx));
        var from = owner.Monitor.FileOf(trace) ?? main;
        var path = Includes.Find(name, from, main) ?? throw new FileNotFoundException(Includes.Missing(name, from, main));
        if (!included.Add(path)) { Changed(path); return null; }
        var code = File.ReadAllText(path); var shown = owner.Monitor.Include(path, code);
        V8Script script;
        try { script = engine.Compile(new DocumentInfo(shown), code); }
        catch (ScriptEngineException ex) {
            if (prompt != null) included.Remove(path); // so that it can be tried again once it is corrected
            // A syntax error does not name its place in a way a script could pass on, so it goes into the message
            var at = System.Text.RegularExpressions.Regex.Match(ex.ErrorDetails ?? "", @":(\d+):(\d+)(?= ->|\s*$)", System.Text.RegularExpressions.RegexOptions.Multiline);
            var hint = ex.Message.Contains("await is only valid") ? ". An included file runs at once, so its await must be inside an async function" : "";
            throw new InvalidOperationException($"{ex.Message}{hint} ({shown}{(at.Success ? at.Value : ":1:1")})");
        }
        if (prompt != null) { versions[path] = code; prompt.InvokeMethod("included", code, shown); }
        using (script)
            try { engine.Execute(script); return null; }
            catch (ScriptEngineException ex) when (!ex.IsFatal && ex.ScriptExceptionAsObject is ScriptObject thrown) { return thrown; }
    }

    /// <summary>Triggers live as long as the block they were added in.</summary>
    ISequenceTrigger AddTrigger(int ctx, string name, string json, string functions) {
        var s = At(EnsureOpen(ctx));
        var t = catalog.Trigger(name, json, Functions(functions, name, true));
        void Join() { ((ITriggerable)s.Container).Add(t); catalog.KeepCoordinates(t); t.Initialize(); t.SequenceBlockInitialize(); t.SequenceBlockStarted(); }
        if (s == top) ScriptContainer.OnUi(Join); else Join();
        s.Triggers.Add(t); ShowTriggers(); return t;
    }
    void RemoveTrigger(object trigger) {
        foreach (var s in scopes.Values) if (trigger is ISequenceTrigger t && s.Triggers.Contains(t)) { ScriptContainer.OnUi(() => Drop(s, t)); ShowTriggers(); }
    }
    static void Drop(Scope s, ISequenceTrigger t) { t.SequenceBlockTeardown(); s.Triggers.Remove(t); ((ITriggerable)s.Container).Remove(t); }
    void ShowTriggers() => owner.ShowTriggers(scopes.Values.OrderBy(s => s.Id).Where(s => !Cleaning(s)).Select(s => s.Container));

    /// <summary>Something other than an instruction that a block waits for. It ends with the block.</summary>
    async Task<T> Wait<T>(int ctx, Func<CancellationToken, Task<T>> work) {
        var s = At(EnsureOpen(ctx)); await Task.Delay(1);
        try { return await work(s.Token); }
        catch (OperationCanceledException) when (HasEnded(s) && (Cleaning(s) || !token.IsCancellationRequested)) { throw new InvalidOperationException(BlockEnded); }
    }
    /// <summary>Paths start at the main script's folder. NINA's own program folder, where Windows would start, is no place for files.</summary>
    string Full(string path) {
        if (string.IsNullOrEmpty(path)) throw new ArgumentException("The path is empty");
        return Path.GetFullPath(path, main != "" && Path.GetDirectoryName(Path.GetFullPath(main)) is { } d ? d : Includes.Library);
    }
    /// <summary>import fs from "fs" gives the same as require("fs").</summary>
    static void AddModules(V8ScriptEngine e) {
        foreach (var (name, exports) in Access.Modules) foreach (var id in new[] { name, "node:" + name })
            e.DocumentSettings.AddSystemDocument(id, ModuleCategory.Standard, $"const all = require(\"{name}\"); export default all; export const {{ {string.Join(", ", exports)} }} = all;");
    }

    /// <summary>The only object the script can reach. The first number says which block a call comes from.</summary>
    public class HostApi {
        readonly ScriptRun run;
        internal HostApi(ScriptRun run) => this.run = run;
        public Task<string> Run(int ctx, string name, string json, string trace, string functions) => run.Start(ctx, name, json, trace, functions);
        public Task<string> Template(int ctx, string name, string trace) => run.Template(ctx, name, trace);
        public string Templates() => Newtonsoft.Json.JsonConvert.SerializeObject(run.Known.Templates());
        public string Targets() => Newtonsoft.Json.JsonConvert.SerializeObject(run.Known.Targets().Select(Plain));
        public string SavedTarget(string name) => Newtonsoft.Json.JsonConvert.SerializeObject(Plain(run.Known.Target1(name)));
        public async Task<string> Planetarium() => Newtonsoft.Json.JsonConvert.SerializeObject(Plain(await run.Known.Planetarium()));
        static object Plain(FramedTarget t) => new { name = t.Name, ra = t.Ra, dec = t.Dec, rotation = t.Rotation };
        public string LiveNames() => Live.Names();
        public string Read(string device, string name) => run.Known.Live.Read(device, name);
        public string SwitchValue(string name) => run.Known.Live.SwitchValue(name);
        public string Images() => run.Known.Live.Images(run.TestShot);
        public Task<string> LastImage(int ctx) => run.Wait(ctx, t => run.Known.Live.LastImage(t, run.TestShot));
        // fetch and fs. Access asks the options each time
        public void Allow(string what) { if (what == "network") Access.Network(); else Access.Files(); }
        public Task<Access.Answer> Fetch(int ctx, string url, string method, string headers, object? body, double ms) { var b = body is null or Undefined ? null : Access.Content(body, "utf8"); return run.Wait(ctx, t => Access.Fetch(url, method, headers, b, ms, t)); }
        public Access.Bytes Encode(string text, string encoding) => new(Access.Encode(text, encoding));
        public Access.Bytes Bytes(object array) => new(Access.Content(array, "utf8"));
        public string Full(string path) => run.Full(path);
        public Access.Bytes FileRead(string path) => Access.Read(run.Full(path));
        public Task<Access.Bytes> FileReadLater(string path) { var p = run.Full(path); return Later(() => Access.Read(p)); }
        public string FileWrite(string path, object data, string encoding, string flag) => Access.Write(run.Full(path), Access.Content(data, encoding), flag);
        public Task<string> FileWriteLater(string path, object data, string encoding, string flag) { var p = run.Full(path); var b = Access.Content(data, encoding); return Later(() => Access.Write(p, b, flag)); }
        public string FileDo(string what, string path, string to, bool deep) => Access.Do(what, run.Full(path), to == "" ? "" : run.Full(to), deep);
        public Task<string> FileDoLater(string what, string path, string to, bool deep) { var p = run.Full(path); var q = to == "" ? "" : run.Full(to); return Later(() => Access.Do(what, p, q, deep)); }
        // Later than this call, so that the script takes the answer up in a turn of its own
        static async Task<T> Later<T>(Func<T> f) { await Task.Delay(1); return f(); }
        public object AddTrigger(int ctx, string name, string json, string functions) => new TriggerHandle(run.AddTrigger(ctx, name, json, functions));
        public void RemoveTrigger(object trigger) { if (trigger is TriggerHandle h) run.RemoveTrigger(h.Trigger); }
        public bool When(int ctx, string name, string json) => run.When(ctx, name, json);
        public Task<int> Open(int ctx, string kind, string json) => run.Open(ctx, kind, json);
        public bool Again(int ctx) => run.Again(ctx);
        public bool Swallow(int ctx, string message) => run.Swallow(ctx, message);
        public Task Close(int ctx) => run.Close(ctx);
        public int AtEnd(int ctx, double minutes) => run.AtEnd(ctx, minutes);
        public object Include(int ctx, string name, string trace) => run.engine.Script.Array.of(run.Include(ctx, name, trace));
        public void Log(string text) => run.Say(text);
        public void Progress(double done, double total, string text) => run.Progress(done, total, text);
        public string List() => run.Names();
    }
    public sealed class TriggerHandle { internal readonly ISequenceTrigger Trigger; internal TriggerHandle(ISequenceTrigger t) => Trigger = t; }
    void Progress(double done, double total, string text) => owner.Monitor.Progress(done, total, text);
    void Say(string s) => owner.AddLog(s);
    string Names() => catalog.List();
}
