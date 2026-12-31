using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NINA.Core.Model;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.Mediator;
using NinaJs;

/// <summary>Drives the real panel view with buttons' commands, checks it, and saves pictures of it.</summary>
static class PanelTest {
    public static void Run(string dir, IProfileService profile, Catalog catalog) {
        var t = new Thread(() => {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            void Brush(string k, string c) => app.Resources[k] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
            Brush("PrimaryBrush", "#DDE6E6"); Brush("BorderBrush", "#40565E"); Brush("SecondaryBackgroundBrush", "#26373F"); Brush("BackgroundBrush", "#1D2C33"); Brush("ButtonBackgroundBrush", "#2C6E63"); Brush("ButtonForegroundBrush", "#FFFFFF"); Brush("ButtonBackgroundSelectedBrush", "#3C8E83");
            try { app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/NINA.WPF.Base;component/Resources/Styles/Button.xaml") }); } catch (Exception e) { Console.WriteLine("styles: " + e.Message); }
            app.Dispatcher.InvokeAsync(async () => { try { if (Environment.GetEnvironmentVariable("ONLY") != "prompt") await Go(dir, profile, catalog); await Prompted(dir, profile, catalog); } catch (Exception e) { Console.WriteLine("FAIL " + e); } app.Shutdown(); });
            app.Run();
        });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Environment.Exit(0);
    }
    /// <summary>The parts of NINA's Markdown style that this description meets (it is in NINA.exe, not in its packages).</summary>
    static Style MarkdownLook() => (Style)System.Windows.Markup.XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="FlowDocument">
          <Setter Property="ColumnWidth" Value="999999" /><Setter Property="TextAlignment" Value="Left" /><Setter Property="PagePadding" Value="0" /><Setter Property="Foreground" Value="{DynamicResource PrimaryBrush}" /><Setter Property="FontSize" Value="12" />
          <Style.Resources>
            <Style xmlns:a="http://icsharpcode.net/sharpdevelop/avalonedit" TargetType="a:TextEditor"><Setter Property="Background" Value="{DynamicResource SecondaryBackgroundBrush}" /><Setter Property="Foreground" Value="{DynamicResource ButtonForegroundBrush}" /><Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}" /><Setter Property="BorderThickness" Value="0,2,0,2" /><Setter Property="HorizontalScrollBarVisibility" Value="Auto" /><Setter Property="VerticalScrollBarVisibility" Value="Auto" /><Setter Property="Padding" Value="5,0,5,0" /></Style>
            <Style TargetType="Paragraph"><Style.Triggers>
              <Trigger Property="Tag" Value="Heading2"><Setter Property="FontSize" Value="16" /><Setter Property="Foreground" Value="{DynamicResource PrimaryBrush}" /><Setter Property="FontWeight" Value="Light" /></Trigger>
              <Trigger Property="Tag" Value="CodeBlock"><Setter Property="Background" Value="{DynamicResource SecondaryBackgroundBrush}" /><Setter Property="Foreground" Value="{DynamicResource ButtonForegroundBrush}" /><Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}" /><Setter Property="BorderThickness" Value="0,2,0,2" /><Setter Property="Margin" Value="5,0,5,0" /></Trigger>
            </Style.Triggers></Style>
            <Style TargetType="List"><Setter Property="Margin" Value="0,0,0,0" /></Style>
          </Style.Resources>
        </Style>
        """);
    static async Task Go(string dir, IProfileService profile, Catalog catalog) {
        object? block = null; var busy = false;
        var camera = Fake.Make<ICameraMediator>((m, a) => { if (m == "RegisterCaptureBlock") block = a![0]; if (m == "ReleaseCaptureBlock" && Equals(block, a![0])) block = null; return m == "IsFreeToCapture" ? !busy && (block == null || block == a![0]) : null; });
        var vm = new ScriptPanelVM(profile, camera, Fake.Make<IApplicationStatusMediator>((_, _) => null), Fake.Make<ISequenceMediator>((m, _) => m == "IsAdvancedSequenceRunning" ? false : null), Fake.Make<NINA.WPF.Base.Interfaces.ViewModel.IFramingAssistantVM>((_, _) => null)) { CatalogSource = () => catalog };
        var view = new ScriptPanel { DataContext = vm };
        var w = new Window { Content = view, Width = 520, Height = 640, Background = (Brush)Application.Current.Resources["BackgroundBrush"], WindowStyle = WindowStyle.None }; w.Show();
        var n = 0;
        async Task Shot(string name) { await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); var b = new RenderTargetBitmap((int)w.Width, (int)w.Height, 96, 96, PixelFormats.Pbgra32); b.Render(w); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(Path.Combine(dir, $"{++n}-{name}.png")); e.Save(f); }
        void Is(string what, bool ok) => Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
        async Task<bool> Still(Func<bool> c, int ms = 700) { for (var i = 0; i < ms / 20; i++) { if (!c()) return false; await Task.Delay(20); } return true; }
        async Task<bool> Until(Func<bool> c, int ms = 15000) { for (var i = 0; i < ms / 20; i++) { if (c()) return true; await Task.Delay(20); } return false; }
        // The options, as NINA shows them on its Plugins page
        var page = new Templates()[typeof(NinaJsPlugin).Assembly.GetCustomAttribute<AssemblyTitleAttribute>()!.Title + "_Options"] as DataTemplate; var chosen = new Dictionary<string, object>();
        var opts = new Options(Fake.Make<IPluginOptionsAccessor>((m, a) => { if (m.StartsWith("Get")) return chosen.GetValueOrDefault((string)a![0]!, a[1]!); chosen[(string)a![0]!] = a[1]!; return null; }));
        // With NINA's own look, which has templates that leave things out
        void B(string k, string c) => Application.Current.Resources[k] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); B("TertiaryBackgroundBrush", "#26373F"); B("ButtonForegroundDisabledBrush", "#888888");
        var look = new List<ResourceDictionary>();
        foreach (var one in new[] { "CheckBox", "TextBox", "TextBlock" }) try { var d = new ResourceDictionary { Source = new Uri($"pack://application:,,,/NINA.WPF.Base;component/Resources/Styles/{one}.xaml") }; Application.Current.Resources.MergedDictionaries.Add(d); look.Add(d); } catch (Exception e) { Is($"NINA's {one} style   {e.InnerException?.Message ?? e.Message}", false); }
        w.Content = new System.Windows.Controls.ContentControl { ContentTemplate = page, Content = new { Options = opts }, Margin = new Thickness(12) }; System.Windows.Documents.TextElement.SetForeground(w, (Brush)Application.Current.Resources["PrimaryBrush"]); w.Width = 700; await Shot("options");
        static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject { for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is T t) yield return t; foreach (var x in All<T>(c)) yield return x; } }
        var ticks = All<System.Windows.Controls.CheckBox>(w).ToList(); var line = All<System.Windows.Controls.TextBox>(w).Single(); Is("options page", page != null && ticks.Count == 2 && ticks.All(t => t.IsChecked == false) && line.Text == Includes.Default);
        var words = All<System.Windows.Controls.TextBlock>(w).ToList(); Rect Place(FrameworkElement e) => e.TransformToAncestor(w).TransformBounds(new Rect(e.RenderSize));
        bool Beside(string label, FrameworkElement e) => words.SingleOrDefault(x => x.Text.StartsWith(label)) is { IsVisible: true } l && Place(l).Right < Place(e).Left && Math.Abs(Place(l).Top + Place(l).Bottom - Place(e).Top - Place(e).Bottom) < 6;
        Is("each option has its label beside it, in one column", Beside("Network", ticks[0]) && Beside("File access (", ticks[1]) && Beside("Script folders", line) && Math.Abs(Place(ticks[0]).Left - Place(line).Left) < 3 && ticks[0].ActualWidth == 65);
        ticks[0].IsChecked = true; ticks[1].IsChecked = true; line.Text = dir + ";" + @"Q:\gone"; line.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)!.UpdateSource(); await Shot("options-set");
        Is("the page changes the options", Options.NetworkAllowed && Options.FilesAllowed && Includes.Libraries.Count == 2 && opts.Note.Contains("Q:\\gone does not exist")); opts.AllowFiles = opts.AllowNetwork = false; opts.DefaultCommand.Execute(null); Is("and Default brings the folder back", line.Text == Includes.Default); foreach (var d in look) Application.Current.Resources.MergedDictionaries.Remove(d);         // The whole page in NINA's order: name, short description, options, long description
        var about = new[] { "GroupBox", "CheckBox", "TextBox", "TextBlock" }.Select(x => new ResourceDictionary { Source = new Uri($"pack://application:,,,/NINA.WPF.Base;component/Resources/Styles/{x}.xaml") }).ToList(); about.ForEach(Application.Current.Resources.MergedDictionaries.Add);
        var plugin = (NinaJsPlugin)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(NinaJsPlugin)); var text = new MdXaml.MarkdownScrollViewer { Markdown = plugin.Descriptions.LongDescription, VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Disabled, MarkdownStyle = MarkdownLook() };
        var whole = new System.Windows.Controls.StackPanel { Margin = new Thickness(12) }; foreach (var piece in new UIElement[] { new System.Windows.Controls.TextBlock { FontSize = 30, Text = plugin.Name }, new System.Windows.Controls.TextBlock { FontSize = 16, Text = plugin.Author }, new System.Windows.Controls.TextBlock { FontSize = 16, FontStyle = FontStyles.Italic, TextWrapping = TextWrapping.Wrap, Text = plugin.Descriptions.ShortDescription, Margin = new Thickness(0, 10, 0, 10) },
            new System.Windows.Controls.GroupBox { Header = "Options", Content = new System.Windows.Controls.ContentControl { ContentTemplate = page, Content = new { Options = opts } } }, new System.Windows.Controls.GroupBox { Header = "Description", Content = text } }) whole.Children.Add(piece);
        w.Content = whole; w.Width = 900; w.Height = 1150; await Shot("plugin-page"); string Said() => new System.Windows.Documents.TextRange(text.Document.ContentStart, text.Document.ContentEnd).Text;
        Is("the plugin's page has its name and descriptions", plugin.Name == "JavaScript" && plugin.Descriptions.ShortDescription.StartsWith("Control NINA") && Said().Contains("Getting started") && Said().Contains("Good to know") && !Said().Contains("**") && !Said().Contains("##") && Said().Contains("reference (PDF)"));
        about.ForEach(d => Application.Current.Resources.MergedDictionaries.Remove(d)); w.Content = view; w.Width = 520; w.Height = 640;
        await Shot("empty"); Is("nothing to run yet", !vm.CanRun && vm.CanLoad);

        var file = Path.Combine(dir, "ha-night.js"); File.WriteAllText(file, File.ReadAllText(Path.Combine(dir, "panel-test.js")));
        await vm.Load(file); Is("loaded", vm.Monitor.State == ScriptState.Ready && vm.CanRun && vm.CanStep && !vm.CanStop);
        await Shot("ready");
        vm.StepCommand.Execute(null); Is("step from idle pauses at the first instruction", await Until(() => vm.Monitor.State == ScriptState.Paused)); Is("the camera is free while paused", await Until(() => block == null && vm.Monitor.Detail.Contains("camera is free")));
        var first = vm.Monitor.Lines.Single(l => l.Mark == LineMark.Waiting).Number; await Shot("paused");
        vm.StepCommand.Execute(null); Is("step runs exactly one", await Until(() => vm.Monitor.State == ScriptState.Paused && vm.Monitor.Events.Count(e => e.Kind == EventKind.Step && !e.Active) == 1));
        vm.RunCommand.Execute(null); Is("resume", await Until(() => vm.Monitor.State == ScriptState.Running && vm.CanSkip)); await Shot("running");
        await Until(() => vm.Monitor.Events.Count(e => e.Kind == EventKind.Step) >= 5); Is("the camera is locked while it runs", block == vm); vm.PauseCommand.Execute(null); Is("pause waits for the instruction", vm.Monitor.State == ScriptState.Pausing && block == vm && await Until(() => vm.Monitor.State == ScriptState.Paused)); await Shot("paused-again");
        await Task.Delay(1500); Is("stays paused", vm.Monitor.State == ScriptState.Paused); vm.RunCommand.Execute(null);
        Is("finishes", await Until(() => vm.Monitor.State == ScriptState.Finished && vm.CanRun)); Is("camera is free", block == null); await Shot("finished");

        // The camera during a pause
        var live = catalog.Live; var shots = live.History()!.ImageHistory; shots.Clear(); var wasMount = live.Devices["mount"]; var wasWheel = live.Devices["filterWheel"];
        void Fill(NINA.WPF.Base.Model.ImageHistoryPoint h, string type, double hfr) => h.PopulateProperties(new NINA.WPF.Base.Interfaces.Mediator.ImageSavedEventArgs { StarDetectionAnalysis = Fake.Make<NINA.Image.Interfaces.IStarDetectionAnalysis>((m, _) => m == "get_HFR" ? hfr : m == "get_DetectedStars" ? 9 : null), Filter = "L", Duration = 1, PathToImage = new Uri(@"C:\img\" + type + hfr + ".fits"), MetaData = new NINA.Image.ImageData.ImageMetaData() });
        void Shot2(string type, double hfr) { var h = new NINA.WPF.Base.Model.ImageHistoryPoint(shots.Count + 1, type); Fill(h, type, hfr); shots.Add(h); }
        NINA.Equipment.Equipment.MyTelescope.TelescopeInfo Mount(double dec, bool on) => new() { Connected = true, TrackingEnabled = on, Coordinates = new NINA.Astrometry.Coordinates(NINA.Astrometry.Angle.ByHours(5.5), NINA.Astrometry.Angle.ByDegree(dec), NINA.Astrometry.Epoch.J2000) };
        NINA.Equipment.Equipment.DeviceInfo Wheel(string n) => new NINA.Equipment.Equipment.MyFilterWheel.FilterWheelInfo { Connected = true, SelectedFilter = new NINA.Core.Model.Equipment.FilterInfo(n, 0, (short)(n == "L" ? 0 : 1)) };
        string Told() => string.Join("\n", vm.Monitor.Events.Select(e => e.Text)); int Done() => vm.Monitor.Events.Count(e => e.Kind == EventKind.Step && !e.Active);
        async Task Begin(string js) { await Until(() => vm.CanRun && !vm.Status.IsActive); File.WriteAllText(file, js); await vm.Load(file); vm.RunCommand.Execute(null); await Until(() => vm.CanSkip); }
        var inPlace = "Ha"; var moves = new List<string>(); TaskCompletionSource? turning = null; Exception? stuck = null;
        live.ChangeFilter = async (f, _) => { moves.Add(f.Name); if (turning != null) await turning.Task; if (stuck != null) throw stuck; inPlace = f.Name; return f; };
        live.Devices["mount"] = () => Mount(10, true); live.Devices["filterWheel"] = () => Wheel(inPlace); shots.Clear(); Shot2("LIGHT", 2.5);
        const string Four = "for (let i = 0; i < 4; i++) await nina.TakeExposure({ ExposureTime: 1 });\n";
        await Begin("await nina.TakeExposure({ ExposureTime: 1 });\nawait nina.WaitForTimeSpan({ Time: 2 });\nnina.log('last', (await nina.lastImage()).HFR, nina.images().some(i => i.HFR === 9));\n"); vm.PauseCommand.Execute(null); Is("a pause frees the camera", await Until(() => vm.Monitor.State == ScriptState.Paused && block == null)); await Shot("pause-camera"); var n0 = Done();
        block = "snapshot"; vm.RunCommand.Execute(null); Is("Resume waits for a snapshot and says so", await Until(() => vm.Monitor.Detail.StartsWith("Waiting for the camera")) && Equals(block, "snapshot")); await Task.Delay(900); Is("and starts nothing", Done() == n0 && !vm.CanSkip && vm.CanPause); await Shot("pause-waiting");
        vm.PauseCommand.Execute(null); Is("it can be paused again meanwhile", await Until(() => vm.Monitor.State == ScriptState.Paused)); vm.RunCommand.Execute(null); await Until(() => vm.Monitor.Detail.StartsWith("Waiting for the camera"));
        Fill(shots[^1], "LIGHT", 3.5); Shot2("SNAPSHOT", 9); live.Devices["mount"] = () => Mount(12.5, false); inPlace = "L"; turning = new(); block = null; Is("Resume puts the filter back before anything runs", await Until(() => vm.Monitor.Detail == "Putting the filter back to Ha.") && await Still(() => Done() == n0 && !vm.CanSkip) && block == vm); turning.SetResult(); turning = null; Is("then it goes on with the camera", await Until(() => vm.CanSkip && block == vm)); Is("it says what has changed", Told().Contains("Changed during the pause: mount moved by 2.5°, tracking off. The script goes on from there.") && Told().Contains("The filter is back to Ha.") && inPlace == "Ha" && moves.Count == 1); await Shot("pause-changed");
        Is("the script does not see the test shots", await Until(() => vm.Monitor.State == ScriptState.Finished) && Told().Contains("last 3.5 false") && block == null);
        await Begin(Four); vm.PauseCommand.Execute(null); await Until(() => block == null); vm.RunCommand.Execute(null); Is("nothing is said when nothing has changed", await Until(() => vm.Monitor.State == ScriptState.Finished) && !Told().Contains("Changed during")); Is("and all frames are taken", Done() == 4);
        await Begin(Four); vm.PauseCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Paused && block == null); var n1 = Done(); vm.StepCommand.Execute(null); Is("a step takes the camera and frees it again", await Until(() => block == vm) && await Until(() => block == null && vm.Monitor.State == ScriptState.Paused) && Done() == n1 + 1); block = "snapshot"; vm.StepCommand.Execute(null); await Until(() => vm.Monitor.Detail.StartsWith("Waiting")); block = null; Is("also after waiting for it", await Until(() => Done() == n1 + 2 && block == null && vm.Monitor.State == ScriptState.Paused));
        block = "snapshot"; vm.StopCommand.Execute(null); Is("Stop leaves a snapshot alone", await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun) && Equals(block, "snapshot")); block = null;
        await Begin("nina.atEnd(async () => { await nina.Where({ Tag: 'warm' }); await nina.TakeExposure({ ExposureTime: 1 }); });\n" + Four); vm.PauseCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Paused && block == null); block = "snapshot"; var n2 = Done(); vm.StopCommand.Execute(null);
        Is("cleanup runs at once, but its exposure waits for the camera", await Until(() => Done() == n2 + 1) && await Still(() => Done() == n2 + 1 && vm.Monitor.State == ScriptState.Stopping)); block = null; Is("and gets it", await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun) && Done() == n2 + 2 && block == null);
        await Begin("await nina.parallel(\n  async () => { for (let i = 0; i < 3; i++) await nina.TakeExposure({ ExposureTime: 1 }); },\n  async () => { await nina.WaitForTimeSpan({ Time: 2 }); await nina.Where({ Tag: 'p' }); },\n);\n"); await Until(() => vm.Monitor.Events.Count(e => e.Kind == EventKind.Step && e.Active) == 2); vm.PauseCommand.Execute(null);
        Is("in parallel the camera stays until every branch has stopped", await Until(() => Done() == 1) && await Still(() => block == vm, 300) && await Until(() => block == null) && Done() == 2); vm.RunCommand.Execute(null); Is("and both go on", await Until(() => vm.Monitor.State == ScriptState.Finished) && Done() == 5 && block == null);
        // The filter
        async Task Held() { vm.PauseCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Paused && block == null); }
        moves.Clear(); await Begin(Four); await Held(); inPlace = "L"; stuck = new Exception("The wheel is stuck."); var n3 = Done(); vm.RunCommand.Execute(null);
        Is("if the filter cannot be put back, the script pauses again", await Until(() => vm.Monitor.Detail.StartsWith("Paused again. The filter could not be put back to Ha")) && vm.Monitor.State == ScriptState.Paused && block == null && await Still(() => Done() == n3) && Told().Contains("could not be put back to Ha: The wheel is stuck.") && !Told().Contains("goes on from there") && vm.CanRun); await Shot("pause-filter-stuck");
        vm.RunCommand.Execute(null); Is("and the next Resume goes on with it", await Until(() => vm.Monitor.State == ScriptState.Finished) && Done() == 4 && inPlace == "L" && moves.Count == 1); stuck = null; inPlace = "Ha"; moves.Clear();
        await Begin(Four); await Held(); inPlace = "L"; var n4 = Done(); vm.StepCommand.Execute(null); Is("a step puts it back too", await Until(() => Done() == n4 + 1 && vm.Monitor.State == ScriptState.Paused && block == null) && inPlace == "Ha" && moves.Count == 1); vm.StopCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun); moves.Clear();
        await Begin("nina.atEnd(async () => { await nina.Where({ Tag: 'warm' }); await nina.TakeExposure({ ExposureTime: 1 }); });\n" + Four); await Held(); inPlace = "L"; turning = new(); var n5 = Done(); vm.StopCommand.Execute(null);
        Is("after Stop only a cleanup exposure needs the filter", await Until(() => moves.Count == 1) && await Still(() => Done() == n5 + 1)); turning.SetResult(); turning = null; Is("and waits for it", await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun) && Done() == n5 + 2 && inPlace == "Ha"); moves.Clear();
        await Begin(Four); await Held(); inPlace = "L"; turning = new(); vm.RunCommand.Execute(null); await Until(() => moves.Count == 1); vm.StopCommand.Execute(null); Is("Stop is taken while the filter moves", await Until(() => vm.Monitor.State == ScriptState.Stopping)); turning.SetResult(); turning = null; Is("and ends it", await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun) && block == null); inPlace = "Ha"; moves.Clear();
        await Begin("await nina.parallel(\n  async () => { for (let i = 0; i < 3; i++) await nina.TakeExposure({ ExposureTime: 1 }); },\n  async () => { for (let i = 0; i < 3; i++) await nina.TakeExposure({ ExposureTime: 1 }); },\n);\n"); await Held(); inPlace = "L"; turning = new(); var n6 = Done(); vm.RunCommand.Execute(null); await Until(() => moves.Count == 1);
        Is("in parallel no branch starts before the filter is back", await Still(() => Done() == n6 && !vm.CanSkip)); turning.SetResult(); turning = null; Is("and it moves once", await Until(() => vm.Monitor.State == ScriptState.Finished) && Done() == 6 && moves.Count == 1);
        live.Devices["mount"] = wasMount; live.Devices["filterWheel"] = wasWheel; shots.Clear();

        File.WriteAllText(file, "const x = 1;\nawait nina.Nope();\n"); File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
        Is("reloads after an edit", await Until(() => vm.Monitor.Lines.Count == 3 && vm.CanRun));
        vm.RunCommand.Execute(null); Is("error is marked on its line", await Until(() => vm.Monitor.State == ScriptState.Failed && vm.CanRun) && vm.Monitor.Lines[1].Mark == LineMark.Error); await Shot("failed");
        File.WriteAllText(file, "let a = 1;\nlet a = 2;\n"); await vm.Load(file); Is("syntax error found on load", vm.Monitor.State == ScriptState.Failed && !vm.CanRun && vm.Monitor.Lines[1].Mark == LineMark.Error); await Shot("syntax");
        File.WriteAllText(file, "while (true) await nina.TakeExposure({ ExposureTime: 1 });"); await vm.Load(file); vm.RunCommand.Execute(null); await Until(() => vm.Monitor.Events.Count > 2); vm.StopCommand.Execute(null);
        Is("stop", await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun) && block == null); await Shot("stopped");
        File.WriteAllText(file, "nina.atEnd(async () => {\n  nina.log(\"Warming up\");\n  await nina.WaitForTimeSpan({ Time: 60 });\n});\nawait nina.target(\"M31\", { ra: \"00:42:44\", dec: \"+41:16:09\" }, async () => {\n  nina.triggers.DitherAfterExposures({ AfterExposures: 9 });\n  await nina.parallel(\n    async () => { for (let i = 0; i < 99; i++) await nina.TakeExposure({ ExposureTime: 1 }); },\n    async () => { await nina.WaitForTimeSpan({ Time: 90 }); },\n  );\n});\n"); await vm.Load(file);
        vm.RunCommand.Execute(null); await Until(() => vm.Monitor.Lines.Count > 7 && vm.Monitor.Lines[7].Runs >= 2);
        Is("both branches are marked", vm.Monitor.Lines[7].Mark == LineMark.Current && vm.Monitor.Lines[8].Mark == LineMark.Current && vm.Monitor.Lines[4].Mark == LineMark.Caller && vm.Monitor.Headline.Contains("   |   ")); Is("a block's trigger is listed", vm.Monitor.Triggers.Count == 1); await Shot("parallel");
        vm.StopCommand.Execute(null); Is("stop shows the cleanup", await Until(() => vm.Monitor.State == ScriptState.Stopping && vm.Monitor.Headline.Contains("WaitForTimeSpan  Time 60")) && vm.StopText == "Stop now" && !vm.CanStop && vm.Monitor.Triggers.Count == 0);
        vm.StopCommand.Execute(null); await Task.Delay(500); Is("a double click does not skip it", vm.Monitor.State == ScriptState.Stopping); await Task.Delay(2000); await Shot("cleanup");
        Is("then Stop now is offered", vm.CanStop); vm.StopCommand.Execute(null); Is("and ends it", await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun, 1500) && block == null);
        var other = Path.Combine(dir, "other.js"); File.WriteAllText(other, "await nina.NeighborNote({ Text: 'x', Seconds: 1 });");
        var root = new NINA.Sequencer.Container.SequenceRootContainer(); root.Add(new ScriptContainer(profile) { ScriptFile = other, CatalogSource = () => catalog });
        var running = Task.Run(() => root.Run(new Progress<ApplicationStatus>(), default)); Is("follows a script in NINA's sequence", await Until(() => vm.Monitor.State == ScriptState.Running && vm.Monitor.FileName == "other.js" && vm.CanStop && !vm.CanLoad && vm.Hint.StartsWith("Running inside")));
        await running; await Task.Delay(2500); Is("keeps it on screen afterwards", vm.Monitor.State == ScriptState.Finished && vm.Monitor.FileName == "other.js" && vm.CanRun);
        // Included files
        var lib = Includes.Library = Path.Combine(dir, "library"); Directory.CreateDirectory(lib); var night = Path.Combine(dir, "night.js");
        File.WriteAllText(Path.Combine(lib, "shoot.js"), "// Shared by every script\nconst seconds = 1;\n\nasync function shoot(times) {\n  for (let i = 0; i < times; i++)\n    await nina.TakeExposure({ ExposureTime: seconds });\n}\n");
        File.WriteAllText(night, "include('shoot');\nnina.log('go');\nawait shoot(2);\nawait nina.NeighborNote({ Text: 'x', Seconds: 1 });\n");
        await vm.Load(night); vm.StepCommand.Execute(null); Is("paused in an included file shows that file", await Until(() => vm.Monitor.State == ScriptState.Paused) && vm.Monitor.Included == "shoot.js" && vm.Monitor.Lines[5].Mark == LineMark.Waiting && vm.Monitor.Headline.Contains("shoot.js, line 6")); await Shot("include-paused");
        Is("says which file and who called it", vm.Monitor.HasFiles && vm.Monitor.Viewed == "shoot.js" && vm.Monitor.From == "called from night.js, line 3" && vm.Monitor.BackText.EndsWith("Back to night.js") && !vm.Monitor.IsAhead);
        vm.RunCommand.Execute(null); Is("running follows the script into the included file", await Until(() => vm.Monitor.State == ScriptState.Running && vm.Monitor.Included == "shoot.js" && vm.Monitor.Lines[5].Mark == LineMark.Current && vm.Monitor.MainLines[2].Mark == LineMark.Current)); await Shot("include-running");
        vm.BackCommand.Execute(null); Is("Back shows the main script and offers the way forward", vm.Monitor.Included == "" && vm.Monitor.Lines[2].Mark == LineMark.Current && vm.Monitor.IsAhead && vm.Monitor.AheadText.StartsWith("Go to shoot.js, line 6")); await Shot("include-back");
        var runs = vm.Monitor.MainLines[2].Runs; await Until(() => vm.Monitor.MainLines[2].Runs > runs); await Task.Delay(100); Is("and stays there", vm.Monitor.Included == "");
        Is("comes home when it finishes", await Until(() => vm.Monitor.State == ScriptState.Finished && vm.CanRun) && vm.Monitor.Included == "" && !vm.Monitor.IsAhead && vm.Monitor.Lines[2].Runs == 2 && vm.Monitor.Events.Count(e => e.LineText == "3") == 2 && vm.Monitor.MainLines.All(l => l.Mark == LineMark.None));
        // Stop in an included file, with a cleanup in the main script
        File.WriteAllText(night, "include('shoot');\nnina.atEnd(async () => {\n  await nina.WaitForTimeSpan({ Time: 3 });\n});\nawait shoot(99);\n"); await vm.Load(night); vm.RunCommand.Execute(null); await Until(() => vm.Monitor.Included == "shoot.js" && vm.Monitor.Lines[5].Runs > 0); vm.StopCommand.Execute(null);
        Is("Stop keeps the file open during the cleanup", await Until(() => vm.Monitor.State == ScriptState.Stopping && vm.Monitor.Headline.StartsWith("WaitForTimeSpan")) && vm.Monitor.Included == "shoot.js" && vm.Monitor.Lines[5].Mark == LineMark.Stopped && vm.Monitor.MainLines[2].Mark == LineMark.Current); await Shot("include-stopping");
        Is("and afterwards", await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun) && vm.Monitor.Included == "shoot.js" && vm.Monitor.Lines[5].Mark == LineMark.Stopped && vm.Monitor.MainLines[4].Mark == LineMark.Stopped && vm.Monitor.MainLines[2].Mark == LineMark.None); await Shot("include-stopped");
        vm.BackCommand.Execute(null); Is("with Back and forward still there", vm.Monitor.Included == "" && vm.Monitor.IsAhead); vm.AheadCommand.Execute(null); Is("that work", vm.Monitor.Included == "shoot.js" && !vm.Monitor.IsAhead);
        vm.RunCommand.Execute(null); Is("Start runs the main script again", await Until(() => vm.Monitor.State == ScriptState.Running && vm.Monitor.FileName == "night.js" && vm.Monitor.Included == "shoot.js")); vm.StopCommand.Execute(null); await Task.Delay(1700); vm.StopCommand.Execute(null); await Until(() => vm.CanRun);
        // An error, with a cleanup that takes a while
        File.WriteAllText(night, "include('shoot');\nnina.log('go');\nawait shoot();\n"); File.SetLastWriteTimeUtc(night, DateTime.UtcNow.AddSeconds(9));
        File.WriteAllText(Path.Combine(lib, "shoot.js"), "nina.atEnd(async () => { await nina.WaitForTimeSpan({ Time: 3 }); });\nasync function shoot() {\n  null.foo;\n}\n"); await vm.Load(night); vm.RunCommand.Execute(null);
        Is("an error is shown before the cleanup ends", await Until(() => vm.Monitor.Headline.StartsWith("Cleaning up: WaitForTimeSpan")) && vm.Monitor.Badge == "Failed" && vm.Monitor.IsActive && vm.Monitor.Included == "shoot.js" && vm.Monitor.Lines[2].Mark == LineMark.Error && vm.Monitor.Events.Count(e => e.Kind == EventKind.Error) == 1); await Shot("include-failing");
        vm.BackCommand.Execute(null); Is("the end does not take the view away again", await Until(() => vm.Monitor.State == ScriptState.Failed && vm.CanRun) && vm.Monitor.Included == "" && vm.Monitor.Lines[2].Mark == LineMark.Error && vm.Monitor.Events.Count(e => e.Kind == EventKind.Error) == 1 && vm.Monitor.Detail.Contains("null"));
        // Side by side in two files
        File.WriteAllText(Path.Combine(lib, "shoot.js"), "async function shoot() {\n  for (let i = 0; i < 400; i++) await nina.TakeExposure({ ExposureTime: 1 });\n}\n"); File.WriteAllText(night, "include('shoot');\nawait nina.parallel(shoot, async () => {\n  for (let i = 0; i < 40; i++) await nina.WaitForTimeSpan({ Time: 1 });\n});\n"); await vm.Load(night);
        vm.RunCommand.Execute(null); var seen = new List<string>(); vm.Monitor.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ScriptMonitor.Lines)) seen.Add(vm.Monitor.Viewed); };
        Is("follows one of two parallel branches", await Until(() => vm.Monitor.Events.Count(e => e.Kind == EventKind.Step) > 12) && string.Join(",", seen) is "night.js,shoot.js" or "shoot.js" or "night.js"); vm.StopCommand.Execute(null); await Until(() => vm.CanRun);
        File.WriteAllText(night, "include('shoot');\nnina.log('go');\nawait shoot(2);\n"); await vm.Load(night);
        File.WriteAllText(Path.Combine(lib, "shoot.js"), "async function shoot() {\n  await nina.TakeExposure({});\n  null.foo;\n}\n"); vm.RunCommand.Execute(null);
        Is("an error in an included file shows there", await Until(() => vm.Monitor.State == ScriptState.Failed && vm.CanRun) && vm.Monitor.Included == "shoot.js" && vm.Monitor.Lines[2].Mark == LineMark.Error && vm.Monitor.MainLines[2].Mark == LineMark.Error); await Shot("include-failed");
        // Edit mode, with a stand-in for the browser
        var ed = new FakeEditor(); var asks = new Queue<bool?>(); string? saveTo = null; var draft = Path.Combine(dir, "data", "draft.json");
        var framed = new List<NINA.Astrometry.FramingRectangle>(); var tiles = (1, 1); var framedName = "M31";
        var framing = Fake.Make<NINA.WPF.Base.Interfaces.ViewModel.IFramingAssistantVM>((m, _) => m switch { "get_RectangleCalculated" => framed.Count > 0, "get_CameraRectangles" => new NINA.Core.Utility.AsyncObservableCollection<NINA.Astrometry.FramingRectangle>(framed), "get_HorizontalPanels" => tiles.Item1, "get_VerticalPanels" => tiles.Item2, "get_DSO" => new NINA.Astrometry.DeepSkyObject(framedName, new NINA.Astrometry.Coordinates(1, 2, NINA.Astrometry.Epoch.J2000, NINA.Astrometry.Coordinates.RAType.Hours), null), _ => null });
        void Frame(int id, double ra, double dec, double angle) => framed.Add(new(0, 0, 0, 10, 10) { Id = id, Coordinates = new(ra, dec, NINA.Astrometry.Epoch.J2000, NINA.Astrometry.Coordinates.RAType.Hours), DSOPositionAngle = angle });
        ScriptPanelVM Panel() => new(profile, camera, Fake.Make<IApplicationStatusMediator>((_, _) => null), Fake.Make<ISequenceMediator>((m, _) => m == "IsAdvancedSequenceRunning" ? false : null), framing) { CatalogSource = () => catalog, MakeEditor = () => ed, Ask = _ => asks.Dequeue(), AskWhereToSave = () => saveTo, DraftFile = draft };
        vm = Panel(); view.DataContext = vm; await Shot("nothing-loaded"); await vm.ShowEditor();
        vm.FramingCommand.Execute(null); Is("says when nothing is framed", ed.Framed == null && vm.Hint.StartsWith("Nothing is framed"));
        Frame(0, 23.99999999, -0.99999999, 359.999); vm.FramingCommand.Execute(null); Is("copies one framed target, rounded safely", ed.Framed is { Mosaic: false, Name: "M31", Targets: [{ Name: "M31", Ra: "00:00:00.00", Dec: "-01:00:00.0", Rotation: 0 }] }); Is("and says so", vm.Hint == "inserted");
        framed.Clear(); tiles = (2, 1); framedName = "NGC 7000"; Frame(2, 20.98, 44.5, -10); Frame(1, 0.712222222, 41.2686, 30.126); vm.FramingCommand.Execute(null);
        Is("copies a mosaic in panel order", ed.Framed is { Mosaic: true, Targets: [{ Name: "NGC 7000 Panel 1", Ra: "00:42:44.00", Dec: "+41:16:07.0", Rotation: 30.13 }, { Name: "NGC 7000 Panel 2", Ra: "20:58:48.00", Dec: "+44:30:00.0", Rotation: 350 }] }); Console.WriteLine("   " + string.Join(" ", ed.Framed!.Targets.Select(t => t.ToString())));
        await Shot("edit-toolbar"); Is("Edit works with nothing loaded", vm.Editing && ed.Text.StartsWith("// Type nina.") && ed.Sets == 1 && !vm.Dirty && vm.CanSave);
        ed.Ask("shoot"); Is("an unsaved script can include from the library", await Until(() => ed.Files.Contains("shoot.js")));
        ed.Type("include('shoot');\nnina.log('blank');"); saveTo = Path.Combine(dir, "blank.js"); File.Delete(Path.Combine(lib, "shoot.js")); File.WriteAllText(Path.Combine(lib, "shoot.js"), "const x = 1;"); ed.Run(); Is("and is saved and run on Start", await Until(() => vm.Running && vm.Monitor.State == ScriptState.Finished && vm.CanRun) && vm.Monitor.Events.Any(e => e.Text == "blank") && File.Exists(saveTo));
        vm.NewCommand.Execute(null); Is("New works from Run", await Until(() => vm.Editing && ed.Text.StartsWith("// Type nina.")) && vm.Hint == "New script"); vm.RunModeCommand.Execute(null); await Until(() => vm.Running); saveTo = null;
        ed = new FakeEditor(); vm = Panel(); view.DataContext = vm; var mine = Path.Combine(dir, "mine.js"); File.WriteAllText(mine, "nina.log('one');");
        await vm.Load(mine); await vm.ShowEditor(); Is("editor opens with the script", vm.Editing && ed.Text == "nina.log('one');" && !vm.Dirty && ed.Types.Contains("TakeExposure") && File.Exists(Path.Combine(dir, "data", "nina.d.ts"))); await Shot("edit");
        ed.Ask("shoot", "nothere"); Is("the editor gets included files", await Until(() => ed.Files.Contains("shoot.js")) && ed.Missing.Keys.Single() == "nothere" && ed.Missing["nothere"].Contains(lib) && ed.Offered.Contains("shoot.js") && ed.Offered.Contains("night.js") && !ed.Offered.Contains("mine.js"));
        ed.Type("nina.log('two');"); Is("edits are noticed and kept safe", vm.Dirty && vm.Hint.Contains("not saved") && File.ReadAllText(draft).Contains("two") && File.ReadAllText(mine).Contains("one"));
        ed.Run(); Is("F5 saves, switches and runs", await Until(() => vm.Running && vm.Monitor.State == ScriptState.Finished && vm.CanRun) && File.ReadAllText(mine).Contains("two") && vm.Monitor.Events.Any(e => e.Text == "two") && !File.Exists(draft) && ed.Resting);
        await vm.ShowEditor(); Is("editing again keeps the text", vm.Editing && ed.Text.Contains("two") && ed.Sets == 1 && !ed.Resting);
        ed.Type("let a = 1;\nnull.foo;"); vm.RunModeCommand.Execute(null); Is("switching to Run saves", await Until(() => vm.Running && !vm.Dirty) && File.ReadAllText(mine).Contains("null.foo"));
        vm.RunCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Failed && vm.CanEdit); await vm.ShowEditor(); Is("a failure opens at its line", ed.Line == 2);
        ed.Type("let a = 1;\nlet a = 2;"); ed.Run(); Is("a syntax error is not started", await Until(() => vm.Running && vm.Monitor.State == ScriptState.Failed) && !vm.CanStop && !vm.CanRun);
        await vm.ShowEditor(); File.WriteAllText(mine, "nina.log('outside');"); File.SetLastWriteTimeUtc(mine, DateTime.UtcNow.AddSeconds(9)); Is("an outside change appears", await Until(() => ed.Text.Contains("outside")) && !vm.Dirty);
        ed.Type("nina.log('three');"); File.WriteAllText(mine, "nina.log('outside again');"); File.SetLastWriteTimeUtc(mine, DateTime.UtcNow.AddSeconds(20)); Is("unsaved edits are not replaced", await Until(() => vm.Hint.StartsWith("This file was also")) && ed.Text.Contains("three"));
        asks.Enqueue(null); ed.Save(); await Until(() => asks.Count == 0); await Task.Delay(100); Is("overwriting asks first", File.ReadAllText(mine).Contains("outside again") && vm.Dirty);
        asks.Enqueue(true); ed.Save(); Is("and then saves", await Until(() => !vm.Dirty) && File.ReadAllText(mine).Contains("three"));
        ed.Type("nina.log('four');"); asks.Enqueue(null); vm.NewCommand.Execute(null); await Task.Delay(100); Is("New can be cancelled", ed.Text.Contains("four"));
        asks.Enqueue(false); vm.NewCommand.Execute(null); Is("New starts empty", await Until(() => ed.Text.StartsWith("// Type nina.")) && !vm.Dirty && vm.Hint.StartsWith("New script") && File.ReadAllText(mine).Contains("three"));
        ed.Type("nina.log('new');"); ed.Run(); await Task.Delay(200); Is("a new script is not run without a place to save it", vm.Editing && vm.Dirty);
        saveTo = Path.Combine(dir, "new.js"); ed.Run(); Is("then it is saved and run", await Until(() => vm.Running && vm.Monitor.State == ScriptState.Finished) && File.Exists(saveTo));
        await Until(() => vm.CanEdit); await vm.ShowEditor(); ed.Type("nina.log('draft');");
        var follow = new NINA.Sequencer.Container.SequenceRootContainer(); follow.Add(new ScriptContainer(profile) { ScriptFile = other, CatalogSource = () => catalog });
        running = Task.Run(() => follow.Run(new Progress<ApplicationStatus>(), default)); Is("a script in NINA's sequence takes over the view", await Until(() => vm.Running && vm.Monitor.FileName == "other.js" && !vm.CanEdit)); await running; await Task.Delay(1500);
        await vm.ShowEditor(); Is("without losing unsaved edits", vm.Dirty && ed.Text.Contains("draft") && vm.Hint.Contains("new.js"));
        var before = vm; ed = new FakeEditor(); vm = Panel(); vm.RestoreDraft(); view.DataContext = vm; Is("unsaved edits survive a restart", vm.Hint.StartsWith("Unsaved edits")); await vm.ShowEditor(); Is("and come back as unsaved", ed.Text.Contains("draft") && vm.Dirty && ed.Unsaved); Is("and the note goes once they are shown", vm.Hint.Contains("new.js")); before.DraftFile = Path.Combine(dir, "x.json");
        // Edit opens the file that is showing
        vm.DraftFile = Path.Combine(dir, "z.json"); ed = new FakeEditor(); vm = Panel(); vm.DraftFile = Path.Combine(dir, "z.json"); view.DataContext = vm; var part = Path.Combine(lib, "shoot.js"); string Name(string p) => Path.GetFileName(p);
        File.WriteAllText(Path.Combine(lib, "tools.js"), "const gain = 1;"); File.WriteAllText(part, "async function shoot() {\n  await nina.TakeExposure({});\n  null.foo;\n}\n"); File.WriteAllText(night, "include('tools');\ninclude('shoot');\nawait shoot();\n");
        await vm.Load(night); vm.RunCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Failed && vm.CanRun); await vm.ShowEditor();
        Is("Edit opens the file with the error, at its line", vm.Editing && ed.Text.Contains("null.foo") && ed.Line == 3 && vm.IsInner && vm.InnerText.EndsWith("Back to night.js") && vm.Hint.Contains("shoot.js") && vm.Hint.Contains("Start runs night.js") && Name(vm.File) == "night.js"); await Shot("edit-included");
        ed.Ask(); Is("it knows what the main script includes, but not itself", await Until(() => ed.Files.Contains("tools.js")) && !ed.Files.Contains("shoot.js"));
        ed.Type("async function shoot() {\n  await nina.TakeExposure({});\n  nina.log('fixed');\n}\n"); Is("its edits are kept with the main script's name", File.ReadAllText(vm.DraftFile).Contains("night.js"));
        var ed2 = new FakeEditor(); var next = new ScriptPanelVM(profile, camera, Fake.Make<IApplicationStatusMediator>((_, _) => null), Fake.Make<ISequenceMediator>((m, _) => m == "IsAdvancedSequenceRunning" ? false : null), framing) { CatalogSource = () => catalog, MakeEditor = () => ed2, Ask = _ => asks.Dequeue(), DraftFile = vm.DraftFile };
        next.RestoreDraft(); await next.ShowEditor(); Is("and survive a restart as an included file", next.IsInner && next.Dirty && ed2.Text.Contains("fixed") && Name(next.File) == "night.js"); next.DraftFile = Path.Combine(dir, "w.json");
        ed.Run(); Is("Start saves it and runs the main script", await Until(() => vm.Running && vm.Monitor.State == ScriptState.Finished && vm.CanRun) && vm.Monitor.FileName == "night.js" && File.ReadAllText(part).Contains("fixed") && File.ReadAllText(night).Contains("include('shoot')") && vm.Monitor.Events.Any(e => e.Text == "fixed") && Name(vm.File) == "night.js");
        await vm.ShowEditor(); Is("after a good run Edit opens the main script", !vm.IsInner && ed.Text.Contains("include('shoot')"));
        File.WriteAllText(part, "async function shoot() {\n  for (;;) await nina.TakeExposure({});\n}\n"); ed.Run(); await Until(() => vm.Monitor.Events.Count > 2); vm.StopCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Stopped && vm.CanRun); await vm.ShowEditor(); Is("after Stop it opens where it stopped", vm.IsInner && ed.Text.Contains("for (;;)") && ed.Line == 2);
        File.WriteAllText(part, "// from VS Code\n"); File.SetLastWriteTimeUtc(part, DateTime.UtcNow.AddSeconds(30)); Is("changes by another program are picked up", await Until(() => ed.Text.StartsWith("// from VS Code")) && vm.IsInner && !vm.Dirty);
        File.WriteAllText(night, "include('shoot');\nnina.log('main changed');\n"); File.SetLastWriteTimeUtc(night, DateTime.UtcNow.AddSeconds(31)); await Until(() => vm.Monitor.MainLines.Count == 3); await Task.Delay(300); Is("a change to the main script does not take its place", vm.IsInner && ed.Text.StartsWith("// from VS Code") && vm.Monitor.MainLines.Count == 3);
        ed.Type("// mine\n"); File.WriteAllText(part, "// theirs\n"); File.SetLastWriteTimeUtc(part, DateTime.UtcNow.AddSeconds(60)); Is("unsaved edits are not replaced here either", await Until(() => vm.Hint.StartsWith("This file was also")) && ed.Text == "// mine\n"); asks.Enqueue(true); ed.Save(); Is("saving asks once", await Until(() => !vm.Dirty) && asks.Count == 0 && File.ReadAllText(part) == "// mine\n" && vm.IsInner);
        ed.Type("// mine 2\n"); vm.BackToMainCommand.Execute(null); Is("Back saves and opens the main script", await Until(() => !vm.IsInner && ed.Text.Contains("main changed")) && File.ReadAllText(part) == "// mine 2\n" && !vm.Dirty && Name(vm.File) == "night.js");
        ed.Type("nina.log('main again');"); ed.Save(); Is("which saves to its own file", await Until(() => !vm.Dirty) && File.ReadAllText(night) == "nina.log('main again');" && File.ReadAllText(part) == "// mine 2\n");
        vm.DraftFile = Path.Combine(dir, "v.json"); ed = new FakeEditor(); vm = Panel(); vm.RestoreDraft(); view.DataContext = vm; await vm.Load(Path.Combine(dir, "new.js")); await vm.ShowEditor();
        busy = true; await Task.Delay(1800); ed.Run(); await Task.Delay(800); Is("refuses while NINA is busy", !vm.Monitor.IsActive && vm.Hint.StartsWith("NINA is already"));
        busy = false; vm.DraftFile = draft; await vm.ShowEditor(); ed.Type("nina.log('kept');"); var kept = new FakeEditor(); var again = Panel(); again.MakeEditor = () => kept; again.RestoreDraft(); saveTo = Path.Combine(dir, "kept.js"); asks.Enqueue(true); await Task.Delay(1500); again.NewCommand.Execute(null); Is("kept edits can be saved without opening them", await Until(() => again.Editing) && File.ReadAllText(Path.Combine(dir, "new.js")).Contains("kept") && kept.Text.StartsWith("// Type nina.")); again.DraftFile = Path.Combine(dir, "y.json");
    }

    static async Task Prompted(string dir, IProfileService profile, Catalog catalog) {
        object? block = null; var busy = false; string note = "";
        var camera = Fake.Make<ICameraMediator>((m, a) => { if (m == "RegisterCaptureBlock") block = a![0]; if (m == "ReleaseCaptureBlock" && Equals(block, a![0])) block = null; return m == "IsFreeToCapture" ? !busy && (block == null || block == a![0]) : null; });
        var home = Path.Combine(dir, "prompt"); if (Directory.Exists(home)) Directory.Delete(home, true); Directory.CreateDirectory(home); Includes.Library = home;
        void W(string name, string code) => File.WriteAllText(Path.Combine(home, name), code);
        var ed = new FakeEditor();
        ScriptPanelVM Make() => new(profile, camera, Fake.Make<IApplicationStatusMediator>((_, _) => null), Fake.Make<ISequenceMediator>((m, _) => m == "IsAdvancedSequenceRunning" ? false : null), Fake.Make<NINA.WPF.Base.Interfaces.ViewModel.IFramingAssistantVM>((_, _) => null)) { CatalogSource = () => catalog, DraftFile = Path.Combine(home, "draft.json"), MakeEditor = () => ed, Ask = _ => null };
        var vm = Make(); var p = vm.Prompt;
        var view = new ScriptPanel { DataContext = vm };
        var w = new Window { Content = view, Width = 520, Height = 640, Background = (Brush)Application.Current.Resources["BackgroundBrush"], WindowStyle = WindowStyle.None }; w.Show();
        var n = 0;
        async Task Shot(string name) { await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); var b = new RenderTargetBitmap((int)w.Width, (int)w.Height, 96, 96, PixelFormats.Pbgra32); b.Render(w); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(Path.Combine(dir, $"p{++n:00}-{name}.png")); e.Save(f); }
        void Is(string what, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) foreach (var e in vm.Journal.Lines.TakeLast(6)) Console.WriteLine($"   {e.Kind} {e.Text} [{e.Result}]".Replace("\n", " / ")); }
        async Task<bool> Until(Func<bool> c, int ms = 15000) { for (var i = 0; i < ms / 20; i++) { if (c()) return true; await Task.Delay(20); } return false; }
        // What the log shows under a command
        async Task<string> Do(string text) { var had = vm.Journal.Lines.LastOrDefault(); var t = await p.Submit(text); if (t != Taken.Yes) return t.ToString(); await Until(() => !p.Busy); return Since(had); }
        string Since(ScriptEvent? had) => string.Join(" | ", vm.Journal.Lines.Skip(had == null ? 0 : vm.Journal.Lines.IndexOf(had) + 1).SkipWhile(e => e.Kind != EventKind.Command).Skip(1).Select(e => (e.Kind == EventKind.Error ? "! " : "") + e.Text + (e.Kind == EventKind.Step && e.Result.StartsWith("stopped") ? " stopped" : "")));
        async Task Same(string text, string want) { var got = await Do(text); Is($"{text.Replace("\n", " / ")} gives {want.Replace("\n", " / ")}{(got == want ? "" : "   BUT WAS " + got.Replace("\n", " / "))}", got == want); }

        await Shot("empty");
        var clock = System.Diagnostics.Stopwatch.StartNew(); await Same("1 + 2", "3"); Console.WriteLine($"first command {clock.ElapsedMilliseconds} ms"); clock.Restart(); await Same("$_ * 2", "6"); Console.WriteLine($"second {clock.ElapsedMilliseconds} ms");
        await Same("const a = 5, s = 'x'", ""); await Same("const a = 6;", ""); await Same("[a, s]", "[6, \"x\"]"); await Same("let { q, r: [t] } = { q: 1, r: [2] }", ""); await Same("q + t", "3");
        await Same("function twice(x) { return 2 * x }", ""); await Same("twice(a)", "12"); await Same("undefined", "undefined"); await Same("nina.log('hello')", "hello"); await Same("console.log({ a }, 'b')", "{ a: 6 } b");
        await Same("await Promise.resolve([1, { b: null }])", "[1, { b: null }]"); await Same("10n ** 20n", "100000000000000000000n"); await Same("new Date(0).getTime()", "0"); await Same("null", "null");
        await Same("nope", "! ReferenceError: nope is not defined"); await Same("nope", "! ReferenceError: nope is not defined"); await Same("foo bar", "! SyntaxError: Unexpected token"); await Same("const f = () => {", "More"); await Same("const f = () => {\n  return null.x;\n};\n\nf()", "! TypeError: Cannot read properties of null (reading 'x')\n    at f (prompt, line 2)\n    at line 5");
        Is("instructions run without await", await Do("nina.TakeExposure({ ExposureTime: 1 })") == "TakeExposure  ExposureTime 1"); Is("the camera is free again", block == null);
        Is("two in one command run in order", await Do("await nina.TakeExposure({ ExposureTime: 1 }); await nina.TakeExposure({ ExposureTime: 2 })") == "TakeExposure  ExposureTime 1 | TakeExposure  ExposureTime 2");
        Is("one that is not awaited is finished first", await Do("let later = nina.TakeExposure({ ExposureTime: 3 })") == "TakeExposure  ExposureTime 3" && await Do("later") == "\"FINISHED\"");
        Is("a wrong name is explained", (await Do("nina.TakeExposures({})")).StartsWith("! Error: NINA has no instruction called TakeExposures"));
        Is("a trigger outlives its command", (await Do("const dither = nina.triggers.DitherAfterExposures({ AfterExposures: 1 })")) == "" && (await Do("nina.TakeExposure({ ExposureTime: 1 })")).Contains("DitherAfterExposures") | (await Do("nina.TakeExposure({ ExposureTime: 1 })")).Contains("DitherAfterExposures"));
        Is("until it is removed", await Do("dither.remove()") == "" && !(await Do("nina.TakeExposure({ ExposureTime: 1 })")).Contains("Dither") && !(await Do("nina.TakeExposure({ ExposureTime: 1 })")).Contains("Dither"));
        Is("blocks work", await Do("await nina.target('M31', { ra: '00:42:44', dec: '+41:16:09' }, async () => { await nina.TakeExposure({ ExposureTime: 1 }); return 'ok'; })") == "Target M31 | TakeExposure  ExposureTime 1 | \"ok\"");
        Is("loops with conditions work", await Do("nina.loopWhile(nina.conditions.LoopCondition({ Iterations: 2 }), () => nina.TakeExposure({ ExposureTime: 1 }))") == "TakeExposure  ExposureTime 1 | TakeExposure  ExposureTime 1 | 2");
        await Shot("log");

        // Included files
        W("lib.js", "const SECONDS = 1;\nasync function shoot(n) {\n  for (let i = 0; i < n; i++) {\n    await nina.TakeExposure({ ExposureTime: SECONDS });\n  }\n}\nfunction broken() {\n  null.x;\n}\n");
        await Same("include('lib')", ""); await Same("SECONDS", "1"); await Same("include('lib')", "lib.js is already included");
        await Same("const SECONDS = 2", "! SyntaxError: SECONDS is already declared in lib.js. Choose another name, or press Reset to start without that file");
        var main = Path.Combine(home, "night.js"); W("night.js", "nina.log('from the script');\n"); await vm.Load(main); var before = vm.Journal.Lines.Count; Is("the log of the prompt stays when a script is loaded", before > 10);
        Is("it shows the script", vm.Code == vm.Monitor && vm.Code.Lines.Count == 2);
        await p.Submit("shoot(3)"); Is("the code display follows a command into a file", await Until(() => vm.Code.Viewed == "lib.js" && vm.Code.Lines[3].Mark == LineMark.Current) && vm.HasBar && vm.FromText == "called from the prompt" && vm.BackText.EndsWith("night.js")); await Until(() => p.Hint == "A command is running"); await Shot("follow");
        Is("while it runs", vm.Status.IsActive && vm.CanStop && vm.CanPause && !vm.CanEdit && !vm.CanLoad && block == vm && p.Hint == "A command is running"); Is("a second command is refused", await p.Submit("1") == Taken.No);
        vm.PauseCommand.Execute(null); Is("Pause works", await Until(() => vm.Status.State == ScriptState.Paused) && vm.CanRun && vm.RunText == "Resume" && await Until(() => block == null)); vm.RunCommand.Execute(null); Is("and Resume", await Until(() => vm.Status.State == ScriptState.Running && block == vm));
        Is("then it returns to the script", await Until(() => !p.Busy) && await Until(() => vm.Code == vm.Monitor) && vm.Status == vm.Monitor && vm.CanRun && vm.CanEdit && vm.RunText == "Start");
        await p.Submit("broken()"); await Until(() => !p.Busy); Is("an error in a file is shown there", vm.Code.Viewed == "lib.js" && vm.Code.Lines[7].Mark == LineMark.Error && vm.Journal.Lines[^1].Kind == EventKind.Error); await Shot("error");
        vm.BackCommand.Execute(null); Is("Back shows the script", vm.Code == vm.Monitor && vm.IsAhead && vm.AheadText.Contains("lib.js, line 8")); await Shot("back"); vm.AheadCommand.Execute(null); Is("and Go to the file", vm.Code.Viewed == "lib.js");
        await vm.ShowEditor(); Is("Edit opens that file at the error", vm.IsInner && ed.Text.Contains("broken") && ed.Line == 8); vm.BackToMainCommand.Execute(null); await Until(() => !vm.IsInner); vm.RunModeCommand.Execute(null); await Until(() => vm.Running);
        W("lib.js", "const SECONDS = 1;\nfunction broken() { return 'mended'; }\n"); Is("a changed file is noticed", (await Do("include('lib')")).StartsWith("lib.js has changed since"));
        W("bad.js", "let = = 1;\n"); Is("a syntax error in a file", (await Do("include('bad')")).Contains("bad.js:1")); W("bad.js", "var good = 1;\n"); await Same("include('bad'); good", "1");

        // A script and the prompt side by side
        vm.RunCommand.Execute(null); Is("a script runs beside the session", await Until(() => vm.Monitor.State == ScriptState.Finished && vm.CanRun) && vm.Journal.Lines[^1].Text == "from the script" && vm.Journal.Lines.Count > before); await Same("a", "6");
        vm.RunCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Finished && vm.CanRun); Is("only the last run is in the log", vm.Journal.Lines.Count(e => e.Text == "from the script") == 1);
        W("night.js", "await nina.TakeExposure({ ExposureTime: 1 });\nawait nina.TakeExposure({ ExposureTime: 1 });\n"); await vm.Load(main); vm.RunCommand.Execute(null); await Until(() => vm.Monitor.State == ScriptState.Running && vm.CanSkip); Is("the prompt is refused while a script runs", await p.Submit("1") == Taken.No && vm.Hint.StartsWith("A script is running") && p.Hint.StartsWith("A script is running")); await Shot("script-runs"); await Until(() => vm.CanLoad && vm.CanRun);
        busy = true; Is("while NINA is busy it only calculates", await Do("a + 1") == "7" && (await Do("nina.TakeExposure({})")).Contains("NINA is already running")); busy = false;

        // Stop
        await p.Submit("for (;;) await nina.TakeExposure({ ExposureTime: 1 })"); await Until(() => vm.CanSkip && vm.CanStop); await Task.Delay(300); vm.StopCommand.Execute(null); Is("Stop ends the command", await Until(() => !p.Busy) && vm.Journal.Lines.Last(e => e.Kind == EventKind.Command).Result.StartsWith("stopped") && block == null); await Same("a", "6"); await Shot("stopped");
        await p.Submit("while (true) {}"); await Until(() => vm.Status.IsActive); await Task.Delay(300); vm.StopCommand.Execute(null); Is("Stop ends an endless loop", await Until(() => !p.Busy, 8000)); await Same("a", "6");
        await p.Submit("a"); vm.StopCommand.Execute(null); await Until(() => !p.Busy); await Same("a", "6");
        await p.Submit("nina.atEnd(() => nina.log('parked'))"); await Until(() => !p.Busy); await p.Submit("await new Promise(() => {})"); await Until(() => vm.Status.IsActive); await Task.Delay(300); vm.StopCommand.Execute(null); Is("one that never answers ends its session, with the cleanup", await Until(() => !p.Busy, 8000) && vm.Journal.Lines.Any(e => e.Text == "parked") && vm.Journal.Lines.Any(e => e.Text.StartsWith("The command did not stop"))); await Same("typeof a", "\"undefined\"");

        await Same("nina.focuser", "{ Connected: false }"); await Same("nina.rotator.Position", "12.3"); Is("a device shows its values", (await Do("nina.camera")).Contains("CoolerPower: NaN"));

        async Task Offers2(string text, string want) => Is($"Tab after {text}", (await p.Complete(text)).Options.Contains(want));
        Options.FilesAllowed = true; await Do("const fs = require('fs'); fs.writeFileSync('typed.txt', 'hé')"); await Same("fs.readFileSync('typed.txt', 'utf8')", "\"hé\""); await Same("(await fs.promises.readdir('.')).includes('typed.txt')", "true"); await Offers2("fs.readF", "readFileSync"); Options.FilesAllowed = false; Is("a refusal at the prompt", (await Do("fs.readdirSync('.')")).Contains("File access is off")); Is("and for the network", (await Do("await fetch('http://127.0.0.1:1/')")).Contains("Network access is off"));

        // Reset
        await Do("const z = 1; include('lib'); nina.triggers.DitherAfterExposures({ AfterExposures: 1 })"); await Same("nina.atEnd(async () => { await nina.TakeExposure({ ExposureTime: 1 }); nina.log('bye'); })", "This runs when the session is reset"); vm.Journal.Lines.Clear();
        await p.Reset(); Is("Reset runs what atEnd was given", string.Join("|", vm.Journal.Lines.Select(e => e.Text)) == "Reset|Cleaning up|TakeExposure  ExposureTime 1|bye|New session" && !p.Busy && block == null); await Shot("reset");
        await Same("typeof z", "\"undefined\""); await Same("include('lib'); broken()", "\"mended\""); await Do("nina.TakeExposure({})"); Is("its triggers are gone", !(await Do("nina.TakeExposure({})")).Contains("Dither"));
        await p.Reset(); Is("a reset without cleanup is quiet", vm.Journal.Lines[^1].Text == "New session" && vm.Journal.Lines[^2].Kind != EventKind.Command);

        // Completion and earlier commands
        async Task Offers(string text, params string[] want) { var (from, all) = await p.Complete(text); Is($"Tab after {text} offers {string.Join(", ", want)}", want.All(all.Contains) && all.Length < 200 && from <= text.Length); if (!want.All(all.Contains)) Console.WriteLine("   " + string.Join(", ", all)); }
        await Offers("nina.", "TakeExposure", "triggers", "target", "atEnd", "template", "savedTarget", "planetariumTarget", "camera", "lastImage"); await Offers("nina.camera.", "Temperature", "Gain"); await Offers("nina.switchValue('fl", "Flat Panel"); await Offers("nina.take", "TakeExposure"); await Offers("await nina.TakeExposure({ Exp", "ExposureTime: "); await Offers("nina.triggers.", "DitherAfterExposures"); await Offers("nina.SetSwitchValue({ Switch: 'fl", "Flat Panel"); await Offers("nina.AutoExposureFlat({ It", "Iterations: "); await Offers("nina.SetSwitchValue({ ", "Switch: ", "Value: "); await Offers("include(\"", "lib.js", "night.js"); await Do("const camera1 = { gain: 100 }"); await Offers("camera1.", "gain"); await Offers("cam", "camera1");
        Is("Up brings back commands", p.Older("half typed") == "const camera1 = { gain: 100 }" && p.Older("") == "nina.TakeExposure({})" && p.Newer() == "const camera1 = { gain: 100 }" && p.Newer() == "half typed" && p.Newer() == null);
        Is("they outlive NINA", Make().Prompt.Older("") == "const camera1 = { gain: 100 }");

        // The keyboard
        var box = (System.Windows.Controls.TextBox)view.FindName("Input"); var choices = (System.Windows.Controls.Primitives.Popup)view.FindName("Choices");
        void Key(System.Windows.Input.Key k) => box.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, k) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
        box.Focus(); box.Text = "6 * 7"; box.CaretIndex = 5; Key(System.Windows.Input.Key.Enter); Is("Enter runs it and clears the line", await Until(() => vm.Journal.Lines[^1].Text == "42" && box.Text == ""));
        box.Text = "if (true) {"; box.CaretIndex = box.Text.Length; Key(System.Windows.Input.Key.Enter); Is("Enter goes on when it is not finished", await Until(() => box.Text == "if (true) {\r\n")); Key(System.Windows.Input.Key.Escape); Is("Escape clears", box.Text == "");
        Key(System.Windows.Input.Key.Up); Is("Up", box.Text == "6 * 7"); Key(System.Windows.Input.Key.Down); Is("Down", box.Text == "");
        box.Text = "nina.TakeE"; box.CaretIndex = box.Text.Length; Key(System.Windows.Input.Key.Tab); Is("Tab completes a single match", await Until(() => box.Text == "nina.TakeExposure"));
        box.Text = "nina."; box.CaretIndex = 5; Key(System.Windows.Input.Key.Tab); Is("Tab shows several", await Until(() => choices.IsOpen)); Key(System.Windows.Input.Key.Down); Key(System.Windows.Input.Key.Enter); Is("and Enter takes one", !choices.IsOpen && box.Text.Length > 5); box.Clear();
        p.ClearCommand.Execute(null); Is("Clear empties the log", vm.Journal.Lines.Count == 0); await Same("camera1.gain", "100");
        w.Close();
    }
}

class FakeEditor : IScriptEditor {
    public string Text = "", Types = ""; public int Line, Sets; public bool Resting, Unsaved; long version;
    public System.Windows.FrameworkElement View { get; } = new System.Windows.Controls.TextBlock { Text = "editor", Foreground = Brushes.White };
    public event Action<bool>? Dirty; public event Action<string>? Draft; public event Action? SavePressed; public event Action? RunPressed; public event Action<string[]>? Includes;
    public List<string> Files = new(), Offered = new(); public IReadOnlyDictionary<string, string> Missing = new Dictionary<string, string>(); public void Ask(params string[] n) => Includes?.Invoke(n);
    public void SetIncludes(IEnumerable<(string Path, string Text)> f, IReadOnlyDictionary<string, string> m, IEnumerable<string> a) { Files = f.Select(x => Path.GetFileName(x.Path)).ToList(); Missing = m; Offered = a.ToList(); }
    public Framed? Framed; public event Action<string>? Inserted; public void Insert(Framed f) { Framed = f; Inserted?.Invoke("inserted"); }
    public Task Open() => Task.CompletedTask;
    public void SetText(string text, bool fresh, bool unsaved) { Text = text; Sets++; Unsaved = unsaved; }
    public void SetTypes(string t) => Types = t; public void GoTo(int line) => Line = line;
    public Task<(string, long)> Current() => Task.FromResult((Text, version)); public void Saved(long v) => Dirty?.Invoke(v != version); public void Rest(bool on) => Resting = on;
    public void Type(string text) { Text = text; version++; Dirty?.Invoke(true); Draft?.Invoke(text); } public void Save() => SavePressed?.Invoke(); public void Run() => RunPressed?.Invoke();
}
