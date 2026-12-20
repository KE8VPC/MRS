using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MRS;

// 0.58.0 (owner notes Dec 15): one row per HOT/EOT unit, kept across sessions so units that keep coming back
// (the local delivery on the town spurs) stand out. Counts, passes and days are automatic; Notes are the user's
// (manifest info, observations) and follow the unit to every pass. Saved to %LOCALAPPDATA%\MRS\rail-units.json.
public sealed class RailUnitEntry
{
    public int Unit { get; set; }
    public bool Hot { get; set; }
    public bool Eot { get; set; }
    public long Count { get; set; }
    public int Passes { get; set; }
    public int Days { get; set; }
    public string LastDay { get; set; } = "";
    public DateTimeOffset First { get; set; }
    public DateTimeOffset Last { get; set; }
    public DateTimeOffset? LastHot { get; set; }
    public DateTimeOffset? LastEot { get; set; }
    public int? Psig { get; set; }
    public int? Motion { get; set; }
    // 0.59.0: per pass (reset when a new pass starts): highest/lowest EOT pressure and whether it reported "not moving".
    public int? PassMaxPsig { get; set; }
    public int? PassMinPsig { get; set; }
    public bool PassStopped { get; set; }
    private bool alert;
    public bool Alert { get => alert; set { if (alert == value) return; alert = value; RailUnits.NotesEdited(); } }
    private string notes = "";
    public string Notes { get => notes; set { string v = (value ?? "").Trim(); if (v.Length > RailUnits.NotesMax) v = v[..RailUnits.NotesMax]; if (v == notes) return; notes = v; RailUnits.NotesEdited(); } }
    [JsonIgnore] public string Type => Hot && Eot ? "HOT+EOT" : Hot ? "HOT" : "EOT";
    [JsonIgnore] public DateTime FirstLocal => First.LocalDateTime;
    [JsonIgnore] public DateTime LastLocal => Last.LocalDateTime;
    [JsonIgnore] public string LastUtc => Last.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "Z";
    // 0.59.0 markers (owner, Dec 16; thresholds from 49 CFR 232): amber = brakes applied (5+ psi fall in the pass),
    // red = below 50 psi (possible emergency application or air loss); Moving amber = stopped at least once this pass.
    [JsonIgnore] public string PsigText => Psig is int p ? (PassMinPsig is int lo && PassMaxPsig is int hi && hi - lo >= 5 ? $"{p} (low {lo})" : p.ToString(CultureInfo.InvariantCulture)) : "";
    [JsonIgnore] public string PsigLevel => PassMinPsig is int lo && lo < 50 ? "red" : PassMaxPsig is int hi && PassMinPsig is int l2 && hi - l2 >= 5 ? "amber" : "";
    [JsonIgnore] public string PsigTip => PsigLevel switch
    {
        "red" => "Rear brake pipe pressure fell below 50 psi this pass: possible emergency application or air loss (also seen on a deliberate emergency stop). EOT accuracy is +/-3 psi and only some frames are heard.",
        "amber" => "Brakes applied this pass: rear pressure fell 5 psi or more below the pass high.",
        _ => "Rear brake pipe pressure from the EOT (normal road service is about 75-90 psi at the rear)."
    };
    [JsonIgnore] public string Moving => (Motion switch { 1 => "yes", 0 => "no", _ => "" }) + (PassStopped ? " ●" : "");
    [JsonIgnore] public string MovingLevel => PassStopped ? "amber" : "";
    [JsonIgnore] public string MovingTip => PassStopped ? "Stopped at least once during this pass." : "EOT motion flag (latest).";
    [JsonIgnore] public string CountTip => $"{Count} frame{(Count == 1 ? "" : "s")} heard in total";
}

internal static partial class RailUnitsStore
{
    internal static string DefaultFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MRS", "rail-units.json");
    internal static RailUnitEntry[] Read(string file)
    {
        if (!File.Exists(file)) return [];
        if (new FileInfo(file).Length > 32_000_000) throw new IOException("rail-units.json is too large");
        return (JsonSerializer.Deserialize<RailUnitEntry?[]>(File.ReadAllText(file)) ?? []).OfType<RailUnitEntry>().Where(e => e.Unit is > 0 and <= 131071).ToArray();
    }
    internal static void Write(string file, RailUnitEntry[] entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(file + ".tmp", file, true);
    }
}

// 0.58.0: HOT -> (optional DPU) -> EOT auto-tune rotation for one receiver. Pure state machine (times in ms) so it
// can be tested; the window tunes whenever Step returns a new stage.
internal sealed class RailAutoCycle
{
    internal enum Stage { Hot, Dpu, Eot }
    internal const long HotHz = 452937500, EotHz = 457937500;
    internal Stage Current { get; private set; } = Stage.Hot;
    internal long StageStart { get; private set; }
    internal long EotMs { get; set; } = 10 * 60_000;
    internal long DpuMs { get; set; } = 30_000;
    internal bool UseDpu { get; set; }
    internal long DpuHz { get; set; } = 452925000;
    internal long Hz(Stage s) => s switch { Stage.Hot => HotHz, Stage.Eot => EotHz, _ => DpuHz };
    // 0.63.0 (owner, Dec 20): stay on HOT this long after the first HOT frame (catches repeats / a second train), 0 = switch at once.
    internal long HotDwellMs { get; set; }
    private long firstHot;
    internal void Start(long now) { Current = Stage.Hot; StageStart = now; firstHot = 0; }
    // lastHot / lastEot: tick of the newest decoded HOT / EOT frame (0 = none).
    internal Stage? Step(long now, long lastHot, long lastEot)
    {
        switch (Current)
        {
            case Stage.Hot when lastHot > StageStart:
                if (firstHot == 0) firstHot = now;
                return now - firstHot >= HotDwellMs ? Go(UseDpu ? Stage.Dpu : Stage.Eot, now) : null;
            case Stage.Dpu when now - StageStart >= DpuMs: return Go(Stage.Eot, now);
            case Stage.Eot when now - Math.Max(StageStart, lastEot) >= EotMs: return Go(Stage.Hot, now);
        }
        return null;
    }
    private Stage Go(Stage s, long now) { Current = s; StageStart = now; firstHot = 0; return s; }
    internal string Describe(long now, long lastEot) => Current switch
    {
        Stage.Hot => "Auto: on HOT, waiting for a HOT",
        Stage.Dpu => $"Auto: DPU {DpuHz / 1e6:F6} (listen only, no decoder yet), {Math.Max(0, (DpuMs - (now - StageStart)) / 1000)} s left",
        _ => $"Auto: on EOT, back to HOT after {EotMs / 60000.0:0.#} min without EOT ({Math.Max(0, (EotMs - (now - Math.Max(StageStart, lastEot))) / 1000)} s left)"
    };
}

internal static class RailUnitTests
{
    internal static void Run(Action<bool, string> check)
    {
        string file = Path.Combine(Path.GetTempPath(), "mrs-rail-units-" + Guid.NewGuid().ToString("N") + ".json");
        var t0 = new DateTimeOffset(2026, 12, 15, 14, 14, 36, TimeSpan.Zero);
        try
        {
            RailUnits.Attach(null); RailUnits.Clear(); RailUnits.Attach(file);
            RailUnits.ObserveHot(5394, t0); RailUnits.ObserveHot(5394, t0.AddMinutes(1)); RailUnits.ObserveEot(5394, t0.AddMinutes(2), 87, 1);
            RailUnits.ObserveHot(5394, t0.AddHours(3)); RailUnits.ObserveHot(5394, t0.AddDays(1)); RailUnits.ObserveHot(4017, t0.AddMinutes(30));
            RailUnits.ObserveHot(9999, t0, record: false);
            var u = RailUnits.Units().Single(x => x.Unit == 5394);
            check(u.Type == "HOT+EOT" && u.Count == 5 && u.Passes == 3 && u.Days == 2 && u.Psig == 87 && u.Moving == "yes" && u.LastEot == t0.AddMinutes(2) && u.LastHot == t0.AddDays(1),
                "Rail unit history counts frames, passes (10 min gap) and days, and keeps HOT/EOT last times and pressure");
            check(!RailUnits.Units().Any(x => x.Unit == 9999), "Replayed HOT/EOT frames are not added to the saved unit history");
            u.Notes = "LDL, 12 cars, north spur"; RailUnits.SaveUnits();
            RailUnits.Attach(null); RailUnits.Clear(); RailUnits.Attach(file);
            var back = RailUnits.Units().SingleOrDefault(x => x.Unit == 5394);
            check(back is { Notes: "LDL, 12 cars, north spur", Passes: 3 } && RailUnits.Units().Length == 2, "Rail unit history and notes survive a restart");
            var cycle = new RailAutoCycle { EotMs = 60_000 }; cycle.Start(1000);
            bool waits = cycle.Step(5000, 0, 0) == null;
            var toEot = cycle.Step(6000, 5500, 0);
            bool stays = cycle.Step(50_000, 5500, 40_000) == null && cycle.Step(99_000, 5500, 40_000) == null;
            var back2 = cycle.Step(100_001, 5500, 40_000);
            var dpu = new RailAutoCycle { UseDpu = true, DpuMs = 30_000 }; dpu.Start(0);
            check(waits && toEot == RailAutoCycle.Stage.Eot && stays && back2 == RailAutoCycle.Stage.Hot && dpu.Step(10, 5, 0) == RailAutoCycle.Stage.Dpu && dpu.Step(20_000, 5, 0) == null && dpu.Step(30_010, 5, 0) == RailAutoCycle.Stage.Eot,
                "Auto-tune waits on HOT, goes HOT -> (DPU) -> EOT, stays while EOT is heard and returns to HOT after the EOT time with no EOT");
        }
        finally { RailUnits.Attach(null); RailUnits.Clear(); try { File.Delete(file); File.Delete(file + ".tmp"); } catch (IOException) { } }
    }
}
