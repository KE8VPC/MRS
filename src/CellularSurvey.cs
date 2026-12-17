using System.Globalization;
using System.Windows;
using System.Windows.Media;
namespace MRS;

// 0.60.0 (owner, Dec 16): the survey listed 0.5 kHz spurs and missed a 10 MHz LTE/NR downlink (880-890 MHz) because it
// thresholded single FFT bins. Wideband carriers spread their power over thousands of bins, so the survey now takes the
// MEDIAN of each 100 kHz slice (a narrow spur does not move a median; a carrier lifts every bin), finds the floor from the
// quietest slices, merges neighbouring slices into carriers and counts narrow spikes separately. Energy only: no cell,
// operator or phone identity is decoded (downlink-only policy).
internal sealed record CellularCarrier(double LowHz, double HighHz, double LevelDb, double OverFloorDb, DateTimeOffset FirstSeen, DateTimeOffset LastSeen)
{
    internal double WidthHz => HighHz - LowHz;
    internal double CenterHz => (LowHz + HighHz) / 2;
    public string Range => string.Create(CultureInfo.InvariantCulture, $"{LowHz / 1e6:F1}–{HighHz / 1e6:F1} MHz");
    public string Width => string.Create(CultureInfo.InvariantCulture, $"{WidthHz / 1e6:0.0} MHz");
    public string Level => string.Create(CultureInfo.InvariantCulture, $"{LevelDb:0} dB");
    public string OverFloor => string.Create(CultureInfo.InvariantCulture, $"+{OverFloorDb:0} dB");
    public string First => FirstSeen.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string Last => LastSeen.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
}

internal sealed class CellularBandMap
{
    internal const double SliceHz = 100000, SpurMaxHz = 25000;
    internal const int HistoryRows = 48;
    internal CellularBand Band { get; }
    internal double LowHz => Band.LowMHz * 1e6;
    internal double HighHz => Band.HighMHz * 1e6;
    internal int Slices { get; }
    internal double[] Level { get; }
    private readonly DateTimeOffset[] measured;
    private readonly HashSet<long> spurKhz = [];
    private readonly List<bool[]> history = [];
    private List<CellularCarrier> carriers = [];
    internal IReadOnlyList<bool[]> History => history;
    internal int SpurCount => spurKhz.Count;
    internal double Floor { get; private set; } = double.NaN;
    internal double MarginDb { get; set; } = 8;
    internal IReadOnlyList<CellularCarrier> Carriers => carriers;
    internal CellularBandMap(CellularBand band)
    {
        Band = band; Slices = Math.Max(1, (int)Math.Round((band.HighMHz - band.LowMHz) * 1e6 / SliceHz));
        Level = Enumerable.Repeat(double.NaN, Slices).ToArray(); measured = new DateTimeOffset[Slices];
    }
    internal double SliceLow(int s) => LowHz + s * SliceHz;
    internal bool Measured(int s) => !double.IsNaN(Level[s]);
    internal double Coverage => Level.Count(v => !double.IsNaN(v)) / (double)Slices;

    /// <summary>Adds one live spectrum snapshot. Returns false when the capture does not overlap the band.</summary>
    internal bool Update(float[] bins, long center, int rate, double usable, DateTimeOffset now)
    {
        if (bins.Length < 16 || rate <= 0 || usable <= 0) return false;
        double step = (double)rate / bins.Length, origin = center - rate / 2.0, half = Math.Min(usable, rate) / 2;
        double capLow = center - half, capHigh = center + half;
        int dc = bins.Length / 2;
        bool any = false;
        var values = new List<float>(512);
        var sliceMedianAtBin = new float[bins.Length];
        Array.Fill(sliceMedianAtBin, float.NaN);
        for (int s = 0; s < Slices; s++)
        {
            double sLow = SliceLow(s), sHigh = sLow + SliceHz;
            if (sLow < capLow || sHigh > capHigh) continue;
            int a = Math.Clamp((int)Math.Ceiling((sLow - origin) / step), 0, bins.Length), b = Math.Clamp((int)Math.Ceiling((sHigh - origin) / step), 0, bins.Length); // contiguous: every bin belongs to one slice
            values.Clear();
            for (int n = a; n < b; n++) if (Math.Abs(n - dc) > 2 && float.IsFinite(bins[n])) values.Add(bins[n]);
            if (values.Count < 3) continue;
            values.Sort();
            float median = values[values.Count / 2];
            for (int n = a; n < b; n++) sliceMedianAtBin[n] = median;
            Level[s] = median; measured[s] = now; any = true;
        }
        if (!any) return false;
        Recalculate(now);
        // Narrow spikes: runs of bins well above their slice median that are narrower than 25 kHz (spurs, clock harmonics).
        double threshold = MarginDb + 6;
        int start = -1;
        for (int n = 0; n <= bins.Length; n++)
        {
            bool hot = n < bins.Length && Math.Abs(n - dc) > 2 && float.IsFinite(bins[n]) && float.IsFinite(sliceMedianAtBin[n]) && bins[n] - sliceMedianAtBin[n] >= threshold;
            if (hot) { if (start < 0) start = n; continue; }
            if (start < 0) continue;
            double low = origin + (start - .5) * step, high = origin + (n - .5) * step;
            if (high - low <= SpurMaxHz && low >= LowHz && high <= HighHz && !carriers.Any(c => (low + high) / 2 >= c.LowHz && (low + high) / 2 <= c.HighHz) && spurKhz.Count < 512)
                spurKhz.Add((long)Math.Round((low + high) / 2000));
            start = -1;
        }
        return true;
    }

    private void Recalculate(DateTimeOffset now)
    {
        var known = Level.Where(v => !double.IsNaN(v)).Order().ToArray();
        if (known.Length < 3) return;
        Floor = known[(int)((known.Length - 1) * .2)];
        double above = Floor + MarginDb;
        var found = new List<(int A, int B)>();
        int start = -1, lastHot = -1;
        for (int s = 0; s <= Slices; s++)
        {
            bool hot = s < Slices && Measured(s) && Level[s] >= above;
            if (hot) { if (start < 0) start = s; lastHot = s; continue; }
            // Bridge gaps of up to two slices (200 kHz) inside one carrier (pilots, guard notches).
            if (start >= 0 && (s == Slices || s - lastHot > 2)) { found.Add((start, lastHot)); start = -1; }
        }
        var next = new List<CellularCarrier>();
        foreach (var (a, b) in found)
        {
            double low = SliceLow(a), high = SliceLow(b) + SliceHz;
            double linear = 0; int count = 0;
            for (int s = a; s <= b; s++) if (Measured(s)) { linear += Math.Pow(10, Level[s] / 10); count++; }
            double level = 10 * Math.Log10(linear / Math.Max(1, count));
            var previous = carriers.FirstOrDefault(c => c.LowHz < high && c.HighHz > low);
            next.Add(new(low, high, level, level - Floor, previous?.FirstSeen ?? now, now));
        }
        // Slices outside the current capture keep their last level, so a sweep shows the whole band; LastSeen tells when.
        foreach (var c in next.ToArray())
        {
            var newest = Enumerable.Range(0, Slices).Where(s => SliceLow(s) >= c.LowHz && SliceLow(s) < c.HighHz && Measured(s)).Select(s => measured[s]).DefaultIfEmpty(now).Max();
            next[next.IndexOf(c)] = c with { LastSeen = newest };
        }
        carriers = next.OrderBy(c => c.LowHz).ToList();
        var row = new bool[Slices];
        for (int s = 0; s < Slices; s++) row[s] = Measured(s) && Level[s] >= above;
        history.Insert(0, row);
        if (history.Count > HistoryRows) history.RemoveAt(history.Count - 1);
    }

    /// <summary>Capture centres that step a band wider than one capture (about 10% overlap).</summary>
    internal static long[] SweepCenters(CellularBand band, double usable)
    {
        double low = band.LowMHz * 1e6, high = band.HighMHz * 1e6, width = usable * .9;
        if (width <= 0) return [];
        if (high - low <= width) return [(long)Math.Round((low + high) / 2 / 1000) * 1000];
        var list = new List<long>();
        for (double c = low + width / 2; ; c += width)
        {
            double centre = Math.Min(c, high - width / 2);
            list.Add((long)Math.Round(centre / 1000) * 1000);
            if (centre >= high - width / 2) break;
        }
        return list.Distinct().ToArray();
    }

    internal string Csv()
    {
        var lines = new List<string> { "band,start_mhz,end_mhz,width_mhz,level_db,over_floor_db,first_seen_utc,last_seen_utc" };
        foreach (var c in carriers)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"\"{Band.Name}\",{c.LowHz / 1e6:F3},{c.HighHz / 1e6:F3},{c.WidthHz / 1e6:F3},{c.LevelDb:F1},{c.OverFloorDb:F1},{c.FirstSeen.UtcDateTime:O},{c.LastSeen.UtcDateTime:O}"));
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }
}

/// <summary>Band bar graph: averaged level per 100 kHz slice, floor and threshold lines, carriers shaded with their width,
/// uncaptured parts greyed, and an occupancy history strip underneath (newest row at the top).</summary>
internal sealed class CellularBandGraph : FrameworkElement
{
    private CellularBandMap? map;
    private static readonly Brush Back = ClaudeTheme.Hex("#0B1118"), Grid = ClaudeTheme.Hex("#1E2A38"), Unmeasured = ClaudeTheme.Hex("#1A222C"),
        Carrier = ClaudeTheme.Hex("#1D9E75"), CarrierText = ClaudeTheme.Hex("#E1F5EE"), Line = ClaudeTheme.Hex("#5DA9F0"), Label = ClaudeTheme.Hex("#9EB1C9"),
        HistoryHot = ClaudeTheme.Hex("#1D9E75"), HistoryCold = ClaudeTheme.Hex("#111922");
    private static readonly Pen FloorPen = new(ClaudeTheme.Hex("#878787"), 1), ThresholdPen = new(ClaudeTheme.Hex("#66DEBA"), 1) { DashStyle = new DashStyle([4, 3], 0) },
        LinePen = new(ClaudeTheme.Hex("#5DA9F0"), 1.5), GridPen = new(ClaudeTheme.Hex("#1E2A38"), 1);
    static CellularBandGraph() { FloorPen.Freeze(); ThresholdPen.Freeze(); LinePen.Freeze(); GridPen.Freeze(); }
    internal CellularBandGraph() { Height = 300; MinWidth = 400; SnapsToDevicePixels = true; }
    internal void Show(CellularBandMap? value) { map = value; InvalidateVisual(); }

    private FormattedText Text(string text, double size, Brush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Back, null, new Rect(0, 0, w, h));
        if (map == null || w < 100) { dc.DrawText(Text("Start the survey to draw the band.", 13, Label), new Point(12, 12)); return; }
        const double left = 48, right = 10, top = 10, historyHeight = 48, axis = 20;
        double plotBottom = h - historyHeight - axis - 14, plotW = w - left - right, plotH = plotBottom - top;
        if (plotW < 50 || plotH < 50) return;
        var known = map.Level.Where(v => !double.IsNaN(v)).ToArray();
        double floor = double.IsNaN(map.Floor) ? -80 : map.Floor;
        double yMin = Math.Floor((floor - 10) / 5) * 5, yMax = Math.Max(yMin + 20, Math.Ceiling(((known.Length > 0 ? known.Max() : floor + 20) + 6) / 5) * 5);
        double X(double hz) => left + (hz - map.LowHz) / (map.HighHz - map.LowHz) * plotW;
        double Y(double db) => top + (1 - (Math.Clamp(db, yMin, yMax) - yMin) / (yMax - yMin)) * plotH;
        dc.DrawRectangle(null, GridPen, new Rect(left, top, plotW, plotH));
        for (double db = yMin; db <= yMax; db += 10)
        {
            dc.DrawLine(GridPen, new Point(left, Y(db)), new Point(left + plotW, Y(db)));
            var t = Text($"{db:0}", 10, Label); dc.DrawText(t, new Point(left - t.Width - 4, Y(db) - t.Height / 2));
        }
        double sliceW = plotW / map.Slices;
        for (int s = 0; s < map.Slices; s++)
            if (!map.Measured(s)) dc.DrawRectangle(Unmeasured, null, new Rect(left + s * sliceW, top, Math.Max(1, sliceW), plotH));
        foreach (var c in map.Carriers)
        {
            var r = new Rect(X(c.LowHz), Y(c.LevelDb), Math.Max(2, X(c.HighHz) - X(c.LowHz)), plotBottom - Y(c.LevelDb));
            dc.PushOpacity(.55); dc.DrawRectangle(Carrier, null, r); dc.Pop();
            var label = Text($"{c.WidthHz / 1e6:0.0} MHz", 11, CarrierText);
            if (label.Width < r.Width + 30) dc.DrawText(label, new Point(r.X + r.Width / 2 - label.Width / 2, Math.Max(top + 2, r.Y - label.Height - 2)));
        }
        if (!double.IsNaN(map.Floor))
        {
            dc.DrawLine(FloorPen, new Point(left, Y(map.Floor)), new Point(left + plotW, Y(map.Floor)));
            dc.DrawLine(ThresholdPen, new Point(left, Y(map.Floor + map.MarginDb)), new Point(left + plotW, Y(map.Floor + map.MarginDb)));
            dc.DrawText(Text("floor", 10, Label), new Point(left + 4, Y(map.Floor) + 1));
            dc.DrawText(Text("threshold", 10, Label), new Point(left + 4, Y(map.Floor + map.MarginDb) - 13));
        }
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            bool open = false;
            for (int s = 0; s < map.Slices; s++)
            {
                if (!map.Measured(s)) { open = false; continue; }
                var p = new Point(left + (s + .5) * sliceW, Y(map.Level[s]));
                if (!open) { g.BeginFigure(p, false, false); open = true; } else g.LineTo(p, true, false);
            }
        }
        geometry.Freeze(); dc.DrawGeometry(null, LinePen, geometry);
        // Axis labels: band edges and quarters.
        for (int i = 0; i <= 4; i++)
        {
            double hz = map.LowHz + (map.HighHz - map.LowHz) * i / 4;
            var t = Text($"{hz / 1e6:0.#}", 10, Label);
            dc.DrawText(t, new Point(Math.Clamp(X(hz) - t.Width / 2, 0, w - t.Width), plotBottom + 3));
        }
        // History strip: one row per update, newest on top.
        double hTop = plotBottom + axis + 10, rowH = historyHeight / CellularBandMap.HistoryRows;
        dc.DrawRectangle(HistoryCold, null, new Rect(left, hTop, plotW, historyHeight));
        for (int r = 0; r < map.History.Count; r++)
        {
            var row = map.History[r];
            int s = 0;
            while (s < row.Length)
            {
                if (!row[s]) { s++; continue; }
                int e = s; while (e < row.Length && row[e]) e++;
                dc.DrawRectangle(HistoryHot, null, new Rect(left + s * sliceW, hTop + r * rowH, (e - s) * sliceW, Math.Max(1, rowH)));
                s = e;
            }
        }
        var hl = Text("history", 10, Label); dc.DrawText(hl, new Point(left - hl.Width - 4, hTop + historyHeight / 2 - hl.Height / 2));
    }
}
