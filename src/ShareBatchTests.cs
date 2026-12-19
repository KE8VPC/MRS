using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
namespace MRS;
// 0.62.0 (owner, Dec 18): Select all + share any number of items (batches of 200) and never send the same item twice.
internal static class ShareBatchTests
{
    private sealed class Handler : HttpMessageHandler
    {
        internal readonly List<int> Sizes = []; internal readonly HashSet<string> Seen = []; internal int Repeats;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var items = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))?["items"]?.AsArray() ?? [];
            Sizes.Add(items.Count);
            var results = new JsonArray(items.Select(it =>
            {
                string key = it!["kind"] + "|" + (it["unit"] ?? it["tuning"]);
                bool again = !Seen.Add(key); if (again) Repeats++;
                return (JsonNode)new JsonObject { ["status"] = again ? "unchanged" : "created" };
            }).ToArray());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new JsonObject { ["api"] = 1, ["results"] = results }.ToJsonString(), Encoding.UTF8, "application/json") };
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "mrs-share-batch-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root); WebsiteCredentials.Save(Path.Combine(root, "token.bin"), WebsiteFixture.Secret);
            File.WriteAllText(Path.Combine(root, "connection.json"), "{\"endpoint\":\"https://mrs-fixture.invalid/account/api.php\"}");
            var t0 = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
            var rail = Enumerable.Range(1, 450).Select(u => new RailShare.Item("EOT", u, t0)).ToArray();
            var h1 = new Handler();
            string s1 = RailShare.Share(root, rail, (url, key) => new WebsiteApi(url, key, h1)).GetAwaiter().GetResult();
            check(h1.Sizes.SequenceEqual(new[] { 200, 200, 50 }) && h1.Repeats == 0 && s1.StartsWith("Shared 450 units to ke8vpc.net: 450 new"), $"Select all + Share sends 450 units in batches of 200 with one summary ({s1})");
            string s2 = RailShare.Share(root, rail, (url, key) => new WebsiteApi(url, key, h1)).GetAwaiter().GetResult();
            check(s2.Contains("0 new") && s2.Contains("450 unchanged"), "Re-sharing the same units reports them unchanged");
            var heard = new List<HeardStation>();
            HeardStations.Observe(heard, "FM", 101700, "strong", t0); HeardStations.Observe(heard, "AM", 1150, "weak", t0);
            var twice = heard.Concat(heard).ToArray();
            var h2 = new Handler();
            string s3 = HeardStations.Share(root, twice, (url, key) => new WebsiteApi(url, key, h2)).GetAwaiter().GetResult();
            check(h2.Sizes.SequenceEqual(new[] { 2 }) && h2.Repeats == 0 && s3.StartsWith("Shared 2 stations"), $"A station selected twice is sent once ({s3})");
            var units = RailShare.Items([new RailUnitEntry { Unit = 7, LastEot = t0 }, new RailUnitEntry { Unit = 7, LastEot = t0.AddMinutes(5) }]);
            check(units.Count == 1 && units[0].LastSeen == t0.AddMinutes(5), "Rail rows for the same unit collapse to one item with the newest time");
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } }
    }
}
