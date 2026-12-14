using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace MRS;
// 0.57.0 Round 2.1 (Claude): channel-grid frequency snapping (PLAN-NEXT-ROUND.md "Channel-grid frequency snapping").
// Discovery stored the measured carrier (HackRF error + transmitter offset, sometimes the 500 Hz click snap), so Dec 13
// had 20 library entries 246-1,500 Hz off the land-mobile raster (463.900292, 451.088, 452.751 ...). Saved channels now
// snap to the band raster when the reading is within 1.5 kHz of it; otherwise they are rounded to 500 Hz and flagged for
// review (owner's rule). The measured value stays in LastObservedFrequencyHz.
internal readonly record struct GridSnap(long Hz, long MeasuredHz, int RasterHz, bool Review)
{
    internal long OffsetHz => MeasuredHz - Hz;
}

internal static class ChannelGrid
{
    internal const int Tolerance = 1500;
    internal const string ReviewTag = "Off channel grid - review";
    // Land-mobile rasters. VHF high band uses 2.5 kHz centres; 220 MHz 5 kHz; UHF 406-512, 700, 800 and 900 MHz all
    // land on 6.25 kHz centres (12.5 kHz channels with 6.25 kHz offsets, 700 MHz 6.25 kHz channels).
    private static readonly (long Low, long High, int Raster)[] Bands =
    [
        (138_000_000, 174_000_000, 2_500),
        (216_000_000, 225_000_000, 5_000),
        (406_000_000, 512_000_000, 6_250),
        (758_000_000, 806_000_000, 6_250),
        (806_000_000, 870_000_000, 6_250),
        (896_000_000, 941_000_000, 6_250),
    ];

    internal static int? Raster(long hz) { foreach (var b in Bands) if (hz >= b.Low && hz < b.High) return b.Raster; return null; }

    internal static GridSnap Snap(long hz)
    {
        if (Raster(hz) is int raster)
        {
            long nearest = (long)Math.Round(hz / (double)raster, MidpointRounding.AwayFromZero) * raster;
            if (Math.Abs(nearest - hz) <= Tolerance) return new(nearest, hz, raster, false);
        }
        long rounded = (long)Math.Round(hz / 500.0, MidpointRounding.AwayFromZero) * 500;
        return new(rounded, hz, 500, true);
    }

    // Migration only moves a value that lies within 1.5 kHz of a known band raster. Anything else is left alone so a
    // library entry and the discovery evidence that refers to it always change together (or not at all).
    internal static long Migrate(long hz) { var s = Snap(hz); return s.Review ? hz : s.Hz; }

    internal static string RenameFrequency(string name, long before, long after)
    {
        if (before == after || name.Length == 0) return name;
        foreach (var format in new[] { "0.000000", "0.0000", "0.000" })
        {
            string old = (before / 1e6m).ToString(format, CultureInfo.InvariantCulture);
            int at = name.IndexOf(old, StringComparison.Ordinal);
            if (at < 0) continue;
            // Avoid replacing inside a longer number.
            bool digitAfter = at + old.Length < name.Length && char.IsDigit(name[at + old.Length]);
            if (digitAfter) continue;
            return name[..at] + (after / 1e6m).ToString(format, CultureInfo.InvariantCulture) + name[(at + old.Length)..];
        }
        return name;
    }

    internal const string Marker = "channel-grid-migration-0570.done";

    // One-time migration of the frequency library and every LCN discovery file together, with backups. Returns log lines.
    internal static List<string> MigrateOnce(string folder)
    {
        var log = new List<string>();
        string marker = Path.Combine(folder, Marker);
        if (File.Exists(marker)) return log;
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string library = Path.Combine(folder, "frequencies.json");
        if (File.Exists(library))
        {
            var root = JsonNode.Parse(File.ReadAllText(library)) as JsonObject ?? throw new IOException("Frequency library is not a JSON object");
            int moved = MigrateLibrary(root, log);
            if (moved > 0)
            {
                File.Copy(library, library + ".before-channel-grid-" + stamp + ".bak");
                WriteAtomic(library, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                log.Insert(0, $"Channel grid: moved {moved} library entr{(moved == 1 ? "y" : "ies")} onto the land-mobile raster (backup frequencies.json.before-channel-grid-{stamp}.bak).");
            }
        }
        var discoveryFolders = new List<string> { Path.Combine(folder, "lcn-discovery"), Path.Combine(folder, "ReceiverB", "lcn-discovery") };
        if (Directory.Exists(Path.Combine(folder, "Receivers"))) discoveryFolders.AddRange(Directory.GetDirectories(Path.Combine(folder, "Receivers")).Select(d => Path.Combine(d, "lcn-discovery")));
        foreach (string discovery in discoveryFolders.Where(Directory.Exists))
            foreach (var file in Directory.GetFiles(discovery, "*.json"))
            {
                var doc = JsonSerializer.Deserialize<SurveyDocument>(File.ReadAllText(file));
                if (doc == null || !MigrateSurvey(doc)) continue;
                File.Copy(file, file + ".before-channel-grid-" + stamp + ".bak");
                WriteAtomic(file, JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }));
                log.Add($"Channel grid: updated LCN discovery file {Path.GetFileName(file)} ({doc.Scope}).");
            }
        File.WriteAllText(marker, DateTimeOffset.UtcNow.ToString("O"));
        return log;
    }

    internal static int MigrateLibrary(JsonObject root, List<string> log)
    {
        if (root["Items"] is not JsonArray items) return 0;
        int moved = 0;
        foreach (var node in items.OfType<JsonObject>())
        {
            if (node["IsFolder"]?.GetValue<bool>() == true || node["FrequencyHz"] is not JsonValue fv) continue;
            // Only channels MRS saved from discovery/site saving; hand-entered entries are left exactly as typed.
            string scope = node["SiteScope"]?.GetValue<string>() ?? "", evidence = node["EvidenceStatus"]?.GetValue<string>() ?? "", tags = node["Tags"]?.GetValue<string>() ?? "";
            if (scope.Length == 0 && evidence.Length == 0 && !tags.Contains("discovery", StringComparison.OrdinalIgnoreCase)) continue;
            long hz = fv.GetValue<long>(), next = Migrate(hz);
            if (next == hz) continue;
            node["FrequencyHz"] = next;
            node["OriginalFrequencyHz"] ??= hz;
            if (node["LastObservedFrequencyHz"] is null) node["LastObservedFrequencyHz"] = hz;
            string name = node["Name"]?.GetValue<string>() ?? "";
            node["Name"] = RenameFrequency(name, hz, next);
            log.Add($"  {hz / 1e6:F6} -> {next / 1e6:F6} MHz  {name}");
            moved++;
        }
        return moved;
    }

    internal static bool MigrateSurvey(SurveyDocument d)
    {
        bool changed = false;
        long M(long hz) { long n = hz > 0 ? Migrate(hz) : hz; if (n != hz) changed = true; return n; }
        string K(string key) { int c = key.LastIndexOf(':'); return c > 0 && long.TryParse(key[(c + 1)..], out long hz) ? key[..(c + 1)] + M(hz).ToString(CultureInfo.InvariantCulture) : key; }
        d.ControlHz = M(d.ControlHz);
        d.Frequencies = d.Frequencies.Select(M).Distinct().ToArray();
        d.Excluded = d.Excluded.Select(M).Distinct().ToArray();
        d.Evidence = d.Evidence.Select(e => e with { Hz = M(e.Hz) }).ToList();
        d.Roles = d.Roles.GroupBy(p => M(p.Key)).ToDictionary(g => g.Key, g => string.Join("; ", g.Select(p => p.Value).Distinct()));
        d.Rejected = d.Rejected.ToDictionary(p => p.Key, p => M(p.Value));
        d.Suggested = d.Suggested.ToDictionary(p => p.Key, p => M(p.Value));
        d.Tries = d.Tries.GroupBy(p => K(p.Key)).ToDictionary(g => g.Key, g => g.Sum(p => p.Value));
        d.Silent = d.Silent.GroupBy(p => K(p.Key)).ToDictionary(g => g.Key, g => g.Sum(p => p.Value));
        return changed;
    }

    private static void WriteAtomic(string path, string text) { File.WriteAllText(path + ".tmp", text); File.Move(path + ".tmp", path, true); }
}

public partial class MainWindow
{
    private static readonly object channelGridLock = new();
    private void RunChannelGridMigration()
    {
        List<string> lines;
        try { lock (channelGridLock) lines = ChannelGrid.MigrateOnce(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MRS")); }
        catch (Exception ex) { lines = ["Channel grid migration skipped: " + ex.Message]; }
        foreach (var line in lines) Log(line);
    }
}
