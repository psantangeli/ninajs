using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NINA.Core.Utility;

namespace NinaJs;

/// <summary>The text being edited. The editor page behind it only shows it.</summary>
public interface IScriptEditor {
    FrameworkElement View { get; }
    event Action<bool>? Dirty; event Action<string>? Draft; event Action? SavePressed; event Action? RunPressed;
    /// <summary>The names in the text's include calls, whenever they change.</summary>
    event Action<string[]>? Includes;
    Task Open();
    /// <summary>fresh starts a new undo history; unsaved marks the text as not yet in its file.</summary>
    void SetText(string text, bool fresh, bool unsaved);
    void SetTypes(string declarations);
    /// <summary>The files those names lead to, for completion; the names that lead nowhere, with what to say; and the names to offer.</summary>
    void SetIncludes(IEnumerable<(string Path, string Text)> files, IReadOnlyDictionary<string, string> missing, IEnumerable<string> available);
    void GoTo(int line);
    /// <summary>Updates the target that the cursor is in, or adds imagingTarget (imagingTargets for a mosaic) at the cursor.</summary>
    void Insert(Framed framed);
    /// <summary>What Insert did, for the user.</summary>
    event Action<string>? Inserted;
    Task<(string Text, long Version)> Current();
    void Saved(long version);
    /// <summary>Lets the browser behind the editor sleep while it is hidden.</summary>
    void Rest(bool on);
}

/// <summary>Monaco, the editor inside VS Code, in the WebView2 browser component that NINA already ships.</summary>
public sealed class MonacoEditor : IScriptEditor {
    const string Host = "editor.ninajs.example"; // never leaves the machine: mapped to this plugin's folder
    readonly WebView2 web = new() { DefaultBackgroundColor = System.Drawing.Color.FromArgb(30, 42, 48) };
    readonly TaskCompletionSource ready = new();
    Task? opening;

    public FrameworkElement View => web;
    public event Action<bool>? Dirty; public event Action<string>? Draft; public event Action? SavePressed; public event Action? RunPressed; public event Action<string[]>? Includes; public event Action<string>? Inserted;

    public static string DataFolder => Path.Combine(NINA.Core.Utility.CoreUtil.APPLICATIONTEMPPATH, "NinaJs");

    public Task Open() => opening ??= Start();
    async Task Start() {
        var page = Path.Combine(Path.GetDirectoryName(typeof(MonacoEditor).Assembly.Location)!, "editor");
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(DataFolder, "WebView2"));
        await web.EnsureCoreWebView2Async(env);
        var core = web.CoreWebView2;
        core.Settings.AreDevToolsEnabled = core.Settings.IsStatusBarEnabled = core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.SetVirtualHostNameToFolderMapping(Host, page, CoreWebView2HostResourceAccessKind.Deny);
        core.NavigationStarting += (_, e) => e.Cancel = !e.Uri.StartsWith($"https://{Host}/");
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.WebMessageReceived += (_, e) => Received(JObject.Parse(e.WebMessageAsJson));
        core.ProcessFailed += (_, e) => Logger.Error($"JavaScript editor: browser process failed, {e.ProcessFailedKind}");
        core.Navigate($"https://{Host}/index.html");
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(60));
        Theme();
    }

    void Received(JObject m) {
        switch ((string?)m["type"]) {
            case "ready": ready.TrySetResult(); break;
            case "dirty": Dirty?.Invoke((bool)m["dirty"]!); break;
            case "draft": Draft?.Invoke((string)m["text"]!); break;
            case "save": SavePressed?.Invoke(); break;
            case "includes": Includes?.Invoke(m["names"]!.ToObject<string[]>()!); break;
            case "inserted": Inserted?.Invoke((string)m["text"]!); break;
            case "run": RunPressed?.Invoke(); break;
        }
    }

    void Send(object m) => web.CoreWebView2.PostWebMessageAsJson(JsonConvert.SerializeObject(m));
    public void SetText(string text, bool fresh, bool unsaved) { if (unsaved) Send(new { type = "dirtyText", text }); else Send(new { type = "text", text, fresh }); }
    public void SetTypes(string text) => Send(new { type = "types", text });
    public void SetIncludes(IEnumerable<(string Path, string Text)> files, IReadOnlyDictionary<string, string> missing, IEnumerable<string> available) => Send(new { type = "includes", files = files.Select(f => new { path = f.Path, text = f.Text }), missing, available });
    public void Insert(Framed f) { web.Focus(); Send(new { type = "insert", name = f.Name, mosaic = f.Mosaic, targets = f.Targets.Select(t => new { name = t.Name, ra = t.Ra, dec = t.Dec, rotation = t.Rotation }) }); }
    public void GoTo(int line) => Send(new { type = "line", line });
    public void Saved(long version) => Send(new { type = "saved", version });
    public async Task<(string, long)> Current() { var r = JObject.Parse(await web.CoreWebView2.ExecuteScriptAsync("window.current()")); return ((string)r["text"]!, (long)r["version"]!); }
    public async void Rest(bool on) {
        if (web.CoreWebView2 is not { } core) return;
        try {
            if (on) { core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; await Task.Delay(500); if (!web.IsVisible) await core.TrySuspendAsync(); }
            else { core.Resume(); core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; Theme(); await web.Dispatcher.InvokeAsync(web.Focus, System.Windows.Threading.DispatcherPriority.Input); Send(new { type = "focus" }); }
        } catch (Exception e) { Logger.Debug("JavaScript editor: " + e.Message); }
    }

    void Theme() {
        Color C(string key, Color otherwise) => Application.Current?.TryFindResource(key) is SolidColorBrush b ? b.Color : otherwise;
        static string Hex(Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";
        var back = C("BackgroundBrush", Color.FromRgb(30, 42, 48)); var dark = back.R * .3 + back.G * .59 + back.B * .11 < 128;
        Send(new { type = "theme", dark, back = Hex(back), fore = Hex(C("PrimaryBrush", dark ? Colors.White : Colors.Black)), line = Hex(C("BorderBrush", Colors.Gray)) });
    }
}
