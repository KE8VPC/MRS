using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
namespace MRS;
// 0.60.0 (owner decisions, Dec 16): heard broadcast stations, members-only sharing, strong / fair / weak only.
internal static class HeardStationsTests
{
    private sealed class Handler : HttpMessageHandler
    {
        internal string? Query, Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Query = request.RequestUri?.Query; Body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var items = JsonNode.Parse(Body ?? "{}")?["items"]?.AsArray() ?? [];
            var results = new JsonArray(items.Select((_, n) => (JsonNode)new JsonObject { ["status"] = n == 0 ? "created" : "unchanged" }).ToArray());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new JsonObject { ["api"] = 1, ["results"] = results }.ToJsonString(), Encoding.UTF8, "application/json") };
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        check(HeardStations.RbdsCallsign(0x1000) == "KAAA" && HeardStations.RbdsCallsign(0x54A8) == "WAAA" && HeardStations.RbdsCallsign(0x70FA) == "WKSW"
              && HeardStations.RbdsCallsign(0x994F) == "WZZZ" && HeardStations.RbdsCallsign(0x9950) == null && HeardStations.RbdsCallsign(0x0FFF) == null,
            "US RBDS PI codes convert to K/W four-letter callsigns; other codes give none");
        check(HeardStations.Rating(35, false) == "strong" && HeardStations.Rating(20, false) == "fair" && HeardStations.Rating(5, true) == "weak"
              && HeardStations.Rating(null, true) == "fair" && HeardStations.Rating(null, false) == "weak", "Reception rating: strong 30+ dB, fair 15+ dB, weak below; decoded fallback");
        check(HeardStations.TvChannel(TvCapture.ChannelCenter(9)) == 9 && HeardStations.TvChannel(TvCapture.ChannelCenter(36)) == 36 && HeardStations.TvChannel(100000000) == null,
            "TV station frequency maps to its RF channel");
        var t0 = new DateTimeOffset(2026, 12, 16, 22, 0, 0, TimeSpan.Zero);
        var list = new List<HeardStation>();
        HeardStations.Observe(list, "FM", 101700, "strong", t0, "wksw", "KISS FM ", "Top 40 · stereo");
        HeardStations.Observe(list, "FM", 101700, "fair", t0.AddMinutes(1));
        HeardStations.Observe(list, "AM", 1150, "weak", t0);
        HeardStations.Observe(list, "TV", 9, "fair", t0, name: "WDTN-HD");
        var fm = list[0];
        check(list.Count == 3 && fm.Callsign == "WKSW" && fm.Name == "KISS FM" && fm.Info == "Top 40 · stereo" && fm.Rating == "fair" && fm.LastSeen == t0.AddMinutes(1) && fm.FirstSeen == t0
              && fm.Station == "101.7 MHz" && list[1].Station == "1150 kHz" && list[2].Station == "RF 9", "Heard stations merge per kind and tuning; empty fields never erase known ones");
        var saved = new HeardStation { Kind = "FM", Tuning = 99500, Rating = "fair", Info = "Education", Pty = 5, Stereo = true };
        HeardStations.Normalize(saved);
        check(HeardStations.FmInfo(10, true) == "Country · stereo" && HeardStations.FmInfo(0, false) == "" && saved.Info == "Rock · stereo",
            "FM details always use US RBDS programme types (code 10 = Country, 5 = Rock), and saved entries are corrected from the code");
        list[1].Callsign = "<bad>";
        string body = HeardStations.Body(list).ToJsonString();
        check(body.Contains("\"kind\":\"FM\",\"tuning\":101700,\"rating\":\"fair\",\"last_seen\":" + t0.AddMinutes(1).ToUnixTimeSeconds() + ",\"callsign\":\"WKSW\",\"name\":\"KISS FM\"")
              && !body.Contains("<bad>") && !body.Contains("dB") && !body.Contains("grid") && !body.Contains("lat"), "Broadcast share sends only kind, tuning, names, rating and last heard (no levels, no position)");
        string root = Path.Combine(Path.GetTempPath(), "mrs-heard-" + Guid.NewGuid().ToString("N"));
        try
        {
            string file = Path.Combine(root, HeardStations.FileName);
            HeardStations.Save(file, [.. list, new HeardStation { Kind = "FM", Tuning = 101750, Rating = "weak" }]);
            check(HeardStations.Load(file).Count == 3, "Heard stations reload from disk and drop invalid entries");
            bool missing = false; try { HeardStations.Share(root, list).GetAwaiter().GetResult(); } catch (IOException e) { missing = e.Message.Contains("Website sync"); }
            check(missing, "Broadcast share asks for the Website sync connection when no token is saved");
            WebsiteCredentials.Save(Path.Combine(root, "token.bin"), WebsiteFixture.Secret);
            File.WriteAllText(Path.Combine(root, "connection.json"), "{\"endpoint\":\"https://mrs-fixture.invalid/account/api.php\"}");
            var handler = new Handler();
            string summary = HeardStations.Share(root, list, (url, key) => new WebsiteApi(url, key, handler)).GetAwaiter().GetResult();
            check(handler.Query == "?r=broadcast" && summary.StartsWith("Shared 3 stations to ke8vpc.net: 1 new, 0 updated, 2 unchanged"), $"Broadcast share posts to api.php ?r=broadcast ({summary})");
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } }
    }
}
