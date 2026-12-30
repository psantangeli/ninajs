using System.IO;
using Microsoft.ClearScript;
using Microsoft.ClearScript.JavaScript;
using Microsoft.ClearScript.V8;
using Newtonsoft.Json.Linq;
using NINA.Core.Model;

namespace NinaJs;

/// <summary>
/// The session behind the panel's prompt: one engine and one outermost block that live on from command to command,
/// so variables, functions, included files and triggers stay until the session is reset.
/// </summary>
public partial class ScriptRun {
    ScriptObject? prompt;
    readonly Dictionary<string, string> versions = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Why instructions cannot run now, or null. Everything that needs no equipment still works.</summary>
    internal string? Locked;

    internal static ScriptRun Session(ScriptContainer owner, Catalog catalog) {
        var r = new ScriptRun(owner, catalog, new Progress<ApplicationStatus>(), CancellationToken.None, CancellationToken.None) { idle = true };
        r.top = new Scope { Id = 0, Container = owner, Cts = new CancellationTokenSource() }; r.scopes[0] = r.top;
        var e = r.engine = new V8ScriptEngine(V8ScriptEngineFlags.EnableTaskPromiseConversion);
        r.hooks = (ScriptObject)((ScriptObject)e.Evaluate("prelude.js", Text("prelude.js"))).InvokeAsFunction(new HostApi(r));
        var acorn = e.Evaluate("prompt-internal.js", "(() => { const exports = {}, module = { exports };" + Text("acorn.js") + "\nreturn module; })()");
        r.prompt = (ScriptObject)((ScriptObject)e.Evaluate("prompt-internal.js", Text("prompt.js"))).InvokeAsFunction(acorn, e.Script.nina);
        return r;
    }

    /// <summary>What was typed, as code to run. More means that it goes on in another line.</summary>
    internal sealed record Typed(string? Error, bool More, string Code, string Names, bool Tell, int Lines);
    internal Typed Read(string text) {
        var o = JObject.Parse((string)prompt!.InvokeMethod("read", text));
        return new((string?)o["error"], (bool?)o["more"] ?? false, (string?)o["code"] ?? "", o["names"]?.ToString() ?? "[]", (bool?)o["tell"] ?? false, text.TrimEnd().Count(c => c == '\n') + 1);
    }

    /// <summary>What could follow the text before the cursor, and where it starts.</summary>
    internal (int From, string[] Options) Complete(string before, string? script) {
        var o = JObject.Parse((string)prompt!.InvokeMethod("complete", before)); var from = (int)o["from"]!;
        if ((string?)o["files"] is { } typed) return (from, Includes.Available(script).Concat(File.Exists(script) ? [Path.GetFileName(script)!] : []).Where(f => f.StartsWith(typed, StringComparison.OrdinalIgnoreCase)).ToArray());
        if ((string?)o["switches"] is { } part) return (from, catalog.SwitchNames().Where(n => n.StartsWith(part, StringComparison.OrdinalIgnoreCase)).ToArray());
        if ((string?)o["values"] is { } value) return (from, catalog.Live.SwitchNames().Where(n => n.StartsWith(value, StringComparison.OrdinalIgnoreCase)).ToArray());
        return (from, o["options"]!.Select(x => (string)x!).ToArray());
    }

    internal bool HasCleanup => top.AtEnd.Count > 0;

    void Begin(IProgress<ApplicationStatus> p, CancellationToken t, CancellationToken f) {
        (progress, token, force) = (p, t, f);
        top.Cts.Dispose(); top.Cts = CancellationTokenSource.CreateLinkedTokenSource(t); top.Ended = false; abandoned = false; idle = false;
        ShowTriggers();
    }

    /// <summary>The result as text, empty when there is nothing to say, and whether the session can go on. Throws what the command threw.</summary>
    internal async Task<(string Shown, bool Usable)> Command(Typed typed, string? script, IProgress<ApplicationStatus> p, CancellationToken t, CancellationToken f) {
        main = script ?? ""; Begin(p, t, f); var before = begun;
        try {
            var work = Task.Run(async () => {
                hooks.InvokeMethod("outside"); prompt!.InvokeMethod("begin", typed.Names);
                object? value = null; var done = false;
                try { value = engine.Evaluate(new DocumentInfo("prompt") { Flags = DocumentFlags.None }, typed.Code); if (value is Task<object> later) value = await later; done = true; }
                finally { await Quiet(!done); }
                // Every instruction answers FINISHED, which the log already shows
                return begun != before && value is "FINISHED" ? "" : (string)prompt.InvokeMethod("show", value, typed.Tell);
            });
            if (!await Leaves(work, t)) {
                // An endless loop ends without harm. Something that still waits does not, and could go on later.
                var over = work.IsCompleted && top.Step is not { IsCompleted: false } && top.Open.Count == 0; if (over) abandoned = false;
                return ("", over);
            }
            try { return (await work, true); }
            catch when (t.IsCancellationRequested) { return ("", true); }
            catch when (top.Ended) { owner.AddLog("A condition ended this command"); return ("", true); }
            catch (Exception ex) when (ex is IScriptEngineException s) { NINA.Core.Utility.Logger.Error(ex); throw new InvalidOperationException(Tidy(Thrown(s) ?? s.ErrorDetails ?? ex.Message, typed.Lines)); }
        } finally { idle = true; }
    }

    /// <summary>What was started without await still belongs to the command that started it.</summary>
    async Task Quiet(bool failed) {
        while (true) {
            if (top.Step is { IsCompleted: false } step) try { await step; } catch when (failed) { }
            else if (top.Open.Count > 0) await Task.Delay(20);
            else return;
        }
    }

    static string? Thrown(IScriptEngineException e) { try { return e.ScriptExceptionAsObject is ScriptObject o ? o["stack"] is string { Length: > 0 } t ? t : null : null; } catch { return null; } }
    static readonly System.Text.RegularExpressions.Regex Place = new(@"^\s*at (async )?(?:(?<who>.+) \()?prompt(?: \[\d+\])?:(?<line>\d+):\d+\)?$");
    /// <summary>The places in files, and of the command itself only lines when it has several. Columns in it are not those that were typed.</summary>
    static string Tidy(string s, int lines) => string.Join("\n", Readable(s).Split('\n').Where(l => !l.Contains("prompt-internal.js")).Select(l => {
        var m = Place.Match(l.TrimEnd()); if (!m.Success) return l.TrimEnd();
        if (int.Parse(m.Groups["line"].Value) > lines) return null; // what was put around the command
        var who = m.Groups["who"].Value; var named = who != "" && !who.Contains("<anonymous>") && !who.Contains("eval");
        return named ? $"    at {who} (prompt{(lines > 1 ? ", line " + m.Groups["line"].Value : "")})" : lines > 1 ? $"    at line {m.Groups["line"].Value}" : null;
    }).OfType<string>().Where(l => l != "").Distinct());

    void Changed(string path) {
        if (!versions.TryGetValue(path, out var before)) return;
        if (File.ReadAllText(path) != before) owner.AddLog($"{Path.GetFileName(path)} has changed since it was included. Reset starts a new session, which can include it again.");
        else owner.AddLog($"{Path.GetFileName(path)} is already included");
    }

    /// <summary>Ends the session: the functions given to nina.atEnd run, and its triggers go.</summary>
    internal async Task Shut(IProgress<ApplicationStatus> p, CancellationToken t, CancellationToken f) {
        Begin(p, t, f);
        foreach (var s in scopes.Values.OrderByDescending(s => s.Id)) try { await Close(s); } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); }
        abandoned = true; engine.Dispose();
    }
}
