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

    internal static string ObserveHot(int unit, DateTimeOffset now)
    {
        lock (sync)
        {
            Remember(hot, unit, now);
            Update(unit, now, m => m with { HotFrames = m.HotFrames + 1, HotLast = now > (m.HotLast ?? now) ? now : m.HotLast ?? now });
            return eot.TryGetValue(unit, out var heard)
                ? $" · EOT {unit} last heard {heard.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}Z"
                : $" · no EOT {unit} reply heard yet";
        }
    }

    internal static string ObserveEot(int unit, DateTimeOffset now, int? psig = null, int? motion = null, int corrected = 0)
    {
        lock (sync)
        {
            Remember(eot, unit, now);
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

    internal static void Clear() { lock (sync) { hot.Clear(); eot.Clear(); movements.Clear(); Version++; } }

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
