using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MRS;

// 0.61.0 (owner, Dec 17): Broadcast > Heard stations > Scan band (FM, AM, TV). Step 1 measures every channel of the band
// from the live spectrum (median of each channel window, so spurs cannot lift it); step 2 confirms FM stations by tuning
// each one for RDS / stereo pilot, AM by level away from stronger neighbours, and TV by the ATSC 1.0 pilot (full-channel
// energy without a pilot = likely ATSC 3.0). Results go into Heard stations only; sharing stays manual.
internal sealed record ScanChannel(string Kind, int Tuning, long CenterHz, double HalfWindowHz, long? PilotHz);
internal sealed record ScanResult(ScanChannel Channel, double LevelDb, double OverFloorDb, bool Pilot, bool BesideStronger);

internal sealed class BandScanAnalyzer
{
    internal string Kind { get; }
    internal ScanChannel[] Channels { get; }
    private readonly double[] sum; private readonly int[] count; private readonly double[] pilotExcess;
    internal BandScanAnalyzer(string kind)
    {
        Kind = kind; Channels = For(kind);
        sum = new double[Channels.Length]; count = new int[Channels.Length]; pilotExcess = Enumerable.Repeat(double.NegativeInfinity, Channels.Length).ToArray();
    }
    internal static ScanChannel[] For(string kind) => kind switch
    {
        "FM" => Enumerable.Range(0, 100).Select(n => new ScanChannel("FM", 88100 + n * 200, 88100000L + n * 200000L, 60000, null)).ToArray(),
        "AM" => Enumerable.Range(0, 118).Select(n => new ScanChannel("AM", 530 + n * 10, 530000L + n * 10000L, 2500, null)).ToArray(),
        "TV" => TvBandPlan.Channels.Select(c => new ScanChannel("TV", c.Number, c.Center, 2500000, (long)Math.Round(c.Pilot))).ToArray(),
        _ => throw new ArgumentException("Scan kind must be FM, AM or TV.")
    };
    internal static (long Low, long High)[] Ranges(string kind) => kind switch
    {
        "FM" => [(88000000, 108000000)],
        "AM" => [(525000, 1705000)],
        _ => [(54000000, 88000000), (174000000, 216000000), (470000000, 608000000)]
    };
    /// <summary>Capture centres covering the band with ~10% overlap. AM fits one capture placed above the band (DC spike outside it).</summary>
    internal static long[] CaptureCenters(string kind, double usable)
    {
        double half = usable / 2;
        if (kind == "AM" && half >= 3000000 - 520000) return [3000000];
        var list = new List<long>();
        foreach (var (low, high) in Ranges(kind))
        {
            double width = usable * .9;
            if (high - low <= width) { list.Add((low + high) / 2 / 1000 * 1000); continue; }
            for (double c = low + width / 2; ; c += width)
            {
                double centre = Math.Min(c, high - width / 2);
                list.Add((long)Math.Round(centre / 1000) * 1000);
                if (centre >= high - width / 2) break;
            }
        }
        return list.Distinct().ToArray();
    }
    internal int MeasuredCount => count.Count(c => c > 0);

    internal void Add(float[] bins, long center, int rate, double usable)
    {
        if (bins.Length < 16 || rate <= 0) return;
        double step = (double)rate / bins.Length, origin = center - rate / 2.0, half = Math.Min(usable, rate) / 2;
        int dc = bins.Length / 2;
        var values = new List<float>(4096);
        for (int i = 0; i < Channels.Length; i++)
        {
            var ch = Channels[i];
            if (ch.CenterHz - ch.HalfWindowHz < center - half || ch.CenterHz + ch.HalfWindowHz > center + half) continue;
            int a = Math.Clamp((int)Math.Floor((ch.CenterHz - ch.HalfWindowHz - origin) / step), 0, bins.Length - 1), b = Math.Clamp((int)Math.Ceiling((ch.CenterHz + ch.HalfWindowHz - origin) / step), 0, bins.Length - 1);
            values.Clear();
            for (int n = a; n <= b; n++) if (Math.Abs(n - dc) > 2 && float.IsFinite(bins[n])) values.Add(bins[n]);
            if (values.Count == 0) continue;
            values.Sort();
            double median = values[values.Count / 2];
            sum[i] += median; count[i]++;
            if (ch.PilotHz is { } pilot)
            {
                int p = (int)Math.Round((pilot - origin) / step);
                double peak = double.NegativeInfinity;
                for (int n = Math.Max(0, p - 2); n <= Math.Min(bins.Length - 1, p + 2); n++) if (Math.Abs(n - dc) > 2 && float.IsFinite(bins[n])) peak = Math.Max(peak, bins[n]);
                pilotExcess[i] = Math.Max(pilotExcess[i], peak - median);
            }
        }
    }

    /// <summary>Channels at least <paramref name="margin"/> dB over the floor (20th percentile of measured channels);
    /// TV channels also when the ATSC 1.0 pilot stands 10 dB over the channel. Neighbours 15 dB stronger
    /// (FM +-200 kHz: HD Radio sidebands; AM +-10 kHz) are flagged.</summary>
    internal ScanResult[] Results(double margin)
    {
        var measured = Enumerable.Range(0, Channels.Length).Where(i => count[i] > 0).ToArray();
        if (measured.Length < 3) return [];
        var levels = measured.Select(i => sum[i] / count[i]).Order().ToArray();
        double floor = levels[(int)((levels.Length - 1) * .2)];
        double Level(int i) => count[i] > 0 ? sum[i] / count[i] : double.NegativeInfinity;
        var list = new List<ScanResult>();
        foreach (int i in measured)
        {
            double level = Level(i), over = level - floor;
            bool pilot = Channels[i].PilotHz != null && pilotExcess[i] >= 10 && over >= 3;
            if (over < margin && !pilot) continue;
            bool beside = Kind != "TV" && new[] { i - 1, i + 1 }.Any(j => j >= 0 && j < Channels.Length && Level(j) >= level + 15);
            list.Add(new(Channels[i], level, over, pilot, beside));
        }
        return list.ToArray();
    }
}

public partial class MainWindow
{
    private CancellationTokenSource? bandScan;
    private (float[] Bins, long Center, int Rate, double Usable, long Stamp)? scanFrame;
    private readonly ComboBox scanKind = new() { ItemsSource = new[] { "FM", "AM", "TV" }, SelectedIndex = 0, Width = 60, Margin = new(0, 0, 6, 0), ToolTip = "Band to scan. AM and TV need the HackRF." };
    private readonly CheckBox scanUnconfirmed = new() { Content = "Include unconfirmed", Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0), ToolTip = "Also list channels with signal but no RDS / stereo pilot (FM) or beside a much stronger station (possible HD Radio sidebands, images or intermod)." };
    private readonly CheckBox scanTvNames = new() { Content = "Read TV names (slow)", Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0), ToolTip = "TV only: runs the HDTV decoder about 25 s per ATSC 1.0 channel to read program names. Needs the HDTV decoder set up." };
    private readonly ComboBox scanDwell = new() { ItemsSource = new[] { 5, 8, 12 }, SelectedIndex = 1, Width = 50, Margin = new(0, 0, 6, 0), ToolTip = "Seconds to listen to each FM station for RDS." };
    private readonly ProgressBar scanProgress = new() { Width = 160, Height = 14, Minimum = 0, Maximum = 1, Margin = new(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Background = ClaudeTheme.Hex("#1A222C"), Foreground = ClaudeTheme.Hex("#1D9E75"), BorderBrush = ClaudeTheme.Hex("#35445B") };

    private void AddBandScanControls(Panel tools)
    {
        var button = new Button { Content = "Scan band", Margin = new(0, 0, 8, 0), Padding = new(9, 4, 9, 4), ToolTip = "Finds stations across the whole band and adds them here. Retunes the receiver while it runs and returns to your frequency at the end. Nothing is shared." };
        var row = new WrapPanel { Margin = new(0, 6, 0, 0) };
        row.Children.Add(new TextBlock { Text = "Scan", Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 6, 0) });
        row.Children.Add(scanKind); row.Children.Add(button); row.Children.Add(scanProgress); row.Children.Add(scanUnconfirmed); row.Children.Add(scanTvNames);
        row.Children.Add(new TextBlock { Text = "FM RDS wait (s)", Foreground = Brushes.Gainsboro, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 4, 0) }); row.Children.Add(scanDwell);
        tools.Children.Add(row);
        receiver.Spectrum += bins => { if (bandScan != null) lock (frameSync) scanFrame = (bins, receiver.AppliedFrequency, receiver.AppliedRate, receiver.AppliedBandwidth, Environment.TickCount64); };
        button.Click += async (_, _) =>
        {
            if (bandScan != null) { bandScan.Cancel(); return; }
            bandScan = new(); button.Content = "Stop scan";
            try { heardStatus.Text = await RunBandScan((string)scanKind.SelectedItem, scanUnconfirmed.IsChecked == true, scanTvNames.IsChecked == true, (int)scanDwell.SelectedItem, bandScan.Token); }
            catch (OperationCanceledException) { heardStatus.Text = "Scan stopped. Stations found so far were kept."; }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException) { heardStatus.Text = "Scan not completed: " + ex.Message; }
            finally { bandScan.Dispose(); bandScan = null; button.Content = "Scan band"; scanProgress.Value = 0; SaveHeard(); RefreshHeard(); Log("Band scan: " + heardStatus.Text); }
        };
    }

    private async Task ScanTune(long hz, string? mode, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var current = receiver.AppliedChannel ?? SelectedChannel(hz);
        var channel = mode == null || mode == current.Mode ? current with { Frequency = hz } : current with { Frequency = hz, Mode = mode, Bandwidth = ChannelSettings.DefaultWidth(mode) };
        if (receiver.IsHackRf && receiver.Offset.Enabled) await receiver.Retune(hz, channel);
        else if (channel.Fits(receiver.AppliedFrequency, receiver.AppliedBandwidth)) receiver.SetChannel(channel);
        else await receiver.Retune(hz, channel);
        ReflectChannel();
        for (int n = 0; n < 40 && receiver.AppliedChannel?.Frequency != hz; n++) await Task.Delay(50, ct);
        await Task.Delay(300, ct);
    }

    private async Task<int> CollectScanFrames(BandScanAnalyzer analyzer, int frames, CancellationToken ct)
    {
        long last = 0; int got = 0; var until = Environment.TickCount64 + 4000;
        while (got < frames && Environment.TickCount64 < until)
        {
            await Task.Delay(100, ct);
            (float[] Bins, long Center, int Rate, double Usable, long Stamp)? f; lock (frameSync) f = scanFrame;
            if (f is not { } s || s.Stamp == last || s.Center != receiver.AppliedFrequency || Environment.TickCount64 - s.Stamp > 1500) continue;
            last = s.Stamp; got++; analyzer.Add(s.Bins, s.Center, s.Rate, s.Usable);
        }
        return got;
    }

    private async Task<string> RunBandScan(string kind, bool includeUnconfirmed, bool readTvNames, int dwell, CancellationToken ct)
    {
        if (!rfMode || receiver.IsReplay || receiver.AppliedChannel is not { } start || receiver.AppliedFrequency == 0) throw new IOException("Start a live SDR receiver first.");
        if (kind != "FM" && !receiver.IsHackRf) throw new IOException("AM and TV scans need the HackRF (the RTL-SDR cannot capture a TV channel or reach AM without direct sampling).");
        if (kind == "TV" && receiver.AppliedRate < 8000000) throw new IOException("Set the HackRF to 9.6, 19.2 or 20 MS/s for a TV scan.");
        CancelSweep("band scan"); StopFolderScan("Folder scan stopped for the band scan."); StopActivity("Scanner stopped for the band scan.");
        if (trunkRadio.Running || dmrTrunkRadio.Running || lcnSurvey.Running || surveyTuneBusy) StopAllTrunk();
        surveyActive = false;
        long offset = receiver.AppliedFrequency - start.Frequency;
        double usable = Math.Min(receiver.AppliedBandwidth, receiver.AppliedRate);
        var analyzer = new BandScanAnalyzer(kind);
        var centers = BandScanAnalyzer.CaptureCenters(kind, usable);
        string scanMode = kind == "FM" ? "WFM" : kind == "AM" ? "AM" : start.Mode;
        int added = 0, unconfirmed = 0, ignored = 0; var now = DateTimeOffset.UtcNow;
        try
        {
            for (int i = 0; i < centers.Length; i++)
            {
                heardStatus.Text = $"Scanning {kind}: measuring step {i + 1} of {centers.Length}…"; scanProgress.Value = .5 * i / centers.Length;
                long listen = centers[i] - offset;
                if (kind == "AM" && centers.Length == 1 && centers[0] == 3000000) listen = 1000000; // one capture covers the AM band; listening point inside it
                await ScanTune(listen, scanMode, ct);
                await CollectScanFrames(analyzer, 4, ct);
            }
            var found = analyzer.Results(kind == "TV" ? 6 : 10);
            heardStatus.Text = $"Scanning {kind}: {found.Length} candidate{(found.Length == 1 ? "" : "s")} from {analyzer.MeasuredCount} measured channels…";
            for (int i = 0; i < found.Length; i++)
            {
                var r = found[i]; scanProgress.Value = .5 + .5 * i / Math.Max(1, found.Length); now = DateTimeOffset.UtcNow;
                if (kind == "FM")
                {
                    heardStatus.Text = $"Scanning FM: listening to {r.Channel.Tuning / 1000.0:0.0} MHz ({i + 1} of {found.Length})…";
                    await ScanTune(r.Channel.CenterHz, "WFM", ct);
                    var t0 = Environment.TickCount64; RdsState? rds = null; bool pilot = false;
                    while (Environment.TickCount64 - t0 < dwell * 1000L)
                    {
                        await Task.Delay(250, ct);
                        rds = receiver.Rds; pilot = Environment.TickCount64 - t0 > 1500 && receiver.Broadcast?.Locked == true;
                        if (rds is { Pi: not null, Groups: >= 6 } && rds.Ps.Trim().Length > 0 && Environment.TickCount64 - t0 > 2000) break;
                    }
                    bool rdsOk = rds is { Pi: not null, Groups: >= 4 };
                    bool confirmed = rdsOk || pilot;
                    if (!confirmed && !includeUnconfirmed) { ignored++; continue; }
                    int? pty = rdsOk ? Math.Clamp(rds!.Pty, 0, 31) : null; bool stereo = receiver.Broadcast?.Stereo == true;
                    var s = HeardStations.Observe(heardStations, "FM", r.Channel.Tuning, HeardStations.Rating(r.OverFloorDb, confirmed), now,
                        rdsOk ? HeardStations.RbdsCallsign(rds!.Pi!.Value) ?? "" : "", rdsOk ? rds!.Ps : "", confirmed ? HeardStations.FmInfo(pty, stereo) : "unconfirmed (energy only)");
                    if (pty != null) { s.Pty = pty; s.Stereo = stereo; HeardStations.Normalize(s); }
                    added++; if (!confirmed) unconfirmed++;
                }
                else if (kind == "AM")
                {
                    if (r.BesideStronger && !includeUnconfirmed) { ignored++; continue; }
                    HeardStations.Observe(heardStations, "AM", r.Channel.Tuning, HeardStations.Rating(r.OverFloorDb, false), now, info: r.BesideStronger ? "unconfirmed (beside a stronger station)" : "found by band scan");
                    added++; if (r.BesideStronger) unconfirmed++;
                }
                else
                {
                    string info = r.Pilot ? "ATSC 1.0 (pilot)" : "likely ATSC 3.0 (no pilot; not decodable)";
                    string name = "";
                    if (r.Pilot && readTvNames && TvRuntime.Available)
                    {
                        heardStatus.Text = $"Scanning TV: reading program names on RF {r.Channel.Tuning} ({i + 1} of {found.Length}, about 25 s)…";
                        await ScanTune(r.Channel.CenterHz, null, ct);
                        try { var names = await Television.ScanProgramNames(TimeSpan.FromSeconds(25), ct); if (names.Length > 0) { name = names[0]; if (names.Length > 1) info += " · " + string.Join(" · ", names.Skip(1).Take(4)); } }
                        catch (IOException ex) { Log($"TV name read RF {r.Channel.Tuning}: {ex.Message}"); }
                    }
                    HeardStations.Observe(heardStations, "TV", r.Channel.Tuning, HeardStations.Rating(r.OverFloorDb, r.Pilot), now, name: name, info: info);
                    added++; if (!r.Pilot) unconfirmed++;
                }
                RefreshHeard();
            }
        }
        finally
        {
            try { await ScanTune(start.Frequency, start.Mode, CancellationToken.None); if (receiver.AppliedChannel is { } back && back.Width != start.Width) receiver.SetChannel(start); ReflectChannel(); }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException) { Log("Band scan could not return to the starting frequency: " + ex.Message); }
        }
        return $"{kind} scan done: {added} station{(added == 1 ? "" : "s")} added or updated" + (unconfirmed > 0 ? $" ({unconfirmed} unconfirmed)" : "") + (ignored > 0 ? $", {ignored} unconfirmed skipped" : "") +
            $" from {analyzer.MeasuredCount} channels measured. Back on {start.Frequency / 1e6:F6} MHz." + (kind == "TV" && readTvNames && !TvRuntime.Available ? " TV names need the HDTV decoder set up first." : "");
    }
}
