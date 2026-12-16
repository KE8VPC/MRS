using System.IO;
namespace MRS;
// 0.59.1 (owner, Dec 16): POCSAG / FLEX select-and-tune presets from public FCC channel lists and known carrier channels.
internal static class PagingPresetTests
{
    internal static void Run(Action<bool, string> check)
    {
        string file = Path.Combine(AppContext.BaseDirectory, "bandplans", "reference", "paging", "channels.csv");
        var presets = File.Exists(file) ? DiscoveryReferences.Read(file) : [];
        bool valid = presets.Length > 0; foreach (var p in presets) { try { p.Validate(); } catch (IOException) { valid = false; } }
        check(valid && presets.Length == 117 && presets.All(p => p.Protocol == "Paging" && p.Mode == "NFM"), "Paging presets load: 117 NFM channels, all valid receive settings");
        check(presets[0].Hz == 152007500 && presets.Any(p => p.Hz == 931062500 && p.Name.StartsWith("Nationwide")) && presets.Count(p => p.Hz is >= 931000000 and < 932000000) == 40
              && presets.Count(p => p.Hz is >= 929000000 and < 930000000) == 40 && presets.Select(p => p.Hz).Distinct().Count() == presets.Length,
            "Paging presets: hospital channel first, nationwide carriers marked, all 40 931 MHz and 40 929 MHz channels, no duplicates");
    }
}
