using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace MRS;
internal static class ChannelGridTests
{
    internal static void Run(Action<bool, string> check)
    {
        // Real Dec 13 library readings (PLAN-NEXT-ROUND.md) and their channel-grid values.
        foreach (var (read, want) in new (long, long)[] { (463900292, 463900000), (451088000, 451087500), (451263000, 451262500), (452751000, 452750000), (461049000, 461050000), (461151000, 461150000), (461376000, 461375000), (452738000, 452737500), (462300246, 462300000), (160230600, 160230000) })
        {
            var s = ChannelGrid.Snap(read);
            check(s.Hz == want && !s.Review && s.MeasuredHz == read, $"Channel grid snaps {read / 1e6:F6} to {want / 1e6:F6} MHz");
        }
        var far = ChannelGrid.Snap(463903100);
        check(far.Review && far.Hz == 463903000 && ChannelGrid.Migrate(463903100) == 463903100, "A reading over 1.5 kHz from the raster is rounded to 500 Hz, flagged for review and never migrated");
        var outside = ChannelGrid.Snap(915123456);
        check(outside.Review && outside.Hz == 915123500, "Outside the land-mobile bands the 500 Hz fallback applies and is flagged");
        check(ChannelGrid.RenameFrequency("DMR · CC 0 · 452.7380", 452738000, 452737500) == "DMR · CC 0 · 452.7375" && ChannelGrid.RenameFrequency("Net 2 LCN 951 463.900292", 463900292, 463900000) == "Net 2 LCN 951 463.900000", "Generated names follow the corrected frequency");

        var library = new JsonObject
        {
            ["Version"] = 2,
            ["Items"] = new JsonArray(
                new JsonObject { ["Id"] = Guid.NewGuid().ToString(), ["IsFolder"] = false, ["Name"] = "DMR · CC 10 · 452.7510", ["FrequencyHz"] = 452751000L, ["SiteScope"] = "DMR:x", ["EvidenceStatus"] = "Observed" },
                new JsonObject { ["Id"] = Guid.NewGuid().ToString(), ["IsFolder"] = false, ["Name"] = "My birdie", ["FrequencyHz"] = 452751000L },
                new JsonObject { ["Id"] = Guid.NewGuid().ToString(), ["IsFolder"] = false, ["Name"] = "On grid", ["FrequencyHz"] = 451600000L, ["SiteScope"] = "DMR:x" })
        };
        var lines = new List<string>();
        int moved = ChannelGrid.MigrateLibrary(library, lines);
        var items = library["Items"]!.AsArray();
        check(moved == 1 && items[0]!["FrequencyHz"]!.GetValue<long>() == 452750000 && items[0]!["OriginalFrequencyHz"]!.GetValue<long>() == 452751000 && items[0]!["LastObservedFrequencyHz"]!.GetValue<long>() == 452751000 && items[0]!["Name"]!.GetValue<string>() == "DMR · CC 10 · 452.7500",
            "Library migration moves discovered channels, keeps the measured value and renames generated labels");
        check(items[1]!["FrequencyHz"]!.GetValue<long>() == 452751000 && items[2]!["FrequencyHz"]!.GetValue<long>() == 451600000, "Hand-entered and on-grid entries are untouched");

        var doc = new SurveyDocument { Scope = "DMR:DMR Tier III:Network 5:Site 1", ControlHz = 451600000, Frequencies = [451088000, 451263000, 462300246, 451600000], Excluded = [461200000], Evidence = [new(6, 451088000, 2, 808, 113948, 0, "c", DateTimeOffset.UtcNow, "Match")], Roles = new() { [451088000] = "Voice" }, Rejected = new() { ["x"] = 451263000 }, Suggested = new() { [20] = 451263000 }, Tries = new() { ["887:462300246"] = 8, ["887:462300000"] = 1 }, Silent = new() { ["887:462300246"] = 8 } };
        check(ChannelGrid.MigrateSurvey(doc) && doc.Frequencies.SequenceEqual(new long[] { 451087500, 451262500, 462300000, 451600000 }) && doc.Evidence[0].Hz == 451087500 && doc.Roles.ContainsKey(451087500) && doc.Rejected["x"] == 451262500 && doc.Suggested[20] == 451262500 && doc.Tries["887:462300000"] == 9 && doc.Silent.ContainsKey("887:462300000") && doc.ControlHz == 451600000,
            "LCN discovery migration moves frequencies, evidence, roles, suggestions and per-candidate test counts together");
        check(!ChannelGrid.MigrateSurvey(doc), "A migrated discovery file is stable on a second pass");

        string root = Path.Combine(AppContext.BaseDirectory, "channel-grid-test", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "lcn-discovery"));
        File.WriteAllText(Path.Combine(root, "frequencies.json"), library.ToJsonString());
        var raw = new SurveyDocument { Scope = "s", Frequencies = [463900292] };
        File.WriteAllText(Path.Combine(root, "lcn-discovery", "a.json"), JsonSerializer.Serialize(raw));
        var first = ChannelGrid.MigrateOnce(root);
        var second = ChannelGrid.MigrateOnce(root);
        var reread = JsonSerializer.Deserialize<SurveyDocument>(File.ReadAllText(Path.Combine(root, "lcn-discovery", "a.json")))!;
        check(first.Count > 0 && second.Count == 0 && reread.Frequencies[0] == 463900000 && File.Exists(Path.Combine(root, ChannelGrid.Marker)) && Directory.GetFiles(Path.Combine(root, "lcn-discovery"), "*.bak").Length == 1,
            "One-time migration backs up and updates the discovery file, then never runs again");
        try { Directory.Delete(root, true); } catch { }
    }
}
