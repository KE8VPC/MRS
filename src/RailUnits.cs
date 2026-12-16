using System.Globalization;
namespace MRS;
// One row per EOT unit per pass (a pass ends after 10 minutes without that unit). Shown in the Railroad tab.
internal sealed record RailMovement(int Unit, DateTimeOffset First, DateTimeOffset Last, int EotFrames, int Corrected,
    int? MinPsig, int? MaxPsig, int? Motion, int HotFrames, DateTimeOffset? EotLast = null, DateTimeOffset? HotLast = null)
{
    public string Eot => Unit.ToString(CultureInfo.InvariantCulture);
    public string FirstUtc => First.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string LastUtc => Last.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string Duration => $"{(Last - First).TotalMinutes:F1} min";
    public string Frames => $"{EotFrames} EOT ({Corrected} corrected) · {HotFrames} HOT";
    public string Psig => MinPsig is int lo && MaxPsig is int hi ? (lo == hi ? $"{lo}" : $"{lo}-{hi}") : "";
    public string Moving => Motion switch { 1 => "yes", 0 => "no", _ => "" };
    public string Note => EotFrames == 0 ? "HOT addressing this EOT; no EOT reply heard" : HotFrames == 0 ? "EOT only" : "HOT and EOT";
}

// 0.56.0 Round 1.4/1.5 (Claude): HOT/EOT cross-reference by EOT unit ID (unit = train), shared by every receiver
// window so one receiver on 452.9375 (HOT) and another on 457.9375 (EOT) are linked. A HOT carries the
// addressed EOT's unit ID, not a locomotive ID; several HOTs with one unit are one train, and a HOT whose unit
// never answers is "addressing an EOT not heard" (second locomotive or a stale arm), not a separate train.
internal static class RailUnits
{
    private static readonly object sync = new();
    private static readonly Dictionary<int, DateTimeOffset> hot = [], eot = [];
    private static readonly List<RailMovement> movements = [];
    internal static readonly TimeSpan Exchange = TimeSpan.FromSeconds(10), Pass = TimeSpan.FromMinutes(10), KnownFor = TimeSpan.FromMinutes(30);

    internal static string ObserveHot(int unit, DateTimeOffset now, bool record = true)
    {
        lock (sync)
        {
            Remember(hot, unit, now);
            if (record) Touch(unit, now, true, null, null);
            Update(unit, now, m => m with { HotFrames = m.HotFrames + 1, HotLast = now > (m.HotLast ?? now) ? now : m.HotLast ?? now });
            return eot.TryGetValue(unit, out var heard)
                ? $" · EOT {unit} last heard {heard.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}Z"
                : " · no EOT reply yet";
        }
    }

    internal static string ObserveEot(int unit, DateTimeOffset now, int? psig = null, int? motion = null, int corrected = 0, bool record = true)
    {
        lock (sync)
        {
            Remember(eot, unit, now);
            if (record) Touch(unit, now, false, psig, motion);
            Update(unit, now, m => m with
            {
                EotFrames = m.EotFrames + 1, EotLast = now > (m.EotLast ?? now) ? now : m.EotLast ?? now, Corrected = m.Corrected + (corrected > 0 ? 1 : 0),
                MinPsig = psig is int p ? Math.Min(m.MinPsig ?? p, p) : m.MinPsig,
                MaxPsig = psig is int q ? Math.Max(m.MaxPsig ?? q, q) : m.MaxPsig,
                Motion = motion ?? m.Motion
            });
            return hot.TryGetValue(unit, out var asked) && now - asked <= Exchange && now >= asked
                ? $" · HOT/EOT exchange (HOT {(now - asked).TotalSeconds:F1} s earlier)"
                : "";
        }
    }

    // Heard as EOT or HOT within the last 30 minutes (used to accept 2-3 bit EOT corrections seen on one clock phase).
    internal static bool Known(int unit, DateTimeOffset now)
    {
        lock (sync) return eot.TryGetValue(unit, out var e) && now - e <= KnownFor || hot.TryGetValue(unit, out var h) && now - h <= KnownFor;
    }

    internal static RailMovement[] Movements() { lock (sync) return movements.OrderByDescending(m => m.Last).ToArray(); }
    internal static int Version { get; private set; }

    internal static void Clear() { lock (sync) { hot.Clear(); eot.Clear(); movements.Clear(); if (unitFile == null) units.Clear(); Version++; UnitsVersion++; } }

    // 0.58.0: per-unit history kept across sessions (RailUnitBook.cs).
    internal const int NotesMax = 500, MaxUnits = 20000;
    private static readonly Dictionary<int, RailUnitEntry> units = [];
    private static string? unitFile; private static bool unitsDirty, unitsBlocked;
    internal static int UnitsVersion { get; private set; }
    internal static string UnitsError { get; private set; } = "";
    internal static RailUnitEntry[] Units() { lock (sync) return units.Values.ToArray(); }
    internal static void NotesEdited() { lock (sync) { unitsDirty = unitFile != null; } }
    // Switch the history file (null = in-memory only). Saves the previous file first.
    internal static void Attach(string? file)
    {
        SaveUnits();
        lock (sync)
        {
            unitFile = file; unitsBlocked = false; UnitsError = ""; units.Clear(); UnitsVersion++;
            if (file == null) return;
            try { foreach (var e in RailUnitsStore.Read(file)) units[e.Unit] = e; unitsDirty = false; }
            catch (Exception ex) { unitsBlocked = true; UnitsError = "Rail unit history left unchanged: " + ex.Message + DamagedFiles.Note(DamagedFiles.Preserve(file)); }
        }
    }
    internal static void SaveUnits()
    {
        lock (sync)
        {
            if (!unitsDirty || unitFile == null || unitsBlocked) return;
            try { RailUnitsStore.Write(unitFile, units.Values.OrderBy(u => u.Unit).ToArray()); unitsDirty = false; }
            catch (Exception ex) { UnitsError = "Rail unit history could not be saved: " + ex.Message; }
        }
    }
    private static void Touch(int unit, DateTimeOffset now, bool isHot, int? psig, int? motion)
    {
        if (!units.TryGetValue(unit, out var e)) { if (units.Count >= MaxUnits) return; e = new() { Unit = unit, First = now, Last = now }; units[unit] = e; }
        if (e.Count == 0 || now - e.Last > Pass) { e.Passes++; e.PassMaxPsig = null; e.PassMinPsig = null; e.PassStopped = false; }
        string day = now.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (day != e.LastDay) { e.Days++; e.LastDay = day; }
        e.Count++; if (now > e.Last) e.Last = now; if (now < e.First) e.First = now;
        if (isHot) { e.Hot = true; if (e.LastHot is not { } h || now > h) e.LastHot = now; }
        else { e.Eot = true; if (e.LastEot is not { } t || now > t) e.LastEot = now; if (psig.HasValue) e.Psig = psig; if (motion.HasValue) e.Motion = motion;
            if (psig is int p) { e.PassMaxPsig = Math.Max(e.PassMaxPsig ?? p, p); e.PassMinPsig = Math.Min(e.PassMinPsig ?? p, p); }
            if (motion == 0) e.PassStopped = true; }
        unitsDirty = unitFile != null; UnitsVersion++;
    }

    private static void Update(int unit, DateTimeOffset now, Func<RailMovement, RailMovement> change)
    {
        int index = movements.FindLastIndex(m => m.Unit == unit);
        if (index < 0 || now - movements[index].Last > Pass)
        {
            movements.Add(new(unit, now, now, 0, 0, null, null, null, 0));
            if (movements.Count > 200) movements.RemoveAt(0);
            index = movements.Count - 1;
        }
        var row = change(movements[index]);
        movements[index] = row with { Last = now > row.Last ? now : row.Last };
        Version++;
    }

    private static void Remember(Dictionary<int, DateTimeOffset> map, int unit, DateTimeOffset now)
    {
        map[unit] = now;
        if (map.Count > 256)
            foreach (var old in map.OrderBy(p => p.Value).Take(map.Count - 256).Select(p => p.Key).ToArray())
                map.Remove(old);
    }
}
