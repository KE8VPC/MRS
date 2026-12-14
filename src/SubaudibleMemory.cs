using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Controls;
namespace MRS;
// 0.57.0 Round 2.2 (Claude): CTCSS/DCS memory for unattended monitoring. The decoder only reports the tone while it is
// present; this keeps the last tone/code until it is cleared or a different one is heard, plus a per-frequency history
// (first/last heard, detection count). Stored locally in subaudible-history.json; never packaged or shared.
internal sealed record SubaudibleHeard(long Hz, string Protocol, string Value, DateTimeOffset First, DateTimeOffset Last, int Count)
{
    public string MHz => Hz > 0 ? (Hz / 1e6).ToString("F6", CultureInfo.InvariantCulture) : "audio input";
    public string FirstUtc => First.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    public string LastUtc => Last.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}

internal sealed class SubaudibleMemory
{
    internal const int Capacity = 2000;
    private readonly List<SubaudibleHeard> history = [];
    private (long Hz, string Protocol, string Value)? present;
    internal SubaudibleHeard? Last { get; private set; }
    internal IReadOnlyList<SubaudibleHeard> History => history;
    internal bool Dirty { get; private set; }

    // Called on every refresh. A detection is counted when a tone/code appears (or changes) on a frequency.
    internal SubaudibleHeard? Observe(long hz, string? protocol, string? value, DateTimeOffset now)
    {
        if (protocol == null || value == null) { present = null; return null; }
        var key = (hz, protocol, value);
        bool fresh = present != key; present = key;
        int index = history.FindIndex(h => h.Hz == hz && h.Protocol == protocol && h.Value == value);
        SubaudibleHeard row = index < 0 ? new(hz, protocol, value, now, now, 1) : history[index] with { Last = now, Count = history[index].Count + (fresh ? 1 : 0) };
        if (index < 0) { history.Add(row); if (history.Count > Capacity) history.RemoveAt(history.FindIndex(h => h.Last == history.Min(x => x.Last))); }
        else history[index] = row;
        Last = row; Dirty = true;
        return fresh ? row : null;
    }

    internal void ClearLast() { Last = null; present = null; Dirty = true; }
    internal void ClearHistory() { history.Clear(); Last = null; present = null; Dirty = true; }

    internal string LastText(DateTimeOffset now) => Last is not { } l ? "" :
        $"last {l.Value} on {l.MHz}{(l.Hz > 0 ? " MHz" : "")} · {Ago(now - l.Last)} ago";
    internal static string Ago(TimeSpan t) => t.TotalSeconds < 90 ? $"{Math.Max(0, (int)t.TotalSeconds)} s" : t.TotalMinutes < 90 ? $"{(int)t.TotalMinutes} min" : t.TotalHours < 48 ? $"{(int)t.TotalHours} h" : $"{(int)t.TotalDays} d";

    internal void Load(string file)
    {
        if (!File.Exists(file)) return;
        var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(file));
        if (saved?.History == null) return;
        history.Clear(); history.AddRange(saved.History.Where(h => h != null && h.Value.Length > 0).TakeLast(Capacity));
        Last = saved.Last; Dirty = false;
    }

    internal void Save(string file)
    {
        if (!Dirty) return;
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(new Saved(history, Last), new JsonSerializerOptions { WriteIndented = true }));
        File.Move(file + ".tmp", file, true); Dirty = false;
    }

    internal void ExportCsv(string file) => PlanCsv.Write(file, history.OrderByDescending(h => h.Last).Select(h => new Dictionary<string, string>
        { { "frequency_mhz", h.Hz > 0 ? PlanCsv.MHz(h.Hz) : "" }, { "protocol", h.Protocol }, { "value", h.Value }, { "first_utc", h.First.ToString("O") }, { "last_utc", h.Last.ToString("O") }, { "count", h.Count.ToString(CultureInfo.InvariantCulture) } }),
        ["frequency_mhz", "protocol", "value", "first_utc", "last_utc", "count"]);

    private sealed record Saved(List<SubaudibleHeard> History, SubaudibleHeard? Last);
}

public partial class MainWindow
{
    private readonly SubaudibleMemory subaudibleMemory = new();
    private string subaudibleMemoryFile = "";
    private DateTimeOffset subaudibleSavedAt;

    private void InitializeSubaudibleMemory()
    {
        subaudibleMemoryFile = Path.Combine(dataFolder, "subaudible-history.json");
        try { subaudibleMemory.Load(subaudibleMemoryFile); } catch (Exception ex) { Log("CTCSS/DCS history: " + ex.Message); }
        var menu = new ContextMenu();
        void Item(string header, Action action) { var item = new MenuItem { Header = header }; item.Click += (_, _) => { try { action(); RefreshSubaudible(); } catch (Exception ex) { Log("CTCSS/DCS: " + ex.Message); } }; menu.Items.Add(item); }
        Item("Clear last tone/code", subaudibleMemory.ClearLast);
        Item("Clear tone/code history", subaudibleMemory.ClearHistory);
        Item("Export tone/code history CSV...", () => { var picker = new Microsoft.Win32.SaveFileDialog { Filter = "CSV|*.csv", FileName = "ctcss-dcs-history.csv" }; if (picker.ShowDialog(this) == true) subaudibleMemory.ExportCsv(picker.FileName); });
        SubaudibleLabel.ContextMenu = menu;
    }

    // Called from RefreshSubaudible with the decoder's current reading.
    private string ObserveSubaudible(string? protocol, string? value)
    {
        var now = DateTimeOffset.UtcNow;
        long hz = rfMode ? receiver.AppliedChannel?.Frequency ?? 0 : 0;
        if (subaudibleMemory.Observe(hz, protocol, value, now) is { } heard)
            Log($"CTCSS/DCS {heard.Protocol} {heard.Value} on {heard.MHz}{(heard.Hz > 0 ? " MHz" : "")} (heard {heard.Count}x since {heard.FirstUtc}Z)");
        if (now - subaudibleSavedAt > TimeSpan.FromSeconds(10) && subaudibleMemoryFile.Length > 0)
        {
            subaudibleSavedAt = now;
            try { subaudibleMemory.Save(subaudibleMemoryFile); } catch (Exception ex) { Log("CTCSS/DCS history: " + ex.Message); }
        }
        var recent = subaudibleMemory.History.OrderByDescending(h => h.Last).Take(8).Select(h => $"{h.MHz} · {h.Protocol} {h.Value} · {h.Count}x · last {h.LastUtc}Z");
        SubaudibleLabel.ToolTip = subaudibleMemory.History.Count == 0 ? "No CTCSS/DCS heard yet. Right-click for options." : "Recent CTCSS/DCS (right-click to clear or export):\n" + string.Join("\n", recent);
        return subaudibleMemory.LastText(now);
    }

    private object SubaudibleRemote() => new
    {
        current = subaudibleDecoder.Current is { } c ? $"{c.Protocol} {c.Value}" : null,
        last = subaudibleMemory.Last is { } l ? new { protocol = l.Protocol, value = l.Value, frequencyMHz = l.Hz > 0 ? PlanCsv.MHz(l.Hz) : "", lastHeardUtc = l.Last, count = l.Count } : null,
        history = subaudibleMemory.History.OrderByDescending(h => h.Last).Take(20).Select(h => new { frequencyMHz = h.Hz > 0 ? PlanCsv.MHz(h.Hz) : "", protocol = h.Protocol, value = h.Value, first = h.First, last = h.Last, count = h.Count })
    };
}

internal static class SubaudibleMemoryTests
{
    internal static void Run(Action<bool, string> check)
    {
        var m = new SubaudibleMemory(); var t = new DateTimeOffset(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);
        check(m.Observe(462562500, null, null, t) == null && m.Last == null, "No tone heard leaves no CTCSS/DCS memory");
        var first = m.Observe(462562500, "CTCSS", "100.0 Hz", t);
        bool steady = m.Observe(462562500, "CTCSS", "100.0 Hz", t.AddSeconds(1)) == null;
        m.Observe(462562500, null, null, t.AddSeconds(5));
        var again = m.Observe(462562500, "CTCSS", "100.0 Hz", t.AddMinutes(2));
        check(first is { Count: 1 } && steady && again is { Count: 2 } && m.History.Count == 1 && m.Last!.Last == t.AddMinutes(2), "A held tone counts once; hearing it again later counts a new detection on the same frequency");
        m.Observe(462562500, null, null, t.AddMinutes(3));
        check(m.LastText(t.AddMinutes(4)).Contains("100.0 Hz on 462.562500 MHz") && m.LastText(t.AddMinutes(4)).Contains("2 min ago"), "The last tone stays on screen after it stops, with its frequency and age");
        m.Observe(467562500, "DCS", "023N / 047I", t.AddMinutes(5));
        check(m.History.Count == 2 && m.Last!.Value == "023N / 047I", "A different code on another frequency becomes the last value and gets its own history row");
        m.ClearLast();
        check(m.Last == null && m.History.Count == 2 && m.LastText(t) == "", "Clearing the last value keeps the per-frequency history");
        string file = Path.Combine(AppContext.BaseDirectory, "subaudible-test-" + Guid.NewGuid().ToString("N") + ".json");
        m.Save(file); var reloaded = new SubaudibleMemory(); reloaded.Load(file);
        check(reloaded.History.Count == 2 && reloaded.History.Any(h => h.Value == "100.0 Hz" && h.Count == 2), "CTCSS/DCS history survives a restart");
        try { File.Delete(file); } catch { }
    }
}
