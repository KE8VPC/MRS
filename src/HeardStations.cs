using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace MRS;

// 0.60.0 (owner decisions, Dec 16): Broadcast > Heard stations lists FM, AM and TV (ATSC) stations as the user tunes, and
// "Share selected to ke8vpc.net" sends them to the members-only Broadcast stations page (api.php ?r=broadcast).
// Sent: kind, tuning, callsign/name/details, strong/fair/weak rating and last-heard time. The website adds the member's
// grid square. Never sent: raw levels, receiver details or position. Saved locally only (never packaged).
internal sealed class HeardStation
{
    public string Kind { get; set; } = "";
    public int Tuning { get; set; }
    public string Callsign { get; set; } = "";
    public string Name { get; set; } = "";
    public string Info { get; set; } = "";
    public string Channel { get; set; } = "";
    public string Rating { get; set; } = "weak";
    // 0.60.1 (owner, Dec 17): raw programme-type code and stereo, so FM details are always rebuilt with US (RBDS) names.
    public int? Pty { get; set; }
    public bool Stereo { get; set; }
    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }
    [JsonIgnore] public string Station => Kind switch
    {
        "FM" => string.Create(CultureInfo.InvariantCulture, $"{Tuning / 1000.0:0.0} MHz"),
        "AM" => $"{Tuning} kHz",
        _ => $"RF {Tuning}" + (Channel.Length > 0 ? $" (virtual {Channel})" : "")
    };
    [JsonIgnore] public string Last => LastSeen.ToLocalTime().ToString("MMM d HH:mm", CultureInfo.InvariantCulture);
}

internal static class HeardStations
{
    internal const string FileName = "broadcast-heard.json";

    /// <summary>Simple reception rating from signal-to-noise (dB above the measured floor); without a floor, a decoded
    /// station (RDS / stereo / TV programs) counts as fair and anything else as weak.</summary>
    internal static string Rating(double? snrDb, bool decoded) => snrDb is { } s && double.IsFinite(s) ? s >= 30 ? "strong" : s >= 15 ? "fair" : "weak" : decoded ? "fair" : "weak";

    /// <summary>US RBDS: PI codes 0x1000-0x54A7 are K___ and 0x54A8-0x994F are W___ four-letter calls (NRSC-4). Others: null.</summary>
    internal static string? RbdsCallsign(int pi)
    {
        if (pi is < 0x1000 or > 0x994F) return null;
        int n = pi >= 0x54A8 ? pi - 0x54A8 : pi - 0x1000;
        char first = pi >= 0x54A8 ? 'W' : 'K';
        return new string([first, (char)('A' + n / 676), (char)('A' + n / 26 % 26), (char)('A' + n % 26)]);
    }

    /// <summary>US RBDS programme-type names (NRSC-4). Heard stations always use these, whatever the RDS / RBDS display setting.</summary>
    internal static readonly string[] RbdsPty = ["None", "News", "Information", "Sports", "Talk", "Rock", "Classic rock", "Adult hits", "Soft rock", "Top 40", "Country", "Oldies", "Soft", "Nostalgia", "Jazz", "Classical",
        "Rhythm and blues", "Soft R&B", "Foreign language", "Religious music", "Religious talk", "Personality", "Public", "College", "Spanish talk", "Spanish music", "Hip hop", "Unassigned", "Unassigned", "Weather", "Emergency test", "Emergency"];
    internal static string FmInfo(int? pty, bool stereo) =>
        string.Join(" · ", new[] { pty is > 0 and < 32 ? RbdsPty[pty.Value] : "", stereo ? "stereo" : "" }.Where(x => x.Length > 0));
    /// <summary>Rebuilds FM details from the saved code (fixes entries saved while the display was set to RDS).</summary>
    internal static void Normalize(HeardStation s) { if (s.Kind == "FM" && s.Pty != null) s.Info = FmInfo(s.Pty, s.Stereo); }

    internal static int? TvChannel(long stationHz)
    {
        for (int c = 2; c <= 36; c++) if (Math.Abs(TvCapture.ChannelCenter(c) - stationHz) <= 1000000) return c;
        return null;
    }

    /// <summary>Adds or refreshes one station. Empty fields never erase known ones.</summary>
    internal static HeardStation Observe(List<HeardStation> list, string kind, int tuning, string rating, DateTimeOffset now, string callsign = "", string name = "", string info = "", string channel = "")
    {
        var s = list.FirstOrDefault(x => x.Kind == kind && x.Tuning == tuning);
        if (s == null) { s = new HeardStation { Kind = kind, Tuning = tuning, FirstSeen = now }; list.Add(s); }
        if (callsign.Length > 0) s.Callsign = callsign.ToUpperInvariant();
        if (name.Trim().Length > 0) s.Name = name.Trim();
        if (info.Length > 0) s.Info = info;
        if (channel.Length > 0) s.Channel = channel;
        s.Rating = rating; s.LastSeen = now;
        return s;
    }

    internal static List<HeardStation> Load(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<List<HeardStation>>(File.ReadAllText(file))?.Where(Valid).Take(2000).Select(s => { Normalize(s); return s; }).ToList() ?? [] : []; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }
    internal static void Save(string file, List<HeardStation> list)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(list)); File.Move(file + ".tmp", file, true);
    }
    internal static bool Valid(HeardStation s) => s.Kind switch
    {
        "FM" => s.Tuning is >= 87700 and <= 108000 && s.Tuning % 100 == 0,
        "AM" => s.Tuning is >= 520 and <= 1710 && s.Tuning % 10 == 0,
        "TV" => s.Tuning is >= 2 and <= 36,
        _ => false
    } && s.Rating is "strong" or "fair" or "weak";

    internal static JsonObject Body(IEnumerable<HeardStation> items) => new()
    {
        ["items"] = new JsonArray(items.Select(s =>
        {
            var o = new JsonObject { ["kind"] = s.Kind, ["tuning"] = s.Tuning, ["rating"] = s.Rating, ["last_seen"] = s.LastSeen.ToUnixTimeSeconds() };
            string call = s.Callsign.Trim().ToUpperInvariant();
            if (call.Length is >= 3 and <= 12 && call.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) o["callsign"] = call;
            if (s.Name.Trim().Length > 0) o["name"] = Clip(s.Name, 64);
            if (s.Info.Trim().Length > 0) o["info"] = Clip(s.Info, 64);
            if (s.Kind == "TV" && s.Channel.Length > 0) o["channel"] = s.Channel;
            return (JsonNode)o;
        }).ToArray())
    };
    private static string Clip(string text, int max) { text = new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim(); return text.Length > max ? text[..max] : text; }

    internal static async Task<string> Share(string root, IReadOnlyList<HeardStation> items, Func<string, string, WebsiteApi>? factory = null, CancellationToken token = default)
    {
        if (items.Count == 0) throw new IOException("Select one or more stations first.");
        items = items.GroupBy(s => (s.Kind, s.Tuning)).Select(g => g.MaxBy(s => s.LastSeen)!).ToArray(); // each station once
        if (items.Count > 5000) throw new IOException("Share at most 5000 stations at a time.");
        string config = Path.Combine(root, "connection.json"), secret = Path.Combine(root, "token.bin");
        if (!File.Exists(secret)) throw new IOException("Set up the ke8vpc.net connection first: Frequency manager, Website sync, enter a write token, Save connection.");
        string endpoint = RailShare.DefaultEndpoint;
        if (File.Exists(config)) endpoint = JsonNode.Parse(File.ReadAllText(config))?["endpoint"]?.ToString() is { Length: > 0 } saved ? saved : RailShare.DefaultEndpoint;
        using var api = (factory ?? ((url, key) => new WebsiteApi(url, key)))(endpoint, WebsiteCredentials.Read(secret));
        var response = await RailShare.RequestBatched(api, "broadcast", items, Body, token);
        return RailShare.Summary(response, items.Count).Replace(" units", " stations").Replace(" unit ", " station ").Replace("Shared 1 unit", "Shared 1 station");
    }
}

public partial class MainWindow
{
    private List<HeardStation> heardStations = [];
    private readonly DataGrid heardGrid = new() { AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, SelectionMode = DataGridSelectionMode.Extended, HeadersVisibility = DataGridHeadersVisibility.Column };
    private readonly TextBlock heardStatus = new() { Foreground = Brushes.Gainsboro, TextWrapping = TextWrapping.Wrap, Margin = new(6, 4, 6, 4) };
    private DateTimeOffset heardFmNext, heardSaveNext;
    private string HeardFile => Path.Combine(dataFolder, HeardStations.FileName);

    private void InitializeHeardStations()
    {
        heardStations = HeardStations.Load(HeardFile);
        foreach (var (header, path, width, edit) in new[] { ("Kind", "Kind", 50.0, false), ("Station", "Station", 150.0, false), ("Callsign", "Callsign", 90.0, true), ("Name", "Name", 140.0, true),
                     ("Details", "Info", 170.0, false), ("Rating", "Rating", 70.0, false), ("Last heard", "Last", 110.0, false) })
            heardGrid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(path) { Mode = edit ? BindingMode.TwoWay : BindingMode.OneWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus }, Width = width, IsReadOnly = !edit });
        heardGrid.CellEditEnding += (_, _) => Dispatcher.BeginInvoke(SaveHeard);
        ClaudeTheme.Darken(heardGrid);
        var tools = new WrapPanel { Margin = new(6) };
        Button Make(string text, string tip) { var b = new Button { Content = text, Margin = new(0, 0, 8, 0), Padding = new(9, 4, 9, 4), ToolTip = tip }; tools.Children.Add(b); return b; }
        var add = Make("Add current station", "Adds the AM or FM station the receiver is tuned to now (TV stations are added when HDTV reads programs). Type an AM callsign in the Callsign column.");
        var selectAll = Make("Select all", "Selects every station in the list (Ctrl+A also works).");
        selectAll.Click += (_, _) => { heardGrid.Focus(); heardGrid.SelectAll(); };
        var remove = Make("Remove selected", "Removes the selected rows from this list (local only).");
        var share = Make("Share selected to ke8vpc.net", "Shares kind, frequency or RF channel, callsign / name / details, a strong / fair / weak rating and when each was last heard to the members-only Broadcast stations page. The website adds your profile grid square. Uses the Website sync connection (write token).");
        add.Click += (_, _) => AddCurrentStation(true);
        remove.Click += (_, _) => { foreach (var s in heardGrid.SelectedItems.OfType<HeardStation>().ToArray()) heardStations.Remove(s); SaveHeard(); RefreshHeard(); };
        share.Click += async (_, _) =>
        {
            var items = heardGrid.SelectedItems.OfType<HeardStation>().ToArray();
            share.IsEnabled = false; heardStatus.Text = "Sharing…";
            try { heardStatus.Text = await HeardStations.Share(Path.Combine(dataFolder, "website-sync"), items); Log("Broadcast share: " + heardStatus.Text); }
            catch (Exception ex) when (ex is IOException or HttpRequestException or InvalidOperationException or TaskCanceledException or UnauthorizedAccessException) { heardStatus.Text = "Not shared: " + ex.Message; }
            finally { share.IsEnabled = true; }
        };
        var page = new DockPanel();
        var note = new TextBlock { Text = "Stations are added as you listen: FM with its RDS name (and US callsign from the RDS code), TV when HDTV reads its programs, AM with Add current station. Rating is strong / fair / weak from the signal above the noise floor.", Foreground = ClaudeTheme.Hex("#9EB1C9"), TextWrapping = TextWrapping.Wrap, Margin = new(6, 0, 6, 4) };
        var scanHost = new StackPanel { Margin = new(6, 0, 6, 4) }; AddBandScanControls(scanHost); // 0.61.0 band scan
        DockPanel.SetDock(tools, Dock.Top); DockPanel.SetDock(scanHost, Dock.Top); DockPanel.SetDock(note, Dock.Top); DockPanel.SetDock(heardStatus, Dock.Bottom);
        page.Children.Add(tools); page.Children.Add(scanHost); page.Children.Add(note); page.Children.Add(heardStatus); page.Children.Add(heardGrid);
        BroadcastTabs.Items.Add(new TabItem { Header = "Heard stations", Content = page });
        Television.ProgramsFound += (stationHz, names) =>
        {
            if (HeardStations.TvChannel(stationHz) is not { } rf) return;
            var named = names.Where(n => n.Trim().Length > 0).ToArray();
            HeardStations.Observe(heardStations, "TV", rf, HeardStations.Rating(StationSnr(), true), DateTimeOffset.UtcNow, name: named.FirstOrDefault() ?? "", info: named.Length > 1 ? string.Join(" · ", named.Skip(1).Take(4)) : "");
            SaveHeard(); RefreshHeard();
        };
        RefreshHeard();
    }

    private double? StationSnr() => activity.Ready && activityCapture != null ? receiver.ChannelDb - activity.ChannelFloorDb : null;

    private void AddCurrentStation(bool manual)
    {
        if (!rfMode || receiver.AppliedChannel is not { } ch) { heardStatus.Text = "Tune the receiver to an AM or FM station first."; return; }
        long hz = ch.Frequency; var now = DateTimeOffset.UtcNow;
        if (ch.Mode == "AM" && hz is >= 520000 and <= 1710000)
        {
            int khz = (int)Math.Round(hz / 10000.0) * 10;
            HeardStations.Observe(heardStations, "AM", khz, HeardStations.Rating(StationSnr(), false), now);
            heardStatus.Text = $"Added AM {khz} kHz. Type its callsign in the Callsign column if you know it.";
        }
        else if (ch.Mode == "WFM" && hz is >= 87700000 and <= 108000000)
        {
            ObserveFm(now, true);
            heardStatus.Text = $"Added FM {Math.Round(hz / 100000.0) / 10:0.0} MHz.";
        }
        else { heardStatus.Text = "The receiver is not on an AM (530-1700 kHz, AM mode) or FM broadcast (WFM) station."; return; }
        SaveHeard(); RefreshHeard();
    }

    /// <summary>Called from RefreshBroadcast: records the FM station once RDS or a stereo pilot shows it is a real station (every 5 s at most).</summary>
    private void ObserveFm(DateTimeOffset now, bool force = false)
    {
        if (!force && now < heardFmNext) return;
        if (!rfMode || receiver.AppliedChannel is not { Mode: "WFM" } ch || ch.Frequency is < 87700000 or > 108000000) return;
        var rds = receiver.Rds is { AgeSeconds: <= 10 } r ? r : null; var state = receiver.Broadcast;
        bool decoded = rds?.Pi != null || state?.Locked == true;
        if (!decoded && !force) return;
        heardFmNext = now.AddSeconds(5);
        int khz = (int)Math.Round(ch.Frequency / 100000.0) * 100;
        // Always US RBDS for the list and the website (owner, Dec 17), independent of the RDS / RBDS display choice.
        string call = rds?.Pi is { } pi ? HeardStations.RbdsCallsign(pi) ?? "" : "";
        int? pty = rds is { Pi: not null } ? Math.Clamp(rds.Pty, 0, 31) : null;
        bool stereo = state?.Stereo == true;
        bool known = heardStations.Any(s => s.Kind == "FM" && s.Tuning == khz);
        var heard = HeardStations.Observe(heardStations, "FM", khz, HeardStations.Rating(StationSnr(), decoded), now, call, rds?.Ps ?? "", HeardStations.FmInfo(pty, stereo));
        if (pty != null) { heard.Pty = pty; heard.Stereo = stereo; HeardStations.Normalize(heard); }
        if (!known || force) { SaveHeard(); RefreshHeard(); heardSaveNext = now.AddMinutes(1); }
        else if (now >= heardSaveNext) { SaveHeard(); RefreshHeard(); heardSaveNext = now.AddMinutes(1); }
    }

    private void RefreshHeard()
    {
        var selected = heardGrid.SelectedItems.OfType<HeardStation>().ToHashSet();
        heardGrid.ItemsSource = heardStations.OrderBy(s => s.Kind switch { "FM" => 0, "AM" => 1, _ => 2 }).ThenBy(s => s.Tuning).ToArray();
        foreach (var s in selected) heardGrid.SelectedItems.Add(s);
        if (heardStatus.Text.Length == 0 || heardStatus.Text.EndsWith(" heard.", StringComparison.Ordinal) && char.IsAsciiDigit(heardStatus.Text[0])) heardStatus.Text = $"{heardStations.Count} station{(heardStations.Count == 1 ? "" : "s")} heard.";
    }
    private void SaveHeard()
    {
        try { HeardStations.Save(HeardFile, heardStations); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { heardStatus.Text = "Heard stations could not be saved: " + ex.Message; }
    }
}
