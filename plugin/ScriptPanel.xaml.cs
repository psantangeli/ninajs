using System.Collections.Specialized;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace NinaJs;

public partial class ScriptPanel : UserControl {
    ScriptPanelVM? vm; ScriptMonitor? shown; Journal? log;
    public ScriptPanel() {
        InitializeComponent();
        Input.PreviewKeyDown += Keys; Input.TextChanged += (_, _) => { Empty.Visibility = Input.Text == "" ? Visibility.Visible : Visibility.Collapsed; if (Choices.IsOpen) _ = Offer(false); };
        Options.PreviewMouseLeftButtonUp += (_, e) => { if ((e.OriginalSource as FrameworkElement)?.DataContext is string s) { Options.SelectedItem = s; Accept(); e.Handled = true; } };
        DataContextChanged += (_, _) => Attach();
        // NINA rebuilds panels when they are moved, so nothing may stay attached to an unloaded one
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => { if (vm != null) vm.PropertyChanged -= VmChanged; vm = null; Follow(null); EditorPlace.Child = null; };
    }
    void Attach() {
        if (vm != null) vm.PropertyChanged -= VmChanged;
        vm = DataContext as ScriptPanelVM;
        if (vm != null) vm.PropertyChanged += VmChanged;
        Follow(vm?.Code); PlaceEditor();
    }
    // One editor outlives any view of the panel, and can only be in one of them
    void PlaceEditor() {
        var e = vm?.EditorView; if (EditorPlace.Child == e) return;
        if (e?.Parent is Decorator old) old.Child = null;
        EditorPlace.Child = e;
    }
    void VmChanged(object? s, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(ScriptPanelVM.Code)) Follow(vm!.Code); if (e.PropertyName == nameof(ScriptPanelVM.EditorView)) PlaceEditor(); }
    void Follow(ScriptMonitor? m) {
        if (log != vm?.Journal) { if (log != null) log.Lines.CollectionChanged -= Grew; log = vm?.Journal; if (log != null) { log.Lines.CollectionChanged += Grew; ToEnd(); } }
        if (shown == m) return;
        if (shown != null) shown.LineReached -= ToLine;
        shown = m;
        if (m != null) { m.LineReached += ToLine; if (m.Lines.Count > 0) Dispatcher.BeginInvoke(() => { if (shown == m && m.Lines.Count > 0) ToLine(m.LastLine, true); }); }
    }
    // Leaves the view alone while the mouse is over it, so earlier parts can be read during a run
    void ToLine(int n, bool always) {
        if (Code.IsMouseOver && !always || shown == null || n > shown.Lines.Count) return;
        Code.ScrollIntoView(shown.Lines[Math.Min(n + 3, shown.Lines.Count - 1)]); Code.ScrollIntoView(shown.Lines[Math.Max(n - 4, 0)]); Code.ScrollIntoView(shown.Lines[n - 1]);
    }
    void Grew(object? s, NotifyCollectionChangedEventArgs e) {
        if (e.Action != NotifyCollectionChangedAction.Add || History.IsMouseOver && (e.NewItems?[0] as ScriptEvent)?.Kind != EventKind.Command) return;
        ToEnd();
    }
    void ToEnd() => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => { if (log?.Lines.Count > 0) History.ScrollIntoView(log.Lines[^1]); });
    void CopyLine(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.DataContext is ScriptEvent x) try { Clipboard.SetText(x.Text); } catch (System.Runtime.InteropServices.ExternalException) { } }

    // --- The prompt

    async void Keys(object sender, KeyEventArgs e) {
        if (vm?.Prompt is not { } p) return;
        var plain = Keyboard.Modifiers == ModifierKeys.None; var open = Choices.IsOpen && Options.Items.Count > 0;
        switch (e.Key) {
            case Key.Tab when plain: e.Handled = true; if (open) Accept(); else await Offer(true); break;
            case Key.Enter when plain && open: e.Handled = true; Accept(); break;
            case Key.Enter when plain: e.Handled = true; await Enter(p); break;
            case Key.Escape: e.Handled = true; if (Choices.IsOpen) Choices.IsOpen = false; else Input.Clear(); break;
            case Key.L when Keyboard.Modifiers == ModifierKeys.Control: e.Handled = true; p.ClearCommand.Execute(null); break;
            case Key.Up or Key.Down when plain && open:
                e.Handled = true; Options.SelectedIndex = (Options.SelectedIndex + (e.Key == Key.Up ? -1 : 1) + Options.Items.Count) % Options.Items.Count; Options.ScrollIntoView(Options.SelectedItem); break;
            // Within a command of several lines they move the cursor first
            case Key.Up when plain && !Input.Text[..Input.CaretIndex].Contains('\n'): e.Handled = true; Put(p.Older(Input.Text)); break;
            case Key.Down when plain && !Input.Text[Input.CaretIndex..].Contains('\n'): e.Handled = true; Put(p.Newer()); break;
        }
    }
    void Put(string? text) { if (text == null) return; Input.Text = text.ReplaceLineEndings("\r\n"); Input.CaretIndex = Input.Text.Length; }
    bool entering;
    async Task Enter(Prompt p) {
        if (entering) return; entering = true;
        try {
            var text = Input.Text;
            switch (await p.Submit(text.ReplaceLineEndings("\n"))) {
                case Taken.Yes: if (Input.Text == text) Input.Clear(); break;
                case Taken.More: if (Input.Text == text) { var at = Input.CaretIndex; Input.SelectedText = "\r\n"; Input.CaretIndex = at + 2; } break;
            }
        } finally { entering = false; }
    }

    int offered; // where the word to complete starts
    async Task Offer(bool pressed) {
        if (vm?.Prompt is not { } p) return;
        var text = Input.Text; var at = Input.CaretIndex; var (from, options) = await p.Complete(text[..at]);
        if (Input.Text != text || Input.CaretIndex != at) return;
        offered = from; Options.ItemsSource = options; if (options.Length > 0) Options.SelectedIndex = 0;
        if (options.Length == 1 && pressed) { Accept(); return; }
        Choices.PlacementRectangle = Input.GetRectFromCharacterIndex(from) is { IsEmpty: false } r ? r : new Rect(0, 0, 1, 1);
        Choices.IsOpen = options.Length > 0;
    }
    void Accept() {
        Choices.IsOpen = false; if (Options.SelectedItem is not string s || offered > Input.CaretIndex) return;
        Input.Select(offered, Input.CaretIndex - offered); Input.SelectedText = s; Input.CaretIndex = offered + s.Length; Input.Focus();
    }
}

/// <summary>Colors one line of JavaScript. Mid tones, so they read on NINA's light and dark themes.</summary>
public static class Highlight {
    public static readonly DependencyProperty CodeProperty = DependencyProperty.RegisterAttached("Code", typeof(string), typeof(Highlight), new PropertyMetadata(null, Changed));
    public static string GetCode(DependencyObject o) => (string)o.GetValue(CodeProperty);
    public static void SetCode(DependencyObject o, string v) => o.SetValue(CodeProperty, v);
    static readonly Regex Token = new("""(?<c>//.*$|/\*.*?(\*/|$))|(?<s>"(\\.|[^"\\])*"|'(\\.|[^'\\])*'|`(\\.|[^`\\])*(`|$))|(?<k>\b(await|async|const|let|var|function|return|if|else|for|while|do|of|in|try|catch|finally|throw|new|break|continue|switch|case|default|true|false|null|undefined|import|export|class)\b)|(?<n>\bnina(\.\w+)*)|(?<d>\b\d[\d.]*\b)""", RegexOptions.Compiled);
    static Brush B(string c) { var b = (Brush)new BrushConverter().ConvertFrom(c)!; b.Freeze(); return b; }
    static readonly Dictionary<string, Brush> Colors = new() { ["c"] = B("#7A8F7A"), ["s"] = B("#C27D4E"), ["k"] = B("#5B8FD6"), ["n"] = B("#2FA08C"), ["d"] = B("#A878C8") };
    static void Changed(DependencyObject o, DependencyPropertyChangedEventArgs e) {
        if (o is not TextBlock t) return;
        t.Inlines.Clear(); var s = (string?)e.NewValue ?? ""; var at = 0;
        foreach (Match m in Token.Matches(s)) {
            if (m.Index > at) t.Inlines.Add(new Run(s[at..m.Index]));
            t.Inlines.Add(new Run(m.Value) { Foreground = Colors[Colors.Keys.First(k => m.Groups[k].Success)] }); at = m.Index + m.Length;
        }
        t.Inlines.Add(new Run(s[at..]));
    }
}
