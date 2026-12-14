using System.IO;
using System.Text.Json;
namespace MRS;
// 0.56.0 Round 1.6 (Claude): talkgroup labels are stored per saved system (P25 and DMR profiles live in separate
// files since the protocol split). Before the split, one shared trunk-following.json held both, and a P25 label
// (TG 5505 "lacp") was saved onto the unnamed Connect Plus profile; the split copied it into
// trunk-following-dmr.json. This one-time repair removes, from each DMR profile, labels that are still exactly
// the pre-split copy for that profile. Labels edited since the split are kept. The original file is backed up and
// every removed label is written to the log so it can be re-entered on the right system.
internal static class TrunkLabelRepair
{
    internal const string Marker = "trunk-labels-repair-0560.done";

    internal static List<string> Repair(Dictionary<string, TrunkSaved> dmr, IEnumerable<TrunkSaved> legacy)
    {
        var removed = new List<string>();
        var before = legacy.Where(s => s.Profile.Protocol != "P25").GroupBy(s => s.Profile.Id).ToDictionary(g => g.Key, g => g.Last());
        foreach (var id in dmr.Keys.ToArray())
        {
            var saved = dmr[id];
            if (saved.Labels is not { Count: > 0 } labels || !before.TryGetValue(id, out var old) || old.Labels is not { Count: > 0 } oldLabels) continue;
            if (labels.Count != oldLabels.Count || labels.Any(p => !oldLabels.TryGetValue(p.Key, out var text) || text != p.Value)) continue;
            string name = saved.Profile.Name.Length > 0 ? saved.Profile.Name : $"unnamed {saved.Profile.Protocol} profile";
            removed.AddRange(labels.OrderBy(p => p.Key).Select(p => $"{name}: TG {p.Key} \"{p.Value}\""));
            dmr[id] = saved with { Labels = [] };
        }
        return removed;
    }

    // Runs once per data folder. Returns log lines (empty when nothing was changed).
    internal static List<string> RunOnce(string dataFolder, Dictionary<string, TrunkSaved> dmr)
    {
        string marker = Path.Combine(dataFolder, Marker), dmrFile = Path.Combine(dataFolder, "trunk-following-dmr.json"), legacyFile = Path.Combine(dataFolder, "trunk-following.json");
        if (File.Exists(marker)) return [];
        var log = new List<string>();
        if (File.Exists(dmrFile) && File.Exists(legacyFile))
        {
            var legacy = JsonSerializer.Deserialize<TrunkSaved[]>(File.ReadAllText(legacyFile)) ?? [];
            var removed = Repair(dmr, legacy);
            if (removed.Count > 0)
            {
                string backup = dmrFile + ".before-0.56.0";
                if (!File.Exists(backup)) File.Copy(dmrFile, backup);
                string temp = dmrFile + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(dmr.Values.ToArray(), new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temp, dmrFile, true);
                log.Add($"Removed {removed.Count} talkgroup label(s) copied onto DMR profiles from the old shared trunk file (backup: {Path.GetFileName(backup)}). Re-enter them on the correct system if needed:");
                log.AddRange(removed.Select(r => "  " + r));
            }
        }
        File.WriteAllText(marker, DateTimeOffset.UtcNow.ToString("O"));
        return log;
    }
}
