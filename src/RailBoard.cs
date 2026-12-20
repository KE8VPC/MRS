using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace MRS;

// 0.58.0 (owner notes Dec 15): Railroad tab rework. Units table (one row per HOT/EOT unit, saved across sessions,
// sortable, user notes), HOT -> (DPU) -> EOT auto-tune, decoder help box removed, shorter status line.
public partial class MainWindow
{
    private readonly ObservableCollection<RailUnitEntry> railUnitRows = [];
    private ListCollectionView? railUnitView;
    private int railUnitsShown = -1;
    private bool railUnitEditing;
    private readonly ComboBox railUnitRange = new() { ItemsSource = new[] { "Heard in the last 24 hours", "Last 7 days", "Last 30 days", "All units" }, SelectedIndex = 3, Width = 190, Margin = new(0, 4, 8, 0) };
    private readonly TextBlock railUnitCount = new() { Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 4, 8, 0) };
    private readonly CheckBox railAutoBox = new() { Content = "Auto HOT -> EOT", Foreground = Brushes.Gainsboro, Margin = new(6), VerticalAlignment = VerticalAlignment.Center,
        ToolTip = "One receiver: wait on HOT 452.9375; when a HOT decodes, switch to EOT 457.9375 (optionally via DPU first), stay while EOT is heard, and return to HOT after the EOT minutes pass with no EOT." };
    private readonly TextBox railAutoEotMinutes = new() { Text = "5", Width = 40, ToolTip = "Minutes on EOT with no EOT frame before returning to HOT (1-60; 0.63.0 default 5)" };
    private readonly TextBox railAutoHotSeconds = new() { Text = "5", Width = 40, ToolTip = "Seconds to stay on HOT after the first HOT frame before switching to EOT (0-10; catches repeats or a second train)" };
    private readonly CheckBox railAutoDpu = new() { Content = "DPU step", Foreground = Brushes.Gainsboro, Margin = new(8, 6, 4, 6), VerticalAlignment = VerticalAlignment.Center,
        ToolTip = "Listen on a DPU (distributed power) channel between HOT and EOT. Listen only for now: M.R.S. has no DPU decoder yet." };
    private readonly TextBox railAutoDpuMHz = new() { Text = "452.925000", Width = 85, ToolTip = "DPU channel (MHz)" };
    private readonly TextBox railAutoDpuSeconds = new() { Text = "30", Width = 40, ToolTip = "Seconds on the DPU channel (5-600)" };
    private readonly RailAutoCycle railCycle = new();
    private bool railAutoOn, railAutoBusy;
    private long railHotTick, railEotTick, railAutoTunedAt, nextRailUnitsSave;

    private void BuildRailBoard(WrapPanel railTools, StackPanel railHeader)
    {
        // Units history, shared with every receiver window; only normal launches use the real file.
        if (!diagnosticWorkspace && Environment.GetCommandLineArgs().Length <= 1) RailUnits.Attach(RailUnitsStore.DefaultFile);
        LoadAlertSettings();
        Closed += (_, _) => RailUnits.SaveUnits();
        railMessages.HideStatusHelp();
        railMessages.SetColumnWidth("Protocol", 105);
        railMessages.SetColumnWidth("Validation", 175);

        var auto = new WrapPanel();
        auto.Children.Add(railAutoBox);
        void Label(string text) => auto.Children.Add(new TextBlock { Text = text, Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new(4, 0, 4, 0) });
        Label("HOT wait s"); auto.Children.Add(railAutoHotSeconds); Label("EOT minutes"); auto.Children.Add(railAutoEotMinutes); auto.Children.Add(railAutoDpu); auto.Children.Add(railAutoDpuMHz); Label("MHz for"); auto.Children.Add(railAutoDpuSeconds); Label("s");
        railTools.Children.Add(auto);
        railAutoBox.Checked += (_, _) => StartRailAuto();
        railAutoBox.Unchecked += (_, _) => StopRailAuto("Auto tracking off.");

        railMovements.IsReadOnly = false; railMovements.CanUserSortColumns = true; railMovements.SelectionMode = DataGridSelectionMode.Extended;
        railMovements.MaxHeight = 220;
        railMovements.Columns.Clear();
        void Column(string header, string path, double width, string? format = null, bool edit = false, string? level = null, string? tip = null, string? sort = null)
        {
            var binding = new Binding(path) { Mode = edit ? BindingMode.TwoWay : BindingMode.OneWay, UpdateSourceTrigger = edit ? UpdateSourceTrigger.LostFocus : UpdateSourceTrigger.Default, StringFormat = format };
            var col = new DataGridTextColumn { Header = header, Binding = binding, IsReadOnly = !edit, SortMemberPath = sort ?? path, Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star) };
            if (edit) { var style = new Style(typeof(TextBox)); style.Setters.Add(new Setter(TextBox.MaxLengthProperty, RailUnits.NotesMax)); col.EditingElementStyle = style; }
            if (level != null)
            {
                // 0.59.0: amber / red cells (owner: color stands out at a glance; the dot keeps it readable without color).
                var cell = new Style(typeof(DataGridCell), railMovements.TryFindResource(typeof(DataGridCell)) as Style);
                if (tip != null) cell.Setters.Add(new Setter(ToolTipProperty, new Binding(tip)));
                foreach (var (value, color) in new[] { ("amber", Color.FromRgb(255, 200, 87)), ("red", Color.FromRgb(255, 120, 110)) })
                {
                    var trigger = new DataTrigger { Binding = new Binding(level), Value = value };
                    trigger.Setters.Add(new Setter(BackgroundProperty, new SolidColorBrush(color))); trigger.Setters.Add(new Setter(ForegroundProperty, Brushes.Black));
                    cell.Triggers.Add(trigger);
                }
                col.CellStyle = cell;
            }
            railMovements.Columns.Add(col);
        }
        var alertCol = new DataGridTemplateColumn { Header = "Alert", Width = 46, SortMemberPath = nameof(RailUnitEntry.Alert) };
        var check = new FrameworkElementFactory(typeof(CheckBox));
        check.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(nameof(RailUnitEntry.Alert)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        check.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center); check.SetValue(ToolTipProperty, "Play the alert sound when this unit starts a new pass");
        alertCol.CellTemplate = new DataTemplate { VisualTree = check };
        railMovements.Columns.Add(alertCol);
        Column("Unit #", "Unit", 70); Column("Type", "Type", 70); Column("Passes", "Passes", 58); Column("Days", "Days", 48);
        Column("First seen", "FirstLocal", 105, "MM-dd HH:mm"); Column("Last seen", "LastLocal", 120, "MM-dd HH:mm:ss"); Column("Last UTC", "LastUtc", 78);
        Column("psig", "PsigText", 86, level: "PsigLevel", tip: "PsigTip", sort: "Psig"); Column("Moving", "Moving", 64, level: "MovingLevel", tip: "MovingTip"); Column("Notes (yours)", "Notes", 0, edit: true);
        var rowStyle = new Style(typeof(DataGridRow), railMovements.TryFindResource(typeof(DataGridRow)) as Style); rowStyle.Setters.Add(new Setter(ToolTipProperty, new Binding(nameof(RailUnitEntry.CountTip)))); railMovements.RowStyle = rowStyle; ClaudeTheme.Darken(railMovements);
        railMovements.BeginningEdit += (_, _) => railUnitEditing = true;
        railMovements.CellEditEnding += (_, _) => { railUnitEditing = false; Dispatcher.BeginInvoke(() => RailUnits.SaveUnits(), System.Windows.Threading.DispatcherPriority.Background); };
        railUnitView = (ListCollectionView)CollectionViewSource.GetDefaultView(railUnitRows);
        railUnitView.SortDescriptions.Add(new SortDescription(nameof(RailUnitEntry.LastLocal), ListSortDirection.Descending));
        railUnitView.Filter = o => o is RailUnitEntry e && railUnitRange.SelectedIndex switch { 0 => DateTimeOffset.Now - e.Last <= TimeSpan.FromDays(1), 1 => DateTimeOffset.Now - e.Last <= TimeSpan.FromDays(7), 2 => DateTimeOffset.Now - e.Last <= TimeSpan.FromDays(30), _ => true };
        railMovements.ItemsSource = railUnitView;
        railUnitRange.SelectionChanged += (_, _) => { railUnitsShown = -1; RefreshRailUnits(); };

        var panel = new StackPanel();
        var top = new WrapPanel();
        top.Children.Add(railUnitRange); top.Children.Add(railUnitCount);
        var newPass = new CheckBox { Content = "Alert on every new train", IsChecked = alertSettings.RailNewPass, Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 4, 10, 0), ToolTip = "Play the alert sound whenever any HOT or EOT unit starts a new pass (Alert column = only chosen units)" };
        newPass.Click += (_, _) => { alertSettings = alertSettings with { RailNewPass = newPass.IsChecked == true }; SaveAlertSettings(); };
        top.Children.Add(newPass);
        top.Children.Add(new TextBlock { Text = "Click a column to sort (Passes or Days = frequent fliers). Type in Notes to keep manifest or other info with the unit.", Foreground = Brushes.LightSteelBlue, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(top); panel.Children.Add(railMovements);
        var share = new WrapPanel();
        var selectAllUnits = new Button { Content = "Select all", Margin = new(0, 4, 8, 0), ToolTip = "Selects every unit in the table (Ctrl+A also works)." };
        selectAllUnits.Click += (_, _) => { railMovements.Focus(); railMovements.SelectAll(); };
        share.Children.Add(selectAllUnits); share.Children.Add(railShareButton); share.Children.Add(railShareStatus); panel.Children.Add(share);
        railShareButton.Click += async (_, _) =>
        {
            var items = RailShare.Items(railMovements.SelectedItems.OfType<RailUnitEntry>());
            railShareButton.IsEnabled = false; railShareStatus.Text = $"Sharing {items.Count} unit{(items.Count == 1 ? "" : "s")}...";
            try { railShareStatus.Text = await RailShare.Share(Path.Combine(dataFolder, "website-sync"), items); Log("Rail share: " + railShareStatus.Text); }
            catch (Exception ex) { railShareStatus.Text = SyncJson.Safe(ex.Message); }
            finally { railShareButton.IsEnabled = true; }
        };
        railHeader.Children.Add(new Expander { Header = "Units heard (one row per HOT / EOT unit, kept between sessions)", Foreground = Brushes.Gainsboro, Content = panel, IsExpanded = true, Margin = new(0, 4, 0, 4) });
        RefreshRailUnits();
    }

    private void RefreshRailUnits()
    {
        if (railUnitView == null || railUnitEditing || RailUnits.UnitsVersion == railUnitsShown) return;
        railUnitsShown = RailUnits.UnitsVersion;
        var all = RailUnits.Units(); var have = railUnitRows.Select(r => r.Unit).ToHashSet();
        if (all.Length < railUnitRows.Count || all.Any(u => !have.Contains(u.Unit)) || railUnitRows.Except(all).Any())
        {
            var keep = railMovements.SelectedItems.OfType<RailUnitEntry>().Select(u => u.Unit).ToHashSet();
            railUnitRows.Clear(); foreach (var u in all) railUnitRows.Add(u);
            foreach (var u in railUnitRows.Where(u => keep.Contains(u.Unit))) railMovements.SelectedItems.Add(u);
        }
        else railUnitView.Refresh();
        int shown = railUnitView.Count;
        railUnitCount.Text = $"{shown} of {all.Length} unit{(all.Length == 1 ? "" : "s")}" + (RailUnits.UnitsError.Length > 0 ? " · " + RailUnits.UnitsError : "");
    }

    private readonly Dictionary<int, int> railSeenPasses = [];
    private int railAlertVersion = -1;
    private bool railAlertPrimed;
    // 0.59.0: alert when a watched unit (or any unit, if chosen) starts a new pass. History loaded at start does not alert.
    private void CheckRailAlerts()
    {
        if (RailUnits.UnitsVersion == railAlertVersion) return; railAlertVersion = RailUnits.UnitsVersion;
        foreach (var u in RailUnits.Units())
        {
            bool seen = railSeenPasses.TryGetValue(u.Unit, out int before);
            railSeenPasses[u.Unit] = u.Passes;
            if (!railAlertPrimed || (seen && u.Passes <= before)) continue;
            if (u.Alert || alertSettings.RailNewPass)
                RaiseAlert($"rail|{u.Unit}|{u.Passes}", $"Rail {u.Type} {u.Unit} heard" + (u.Notes.Length > 0 ? " (" + u.Notes + ")" : ""), 600);
        }
        railAlertPrimed = true;
    }

    private void TickRailBoard()
    {
        RefreshRailUnits();
        CheckRailAlerts();
        long now = Environment.TickCount64;
        if (now >= nextRailUnitsSave) { nextRailUnitsSave = now + 10_000; RailUnits.SaveUnits(); }
        TickRailAuto(now);
    }

    // ---- HOT -> (DPU) -> EOT auto-tune ----
    private void StartRailAuto()
    {
        try
        {
            if (!int.TryParse(railAutoEotMinutes.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) || minutes is < 1 or > 60) throw new IOException("EOT minutes must be 1-60.");
            if (!int.TryParse(railAutoHotSeconds.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int hotWait) || hotWait is < 0 or > 10) throw new IOException("HOT wait must be 0-10 seconds.");
            railCycle.EotMs = minutes * 60_000L; railCycle.HotDwellMs = hotWait * 1000L; railCycle.UseDpu = railAutoDpu.IsChecked == true;
            if (railCycle.UseDpu)
            {
                if (!FrequencyDigits.TryParseMHz(railAutoDpuMHz.Text, out long dpuHz)) throw new IOException("Enter the DPU channel in MHz.");
                if (!int.TryParse(railAutoDpuSeconds.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) || s is < 5 or > 600) throw new IOException("DPU seconds must be 5-600.");
                railCycle.DpuHz = dpuHz; railCycle.DpuMs = s * 1000L;
            }
            if (!rfMode || receiver.IsReplay) throw new IOException("Start live SDR reception first.");
            if (!railEnabled) throw new IOException("Tick Decode HOT / EOT first.");
            foreach (var box in new Control[] { railAutoEotMinutes, railAutoHotSeconds, railAutoDpu, railAutoDpuMHz, railAutoDpuSeconds }) box.IsEnabled = false;
            railAutoNote = ""; railAutoOn = true; railCycle.Start(Environment.TickCount64); RailAutoTune(RailAutoCycle.HotHz);
            Log("Railroad auto tracking on: HOT -> " + (railCycle.UseDpu ? $"DPU {railCycle.DpuHz / 1e6:F6} ({railCycle.DpuMs / 1000} s) -> " : "") + $"EOT (after {railCycle.HotDwellMs / 1000} s on HOT), back to HOT after {railCycle.EotMs / 60000} min without EOT.");
        }
        catch (Exception ex) { railAutoNote = "not started: " + ex.Message; railAutoBox.IsChecked = false; }
    }

    private void StopRailAuto(string reason)
    {
        if (!railAutoOn && railAutoBox.IsChecked != true) return;
        railAutoOn = false; foreach (var box in new Control[] { railAutoEotMinutes, railAutoHotSeconds, railAutoDpu, railAutoDpuMHz, railAutoDpuSeconds }) box.IsEnabled = true;
        if (railAutoBox.IsChecked == true) railAutoBox.IsChecked = false;
        Log("Railroad auto tracking: " + reason);
        railAutoNote = reason;
    }
    private string railAutoNote = "";

    private async void RailAutoTune(long hz)
    {
        railAutoBusy = true;
        try { await TuneRailCore(hz); railAutoTunedAt = Environment.TickCount64; }
        catch (Exception ex) { StopRailAuto("stopped, could not tune: " + ex.Message); }
        finally { railAutoBusy = false; }
    }

    private void TickRailAuto(long now)
    {
        if (!railAutoOn || railAutoBusy) return;
        if (!rfMode || receiver.IsReplay) { StopRailAuto("stopped, live reception ended."); return; }
        if (!railEnabled) { StopRailAuto("stopped, railroad decoding was turned off."); return; }
        long expected = railCycle.Hz(railCycle.Current);
        if (now - railAutoTunedAt > 3000 && receiver.AppliedChannel is { } ch && ch.Frequency != expected) { StopRailAuto($"stopped, the receiver was tuned to {ch.Frequency / 1e6:F6} MHz."); return; }
        if (railCycle.Step(now, Interlocked.Read(ref railHotTick), Interlocked.Read(ref railEotTick)) is { } stage)
        {
            Log($"Railroad auto tracking: {stage} {railCycle.Hz(stage) / 1e6:F6} MHz");
            RailAutoTune(railCycle.Hz(stage));
        }
    }
    private string RailAutoStatus(long now) => (railAutoOn ? " · " + railCycle.Describe(now, Interlocked.Read(ref railEotTick)) : railAutoNote.Length > 0 ? " · Auto " + railAutoNote : "") + RecentAlert("Rail ");
}
