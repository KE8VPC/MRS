using System.Globalization;
namespace MRS;
// 0.56.0 Round 1.4 (Claude): HOT/EOT cross-reference by EOT unit ID (unit = train), shared by every receiver
// window so one receiver on 452.9375 (HOT) and another on 457.9375 (EOT) are linked. A HOT carries the
// addressed EOT's unit ID, not a locomotive ID; several HOTs with one unit are one train, and a HOT whose unit
// never answers is "addressing an EOT not heard" (second locomotive or a stale arm), not a separate train.
internal static class RailUnits
{
    private static readonly object sync = new();
    private static readonly Dictionary<int, DateTimeOffset> hot = [], eot = [];
    internal static readonly TimeSpan Exchange = TimeSpan.FromSeconds(10);

    internal static string ObserveHot(int unit, DateTimeOffset now)
    {
        lock (sync)
        {
            Remember(hot, unit, now);
            return eot.TryGetValue(unit, out var heard)
                ? $" · EOT {unit} last heard {heard.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}Z"
                : $" · no EOT {unit} reply heard yet";
        }
    }

    internal static string ObserveEot(int unit, DateTimeOffset now)
    {
        lock (sync)
        {
            Remember(eot, unit, now);
            return hot.TryGetValue(unit, out var asked) && now - asked <= Exchange && now >= asked
                ? $" · HOT/EOT exchange (HOT {(now - asked).TotalSeconds:F1} s earlier)"
                : "";
        }
    }

    internal static void Clear() { lock (sync) { hot.Clear(); eot.Clear(); } }

    private static void Remember(Dictionary<int, DateTimeOffset> map, int unit, DateTimeOffset now)
    {
        map[unit] = now;
        if (map.Count > 256)
            foreach (var old in map.OrderBy(p => p.Value).Take(map.Count - 256).Select(p => p.Key).ToArray())
                map.Remove(old);
    }
}
