using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace MRS;

// 0.58.0 (owner, Dec 15, "like Unitrunker"): live call log, one line per call as it is decoded:
// time / talkgroup (alias) / radio ID (alias) / frequency / slot / encryption. Newest on top; each new call is also
// appended to call-log\calls-yyyyMMdd.csv in this window's data folder (local only: radio IDs can identify people).
internal sealed record CallEvent(DateTimeOffset At, string System, string Protocol, string Tg, string Radio, long? Hz, string Slot, string Encrypted);

public sealed class CallRow
{
    public DateTimeOffset First { get; set; }
    public DateTimeOffset Last { get; set; }
    public string System { get; set; } = "";
    public string Protocol { get; set; } = "";
    public string Tg { get; set; } = "";
    public string TgAlias { get; set; } = "";
    public string Radio { get; set; } = "";
    public string RadioAlias { get; set; } = "";
    public long? Hz { get; set; }
    public string Slot { get; set; } = "";
    public string Encrypted { get; set; } = "";
    public long Count { get; set; } = 1;
    public bool Alerted { get; set; }
    public string Time => First.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string LastTime => Last.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string Talkgroup => TgAlias.Length > 0 ? $"{Tg} ({TgAlias})" : Tg;
    public string RadioId => RadioAlias.Length > 0 ? $"{Radio} ({RadioAlias})" : Radio;
    public string MHz => Hz is long h ? (h / 1e6).ToString("F6", CultureInfo.InvariantCulture) : "";
}

internal static class CallEvents
{
    internal static IEnumerable<CallEvent> FromP25(PacketObservation p)
    {
        if (!p.IsValidated || p.Replay || p.P25Identity is not { } id || p.P25Assignments == null) yield break;
        string system = IdsBook.P25System(id);
        foreach (var a in p.P25Assignments)
        {
            if (a.TalkgroupId <= 0) continue;
            string enc = a.ServiceOptions is int so ? ((so & 64) != 0 ? "yes" : "no") : "";
            yield return new(p.ObservedUtc, system, "P25", a.TalkgroupId.ToString(CultureInfo.InvariantCulture),
                a.SourceRadioId is int r && r > 0 ? r.ToString(CultureInfo.InvariantCulture) : "", a.Channel.DownlinkHz ?? p.FrequencyHz,
                a.Channel.Slot is int s ? s.ToString(CultureInfo.InvariantCulture) : "", enc);
        }
    }
    internal static CallEvent? FromDmr(DmrObservation f, long hz, DateTimeOffset seen, string? scope)
    {
        if (!f.LinkValid || f.SlotCorrections > 1 || f.Area.HasValue || f.Destination is not uint dst || dst == 0) return null;
        string tg = f.Group ? dst.ToString(CultureInfo.InvariantCulture) : "Private " + dst.ToString(CultureInfo.InvariantCulture);
        string radio = f.Source is uint src && src > 0 ? src.ToString(CultureInfo.InvariantCulture) : "";
        return new(seen, IdsBook.DmrSystem(f, scope), "DMR", tg, radio, hz, f.Slot?.ToString(CultureInfo.InvariantCulture) ?? "", "");
    }
}

internal sealed class CallLogBook
{
    internal const int MaxRows = 2000;
    internal static readonly TimeSpan Window = TimeSpan.FromSeconds(8);
    internal readonly List<CallRow> Rows = [];
    // Repeated grants and voice frames of one call update its line instead of adding lines. A grant without a radio
    // ID joins the newest line of the same talkgroup.
    internal (CallRow Row, bool Fresh) Observe(CallEvent e, Func<string, string, string, string> alias)
    {
        CallRow? row = Rows.FirstOrDefault(r => r.System == e.System && r.Tg == e.Tg && e.At - r.Last <= Window && e.At >= r.First.AddSeconds(-2)
            && (r.Radio == e.Radio || e.Radio.Length == 0 || r.Radio.Length == 0));
        if (row != null)
        {
            if (e.At > row.Last) row.Last = e.At; row.Count++;
            if (row.Radio.Length == 0 && e.Radio.Length > 0) { row.Radio = e.Radio; row.RadioAlias = alias(e.System, "Radio", e.Radio); }
            if (row.Hz == null && e.Hz != null) row.Hz = e.Hz; if (row.Slot.Length == 0) row.Slot = e.Slot; if (row.Encrypted.Length == 0) row.Encrypted = e.Encrypted;
            return (row, false);
        }
        row = new CallRow { First = e.At, Last = e.At, System = e.System, Protocol = e.Protocol, Tg = e.Tg, Radio = e.Radio, Hz = e.Hz, Slot = e.Slot, Encrypted = e.Encrypted,
            TgAlias = e.Tg.StartsWith("Private", StringComparison.Ordinal) ? "" : alias(e.System, "Talkgroup", e.Tg), RadioAlias = e.Radio.Length > 0 ? alias(e.System, "Radio", e.Radio) : "" };
        Rows.Insert(0, row); if (Rows.Count > MaxRows) Rows.RemoveAt(Rows.Count - 1);
        return (row, true);
    }
    internal static string CsvFile(string folder, DateTimeOffset at) => Path.Combine(folder, $"calls-{at.ToLocalTime():yyyyMMdd}.csv");
    internal static void AppendCsv(string folder, CallRow r)
    {
        Directory.CreateDirectory(folder); string file = CsvFile(folder, r.First);
        static string Q(string v) => v.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
        var line = new StringBuilder();
        if (!File.Exists(file)) line.AppendLine("local_time,utc,protocol,system,talkgroup,talkgroup_alias,radio,radio_alias,mhz,slot,encrypted");
        line.AppendLine(string.Join(",", new[] { r.First.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), r.First.UtcDateTime.ToString("O", CultureInfo.InvariantCulture), r.Protocol, r.System, r.Tg, r.TgAlias, r.Radio, r.RadioAlias, r.MHz, r.Slot, r.Encrypted }.Select(Q)));
        File.AppendAllText(file, line.ToString());
    }
}

public partial class MainWindow
{
    private readonly ConcurrentQueue<CallEvent> callQueue = new();
    private readonly CallLogBook callBook = new();
    private readonly ObservableCollection<CallRow> callRows = [];
    private readonly DataGrid callGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, Background = Brushes.White, Foreground = Brushes.Black, SelectionMode = DataGridSelectionMode.Extended };
    private readonly TextBox callFilter = new() { Width = 200, ToolTip = "Show calls whose talkgroup, radio, alias or system contains this text" };
    private readonly CheckBox callPause = new() { Content = "Pause view", Foreground = Brushes.Gainsboro, Margin = new(8, 4, 8, 4), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Stop the list from scrolling; calls are still logged to the CSV" };
    private readonly TextBlock callStatus = new() { Foreground = Brushes.LightSteelBlue, TextWrapping = TextWrapping.Wrap, Margin = new(0, 4, 0, 4) };
    private DispatcherTimer? callTimer;
    private string CallLogFolder => Path.Combine(dataFolder, "call-log");
    private int callsToday; private string callDay = "";

    private void LogCall(CallEvent? e) { if (e != null && callQueue.Count < 5000) callQueue.Enqueue(e); }

    private void InitializeCallLog()
    {
        var body = new DockPanel { Margin = new(8) };
        var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); body.Children.Add(top);
        var row = new WrapPanel(); top.Children.Add(row);
        row.Children.Add(new TextBlock { Text = "Filter", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(4) }); row.Children.Add(callFilter); row.Children.Add(callPause);
        void Button(string name, Action action) { var b = new Button { Content = name, Foreground = Brushes.Black, Padding = new(8, 4, 8, 4), Margin = new(0, 4, 6, 4) }; row.Children.Add(b); b.Click += (_, _) => { try { action(); } catch (Exception ex) { callStatus.Text = ex.Message; } }; }
        Button("Clear view", () => { callRows.Clear(); callBook.Rows.Clear(); });
        Button("Open log folder", () => { Directory.CreateDirectory(CallLogFolder); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = CallLogFolder, UseShellExecute = true }); });
        top.Children.Add(callStatus);
        top.Children.Add(AlertSoundPicker());
        callStatus.Text = "One line per call from validated P25 grants and DMR / Capacity Plus voice, newest on top. Each day is saved to call-log\\calls-<date>.csv on this PC only.";
        foreach (var (title, path, width) in new[] { ("Time", "Time", 70.0), ("Last", "LastTime", 70), ("Talkgroup", "Talkgroup", 190), ("Radio ID", "RadioId", 200), ("MHz", "MHz", 95), ("Slot", "Slot", 42), ("Enc", "Encrypted", 42), ("Count", "Count", 52), ("Protocol", "Protocol", 60), ("System", "System", 0) })
            callGrid.Columns.Add(new DataGridTextColumn { Header = title, Binding = new Binding(path), Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star) });
        var view = CollectionViewSource.GetDefaultView(callRows);
        view.Filter = o => o is CallRow r && (callFilter.Text.Trim() is not { Length: > 0 } q || r.Talkgroup.Contains(q, StringComparison.OrdinalIgnoreCase) || r.RadioId.Contains(q, StringComparison.OrdinalIgnoreCase) || r.System.Contains(q, StringComparison.OrdinalIgnoreCase));
        callGrid.ItemsSource = view; callFilter.TextChanged += (_, _) => view.Refresh();
        var alertRow = new Style(typeof(DataGridRow), callGrid.TryFindResource(typeof(DataGridRow)) as Style); var hit = new DataTrigger { Binding = new Binding(nameof(CallRow.Alerted)), Value = true };
        hit.Setters.Add(new Setter(BackgroundProperty, new SolidColorBrush(Color.FromRgb(255, 200, 87)))); hit.Setters.Add(new Setter(ForegroundProperty, Brushes.Black)); alertRow.Triggers.Add(hit); callGrid.RowStyle = alertRow; ClaudeTheme.Darken(callGrid);
        body.Children.Add(callGrid);
        // Added after every other Commercial sub-tab is built, so existing sub-tabs keep their places.
        Dispatcher.BeginInvoke(() => ((TabControl)ProfessionalTab.Content).Items.Add(new TabItem { Header = "Call log", Content = body }), DispatcherPriority.Loaded);
        callTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; callTimer.Tick += (_, _) => DrainCalls(); callTimer.Start();
        Closed += (_, _) => { callTimer.Stop(); DrainCalls(); };
    }

    private void DrainCalls()
    {
        bool changed = false; string? error = null;
        while (callQueue.TryDequeue(out var e))
        {
            var (row, fresh) = callBook.Observe(e, (system, kind, id) => ids.Alias(system, kind, id));
            changed = true;
            if (!row.Alerted)
            {
                bool tgWatch = ids.Find(row.System, "Talkgroup", row.Tg)?.Alert == true, radioWatch = row.Radio.Length > 0 && ids.Find(row.System, "Radio", row.Radio)?.Alert == true;
                if (tgWatch || radioWatch) { row.Alerted = true; RaiseAlert($"call|{row.System}|{row.Tg}|{row.Radio}|{row.First.Ticks}", $"Call TG {row.Talkgroup}" + (row.Radio.Length > 0 ? $" from {row.RadioId}" : "")); }
            }
            if (!fresh) continue;
            string day = row.First.ToLocalTime().ToString("yyyyMMdd", CultureInfo.InvariantCulture); if (day != callDay) { callDay = day; callsToday = 0; } callsToday++;
            try { CallLogBook.AppendCsv(CallLogFolder, row); } catch (Exception ex) { error = "Call log file: " + ex.Message; }
        }
        if (!changed && error == null) return;
        if (callPause.IsChecked != true)
        {
            // Same row objects as the book: rebuild only the order (new rows on top), then refresh values.
            if (callRows.Count != callBook.Rows.Count || (callBook.Rows.Count > 0 && !ReferenceEquals(callRows[0], callBook.Rows[0]))) { callRows.Clear(); foreach (var r in callBook.Rows) callRows.Add(r); }
            else CollectionViewSource.GetDefaultView(callRows).Refresh();
        }
        callStatus.Text = error ?? $"{callsToday} call{(callsToday == 1 ? "" : "s")} today · saved to {Path.GetFileName(CallLogFolder)}\\{Path.GetFileName(CallLogBook.CsvFile(CallLogFolder, DateTimeOffset.Now))} · validated P25 grants and DMR / Cap+ voice only";
    }
}

internal static class CallLogTests
{
    internal static void Run(Action<bool, string> check)
    {
        var book = new CallLogBook(); var t = new DateTimeOffset(2026, 12, 15, 21, 30, 0, TimeSpan.Zero);
        string Alias(string s, string k, string id) => (k, id) switch { ("Talkgroup", "5505") => "LACP", ("Radio", "690777") => "LACP Unit 10", _ => "" };
        var a = book.Observe(new(t, "P25 · BEE00-348", "P25", "5505", "690777", 774556250, "", "no"), Alias);
        var b = book.Observe(new(t.AddSeconds(1), "P25 · BEE00-348", "P25", "5505", "", 774556250, "", "no"), Alias);
        var c = book.Observe(new(t.AddSeconds(3), "P25 · BEE00-348", "P25", "5505", "690777", 774556250, "", "no"), Alias);
        var d = book.Observe(new(t.AddSeconds(20), "P25 · BEE00-348", "P25", "5505", "690781", 774556250, "", "no"), Alias);
        var e = book.Observe(new(t.AddSeconds(21), "P25 · OTHER", "P25", "5505", "690777", 851000000, "", ""), Alias);
        check(a.Fresh && !b.Fresh && !c.Fresh && ReferenceEquals(a.Row, c.Row) && a.Row.Count == 3 && d.Fresh && e.Fresh && book.Rows.Count == 3 && ReferenceEquals(book.Rows[0], e.Row),
            "Call log keeps one line per call (repeated grants update it), starts a new line for a new radio or system, newest on top");
        check(a.Row.Talkgroup == "5505 (LACP)" && a.Row.RadioId == "690777 (LACP Unit 10)" && a.Row.MHz == "774.556250", "Call log shows talkgroup and radio aliases and 6-decimal MHz");
        var dmr = CallEvents.FromDmr(new DmrObservation(6, 0, 1, 1234u, 3u, true, true, "", "ok"), 451987500, t, null);
        check(dmr is { Tg: "3", Radio: "1234", Slot: "1", Protocol: "DMR" }, "DMR group voice becomes a call line with talkgroup, radio and slot");
        string folder = Path.Combine(Path.GetTempPath(), "mrs-calls-" + Guid.NewGuid().ToString("N"));
        try
        {
            CallLogBook.AppendCsv(folder, a.Row); CallLogBook.AppendCsv(folder, d.Row);
            var lines = File.ReadAllLines(CallLogBook.CsvFile(folder, a.Row.First));
            check(lines.Length == 3 && lines[0].StartsWith("local_time,utc,protocol") && lines[1].Contains(",5505,LACP,690777,LACP Unit 10,774.556250,"), "Call log appends each new call to a daily CSV with a header");
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
    }
}
