using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MRS;
// Display tab, compact layout (UI audit Dec 13, #55/#56): two-column groups, number boxes instead of
// full-width sliders, manual levels shown only while Auto is off, explanations in tooltips, and the
// single Bandplans manager (MainWindow fills BandManagerHost).
public sealed class DisplayPanel : UserControl
{
    private sealed record State(int Version, DisplaySettings Current, Dictionary<string, DisplaySettings> Presets);
    private DisplaySettings settings = new();
    private Dictionary<string, DisplaySettings> presets = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Action<DisplaySettings>> refresh = new();
    private readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Brushes.LightSteelBlue, Margin = new Thickness(0, 8, 0, 0) };
    private readonly ComboBox presetList = new() { MinWidth = 140 };
    private readonly ComboBox viewBandwidth = new() { MinWidth = 150 };
    private readonly Expander bandplans = new() { Header = "Bandplans", Foreground = Brushes.White, IsExpanded = true, Margin = new Thickness(0, 10, 0, 0) };
    internal ContentControl BandManagerHost { get; } = new();
    private double captureSpan = 24000;
    private sealed record SpanChoice(double Hz, string Label) { public override string ToString() => Label; }
    internal void SetCaptureSpan(double span) { captureSpan = span; Reflect(settings); }
    internal void SelectViewSpan(double hz) => Publish(settings with { Zoom = Math.Clamp(captureSpan / hz, 1, 4096) });
    internal UIElement TakeBandplanControls(){if(bandplans.Parent is Panel parent)parent.Children.Remove(bandplans);bandplans.IsExpanded=true;return bandplans;}
    internal void ShowBandplans() { bandplans.IsExpanded = true; bandplans.BringIntoView(); }
    private void RefreshBandwidth(DisplaySettings value)
    {
        double visible = captureSpan / value.Zoom;
        var choices = new List<SpanChoice> { new(captureSpan, $"Full span ({captureSpan / 1000:0.##} kHz)") };
        foreach (double span in Enumerable.Range(0, 13).SelectMany(power => new[] { 1.0, 2.0, 5.0 }.Select(m => m * Math.Pow(10, power))).Concat(new[] { captureSpan / 2, captureSpan / 4, captureSpan / 8, captureSpan / 16, captureSpan / 4096 }).Distinct().Order())
            if (span >= captureSpan / 4096 && span < captureSpan) choices.Add(new(span, $"{span / 1000:0.##} kHz"));
        var selected = choices.FirstOrDefault(c => Math.Abs(c.Hz - visible) < .01);
        if (selected == null) { selected = new(visible, $"Custom ({visible / 1000:0.##} kHz)"); choices.Add(selected); }
        viewBandwidth.ItemsSource = choices; viewBandwidth.SelectedItem = selected;
    }
    private string path = "";
    private bool updating, writable = true;
    public event Action<DisplaySettings>? Changed;
    public event Action? ClearPeakRequested;
#pragma warning disable CS0067 // kept for callers; the manager now lives inside this panel
    public event Action? ManagePlansRequested;
#pragma warning restore CS0067
    public DisplayPanel()
    {
        var body = new StackPanel { Margin = new Thickness(8) };
        Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        Expander Box(string title, Panel content, Thickness margin) => new() { IsExpanded = true, Header = title, Foreground = Brushes.White, Content = content, Margin = margin };
        StackPanel Group(string title) { var stack = new StackPanel(); body.Children.Add(Box(title, stack, new Thickness(0, 10, 0, 0))); return stack; }
        WrapPanel Row(Panel parent) { var row = new WrapPanel(); parent.Children.Add(row); return row; }
        TextBlock Label(Panel panel, string text, string tip = "") { var label = new TextBlock { Text = text, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 4, 0) }; if (tip.Length > 0) label.ToolTip = tip; panel.Children.Add(label); return label; }
        void Button(Panel panel, string title, Action action, string tip = "")
        {
            var button = new Button { Content = title, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 6, 6, 0) };
            if (tip.Length > 0) button.ToolTip = tip;
            button.Click += (_, _) => action(); panel.Children.Add(button);
        }
        void Number(Panel panel, string title, string units, double min, double max, double step, Func<DisplaySettings, double> get, Func<DisplaySettings, double, DisplaySettings> set, string tip = "")
        {
            Label(panel, title, tip);
            var box = new TextBox { Width = 54, Padding = new Thickness(3, 1, 3, 1), Margin = new Thickness(0, 6, 3, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = (tip.Length > 0 ? tip + "\n" : "") + $"{min:0.##} to {max:0.##} {units}. Enter applies." };
            System.Windows.Automation.AutomationProperties.SetName(box, title);
            panel.Children.Add(box);
            panel.Children.Add(new TextBlock { Text = units, Foreground = Brushes.LightSteelBlue, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 12, 0) });
            string Shown(DisplaySettings s) => get(s).ToString("0.##", CultureInfo.InvariantCulture);
            refresh.Add(s => { if (!box.IsKeyboardFocused) box.Text = Shown(s); });
            void Commit()
            {
                if (updating) return;
                if (double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value))
                {
                    value = Math.Clamp(Math.Round(Math.Round(value / step) * step, 6), min, max);
                    if (Math.Abs(value - get(settings)) > 1e-9) Publish(set(settings, value));
                }
                box.Text = Shown(settings);
            }
            box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { Commit(); e.Handled = true; } };
            box.LostKeyboardFocus += (_, _) => Commit();
            box.PreviewMouseWheel += (_, e) => { if(!box.IsKeyboardFocused)return; if(double.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double v)){box.Text=Math.Clamp(v+(e.Delta>0?step:-step),min,max).ToString("0.##",CultureInfo.InvariantCulture);Commit();e.Handled=true;} };
        }
        CheckBox Check(Panel panel, string title, Func<DisplaySettings, bool> get, Func<DisplaySettings, bool, DisplaySettings> set, string tip = "")
        {
            var check = new CheckBox { Content = title, Foreground = Brushes.White, Margin = new Thickness(0, 7, 12, 0), VerticalAlignment = VerticalAlignment.Center }; if (tip.Length > 0) check.ToolTip = tip; panel.Children.Add(check);
            refresh.Add(value => check.IsChecked = get(value));
            check.Checked += (_, _) => { if (!updating) Publish(set(settings, true)); }; check.Unchecked += (_, _) => { if (!updating) Publish(set(settings, false)); };
            return check;
        }

        // RF detail | View, side by side.
        var pair = new Grid(); pair.ColumnDefinitions.Add(new ColumnDefinition()); pair.ColumnDefinitions.Add(new ColumnDefinition()); body.Children.Add(pair);
        var detail = new StackPanel(); var detailBox = Box("RF spectrum detail", detail, new Thickness(0, 4, 6, 0)); pair.Children.Add(detailBox);
        var resolution = new ComboBox { ItemsSource = RfSpectrumAnalyzer.Sizes, ItemStringFormat = "{0:N0} points", Margin = new Thickness(0, 6, 0, 0), ToolTip = "More points show finer RF detail and use more CPU and memory. The actual Hz per bin is shown below the RF plot. Zoom magnifies existing bins; audio and recording continue." };
        System.Windows.Automation.AutomationProperties.SetName(resolution, "RF FFT points");
        detail.Children.Add(resolution);
        refresh.Add(s => resolution.SelectedItem = s.RfFftSize);
        resolution.SelectionChanged += (_, _) => { if (!updating && resolution.SelectedItem is int size) Publish(settings with { RfFftSize = size }); };
        var view = new StackPanel(); var viewBox = Box("View", view, new Thickness(6, 4, 0, 0)); Grid.SetColumn(viewBox, 1); pair.Children.Add(viewBox);
        viewBandwidth.Margin = new Thickness(0, 6, 0, 0);
        viewBandwidth.ToolTip = "Visible bandwidth (zoom). On the spectrum: wheel zooms at the pointer, Shift+wheel or drag pans, click tunes, Ctrl+click selects a saved marker, Home resets. Full span, centering and zoom buttons are on the spectrum toolbar.";
        view.Children.Add(viewBandwidth);
        System.Windows.Automation.AutomationProperties.SetName(viewBandwidth, "Visible spectrum and waterfall bandwidth");
        refresh.Add(RefreshBandwidth);
        viewBandwidth.SelectionChanged += (_, _) => { if (!updating && viewBandwidth.SelectedItem is SpanChoice choice) SelectViewSpan(choice.Hz); };

        // Bandplans: the one place for every bandplan setting; the manager below is supplied by MainWindow.
        var plans = new StackPanel(); bandplans.Content = plans; body.Children.Add(bandplans);
        var planRow = Row(plans);
        Check(planRow, "Show strip", s => !s.HidePlans, (s, v) => s with { HidePlans = !v }, "Band-plan strip above the spectrum. Information only: hover shows details, clicks do not tune.");
        Check(planRow, "Channel markers", s => s.ShowChannelMarkers, (s, v) => s with { ShowChannelMarkers = v });
        Check(planRow, "Expanded details", s => s.ExpandPlans, (s, v) => s with { ExpandPlans = v }, "Separate labelled rows per reference plan instead of the compact strip.");
        Check(planRow, "Strip below spectrum", s => s.BandPlanAtBottom, (s, v) => s with { BandPlanAtBottom = v });
        plans.Children.Add(BandManagerHost);

        // Gain / contrast: manual levels only while Auto is off.
        var level = Group("Gain / contrast");
        var gainRow = Row(level);
        Number(gainRow, "Gain", "dB", -40, 40, .5, s => s.GainDb, (s, v) => s with { GainDb = v }, "Display gain; does not change receiver gain or audio.");
        var spectrumRow = Row(level);
        Check(spectrumRow, "Auto spectrum", s => s.AutoSpectrum, (s, v) => s with { AutoSpectrum = v });
        var manualSpectrum = new WrapPanel(); spectrumRow.Children.Add(manualSpectrum);
        Number(manualSpectrum, "Top", "dB", -100, 40, 1, s => s.SpectrumTop, (s, v) => s with { SpectrumTop = v });
        Number(manualSpectrum, "Range", "dB", 20, 140, 1, s => s.SpectrumRange, (s, v) => s with { SpectrumRange = v });
        refresh.Add(s => manualSpectrum.Visibility = s.AutoSpectrum ? Visibility.Collapsed : Visibility.Visible);
        var waterRow = spectrumRow;
        Check(waterRow, "Auto waterfall", s => s.AutoWater, (s, v) => s with { AutoWater = v });
        var manualWater = new WrapPanel(); waterRow.Children.Add(manualWater);
        Number(manualWater, "Floor", "dB", -140, 10, 1, s => s.WaterLow, (s, v) => s with { WaterLow = v });
        Number(manualWater, "Ceiling", "dB", -130, 20, 1, s => s.WaterHigh, (s, v) => s with { WaterHigh = v });
        refresh.Add(s => manualWater.Visibility = s.AutoWater ? Visibility.Collapsed : Visibility.Visible);

        // Speed / smoothing.
        var speed = Group("Speed / smoothing");
        var speedRow = Row(speed);
        Number(speedRow, "History", "s", 5, 120, 1, s => s.HistorySeconds, (s, v) => s with { HistorySeconds = v }, "Waterfall history shown. Smaller scrolls faster.");
        Number(speedRow, "Refresh", "fps", 2, 30, 1, s => s.RefreshFps, (s, v) => s with { RefreshFps = (int)Math.Round(v) }, "Display refresh limit.");
        Number(speedRow, "Averaging", "s", 0, 5, .05, s => s.AveragingSeconds, (s, v) => s with { AveragingSeconds = v });
        var peakRow = Row(speed);
        Check(peakRow, "Peak hold", s => s.PeakHold, (s, v) => s with { PeakHold = v });
        Button(peakRow, "Clear held peak", () => ClearPeakRequested?.Invoke());

        // Themes / palettes.
        var themes = Group("Themes / palettes");
        var themeRow = Row(themes);
        Label(themeRow, "Theme");
        var theme = new ComboBox { ItemsSource = new[] { "Dark", "Light", "High contrast", "Amber", "Hot signals" }, MinWidth = 110, Margin = new Thickness(0, 6, 12, 0) }; themeRow.Children.Add(theme);
        System.Windows.Automation.AutomationProperties.SetName(theme, "Theme");
        theme.SelectionChanged += (_, _) => { if (theme.SelectedItem is string name) Publish(settings.ColorsFrom(DisplaySettings.Theme(name))); };
        Label(themeRow, "Palette");
        var palette = new ComboBox { ItemsSource = DisplaySettings.Palettes, MinWidth = 110, Margin = new Thickness(0, 6, 0, 0) }; themeRow.Children.Add(palette);
        System.Windows.Automation.AutomationProperties.SetName(palette, "Waterfall palette");
        refresh.Add(s => palette.SelectedItem = s.Palette);
        palette.SelectionChanged += (_, _) => { if (!updating && palette.SelectedItem is string value) Publish(settings with { Palette = value }); };
        var themeChecks = Row(themes);
        Check(themeChecks, "Gradient trace", s => s.GradientTrace, (s, v) => s with { GradientTrace = v }, "Color the spectrum trace by signal level.");
        Check(themeChecks, "Entry marker colors", s => s.UseEntryColors, (s, v) => s with { UseEntryColors = v }, "Use each saved entry's own marker color.");
        var colors = new StackPanel(); themes.Children.Add(new Expander { Header = "Custom colors (#RRGGBB)", Content = colors, Foreground = Brushes.White, Margin = new Thickness(0, 8, 0, 0) });
        var colorGrid = new Grid(); colorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); colorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) }); colorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); colorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) }); colors.Children.Add(colorGrid);
        int colorIndex = 0;
        void Color(string title, Func<DisplaySettings, string> get, Func<DisplaySettings, string, DisplaySettings> set)
        {
            int row = colorIndex / 2, column = colorIndex % 2 * 2; colorIndex++;
            if (colorGrid.RowDefinitions.Count <= row) colorGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Text = title, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(column == 0 ? 0 : 10, 5, 6, 0) }; Grid.SetRow(label, row); Grid.SetColumn(label, column); colorGrid.Children.Add(label);
            var input = new TextBox { Padding = new Thickness(3, 1, 3, 1), Margin = new Thickness(0, 5, 0, 0) }; Grid.SetRow(input, row); Grid.SetColumn(input, column + 1); colorGrid.Children.Add(input);
            System.Windows.Automation.AutomationProperties.SetName(input, title);
            refresh.Add(s => { if (!input.IsKeyboardFocused) input.Text = get(s); });
            input.TextChanged += (_, _) =>
            {
                if (updating) return;
                if (System.Text.RegularExpressions.Regex.IsMatch(input.Text, "^#[0-9a-fA-F]{6}$")) { input.Background = Brushes.White; Publish(set(settings, input.Text)); }
                else input.Background = Brushes.MistyRose;
            };
            input.LostKeyboardFocus += (_, _) => { updating = true; input.Text = get(settings); input.Background = Brushes.White; updating = false; };
        }
        Color("Background", s => s.Background, (s, v) => s with { Background = v }); Color("Grid", s => s.Grid, (s, v) => s with { Grid = v });
        Color("Text / ticks", s => s.Text, (s, v) => s with { Text = v }); Color("Trace", s => s.Trace, (s, v) => s with { Trace = v });
        Color("Held peak", s => s.Peak, (s, v) => s with { Peak = v }); Color("Hover cursor", s => s.Cursor, (s, v) => s with { Cursor = v });
        Color("Tuned frequency", s => s.Tuned, (s, v) => s with { Tuned = v }); Color("Saved markers", s => s.Marker, (s, v) => s with { Marker = v });

        // Presets.
        var preset = Group("Saved display presets");
        var loadRow = Row(preset);
        presetList.Margin = new Thickness(0, 6, 6, 0); loadRow.Children.Add(presetList);
        System.Windows.Automation.AutomationProperties.SetName(presetList, "Saved display presets");
        Button(loadRow, "Load", () => { if (presetList.SelectedItem is string name) LoadPreset(name); }, "Load the selected preset");
        Button(loadRow, "Reset defaults", () => Publish(new DisplaySettings()), "Reset display settings to defaults");
        var saveRow = Row(preset);
        var presetName = new TextBox { Width = 140, Padding = new Thickness(3, 1, 3, 1), Margin = new Thickness(0, 6, 6, 0), ToolTip = "Name for your display preset" }; saveRow.Children.Add(presetName);
        System.Windows.Automation.AutomationProperties.SetName(presetName, "Preset name");
        Button(saveRow, "Save as preset", () =>
        {
            string name = presetName.Text.Trim(); if (name.Length is < 1 or > 80) { status.Text = "Enter a preset name (1–80 characters)."; return; }
            SavePreset(name);
        });
        body.Children.Add(status);
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); Save(); };
        Reflect(settings);
    }
    public void Initialize(string file)
    {
        path = file;
        try
        {
            if (File.Exists(path))
            {
                string raw=File.ReadAllText(path);var state = JsonSerializer.Deserialize<State>(raw) ?? throw new IOException("Empty display settings file.");
                if(!raw.Contains("\"SnapPolicyVersion\"",StringComparison.Ordinal)&&state.Current.SnapMode==0)state=state with{Current=state.Current with{SnapMode=3,SnapPolicyVersion=1}};
                if (state.Version != 1 || state.Current == null) throw new IOException("Unsupported display settings file.");
                settings = state.Current.Normalize(); presets = new Dictionary<string, DisplaySettings>(StringComparer.OrdinalIgnoreCase);
                if (state.Presets != null) foreach (var item in state.Presets) if (item.Value != null) presets[item.Key] = item.Value.Normalize();
            }
            Reflect(settings); UpdatePresetList(); Changed?.Invoke(settings); status.Text = "Changes preview live and save automatically.";
        }
        catch (Exception ex) { writable = false; status.Text = "Could not load display settings: " + ex.Message + " Original file preserved; preview changes will not be saved."; }
    }
    private void UpdatePresetList() { string? selected = presetList.SelectedItem as string; presetList.ItemsSource = presets.Keys.Order().ToArray(); presetList.SelectedItem = selected; }
    internal void SavePreset(string name) { presets[name] = settings; UpdatePresetList(); presetList.SelectedItem = name; Save(); }
    internal void LoadPreset(string name) { if (presets.TryGetValue(name, out var value)) Publish(value); }
    public void Reflect(DisplaySettings value) { settings = value.Normalize(); updating = true; foreach (var action in refresh) action(settings); updating = false; }
    internal void SetReferencePlan(string p,bool show)=>Publish(p switch{"reference/us"=>settings with{ShowBandPlan=show},"reference/arrl"=>settings with{ShowArrlPlan=show},"reference/nifog"=>settings with{ShowNifogPlan=show},"reference/tv"=>settings with{ShowTvPlan=show},_=>settings});
    public void AcceptViewChange(DisplaySettings value) { Reflect(value); saveTimer.Stop(); saveTimer.Start(); }
    private void Publish(DisplaySettings value) { Reflect(value); Changed?.Invoke(settings); saveTimer.Stop(); saveTimer.Start(); }
    public void Save()
    {
        saveTimer.Stop(); if (path.Length == 0 || !writable) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(new State(1, settings, presets), new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak", true); else File.Move(path + ".tmp", path);
            status.Text = "Display preferences saved.";
        }
        catch (Exception ex) { status.Text = "Could not save display preferences: " + ex.Message; }
    }
}
