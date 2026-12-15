using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MRS;

// 0.57.1 (Claude): share railroad HOT/EOT unit ids and when each was last observed to the members-only
// "Rail activity" page on ke8vpc.net (api.php ?r=rail). Only kind, unit id and last-observed time are sent;
// the website adds the member's profile grid square. Uses the Website sync connection (write token).
internal static class RailShare
{
    internal const string DefaultEndpoint = "https://ke8vpc.net/account/api.php";
    internal sealed record Item(string Kind, int Unit, DateTimeOffset LastSeen);

    internal static IReadOnlyList<Item> Items(IEnumerable<RailMovement> rows) =>
        rows.SelectMany(r => new[] { r.EotLast is { } e ? new Item("EOT", r.Unit, e) : null, r.HotLast is { } h ? new Item("HOT", r.Unit, h) : null })
            .OfType<Item>().GroupBy(i => (i.Kind, i.Unit)).Select(g => g.MaxBy(i => i.LastSeen)!)
            .OrderBy(i => i.Kind, StringComparer.Ordinal).ThenBy(i => i.Unit).ToArray();

    internal static JsonObject Body(IEnumerable<Item> items) => new()
    {
        ["items"] = new JsonArray(items.Select(i => (JsonNode)new JsonObject { ["kind"] = i.Kind, ["unit"] = i.Unit, ["last_seen"] = i.LastSeen.ToUnixTimeSeconds() }).ToArray())
    };

    internal static string Summary(JsonObject response, int sent)
    {
        if (response["results"] is not JsonArray results || results.Count != sent) throw new IOException("Unexpected response from the website (result count).");
        var status = results.Select(r => r?["status"]?.ToString() ?? "error").ToArray();
        int created = status.Count(s => s == "created"), updated = status.Count(s => s == "updated"), same = status.Count(s => s == "unchanged"), failed = sent - created - updated - same;
        string text = $"Shared {sent} unit{(sent == 1 ? "" : "s")} to ke8vpc.net: {created} new, {updated} updated, {same} unchanged";
        if (failed > 0)
        {
            var first = results.FirstOrDefault(r => r?["status"]?.ToString() is not ("created" or "updated" or "unchanged"));
            text += $", {failed} rejected ({SyncJson.Safe(first?["errors"]?[0]?.ToString() ?? "no reason given")})";
        }
        return text + ".";
    }

    internal static async Task<string> Share(string root, IReadOnlyList<Item> items, Func<string, string, WebsiteApi>? factory = null, CancellationToken token = default)
    {
        if (items.Count == 0) throw new IOException("Select one or more Movements rows first.");
        if (items.Count > 200) throw new IOException("Share at most 200 units at a time.");
        string config = Path.Combine(root, "connection.json"), secret = Path.Combine(root, "token.bin");
        if (!File.Exists(secret)) throw new IOException("Set up the ke8vpc.net connection first: Frequency manager, Website sync, enter a write token, Save connection.");
        string endpoint = DefaultEndpoint;
        if (File.Exists(config)) endpoint = JsonNode.Parse(File.ReadAllText(config))?["endpoint"]?.ToString() is { Length: > 0 } saved ? saved : DefaultEndpoint;
        using var api = (factory ?? ((url, key) => new WebsiteApi(url, key)))(endpoint, WebsiteCredentials.Read(secret));
        var response = await api.Request("rail", Body(items), token);
        return Summary(response, items.Count);
    }
}

public partial class MainWindow
{
    private readonly Button railShareButton = new()
    {
        Content = "Share selected to ke8vpc.net", Margin = new(0, 4, 8, 0),
        ToolTip = "Shares only the HOT/EOT unit ids and when each was last observed to the members-only Rail activity page. The website adds your profile grid square. Uses the Website sync connection (write token)."
    };
    private readonly TextBlock railShareStatus = new() { Foreground = Brushes.Gainsboro, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 4, 0, 0) };

    private UIElement RailMovementsPanel()
    {
        railMovements.SelectionMode = DataGridSelectionMode.Extended;
        railShareButton.Click += async (_, _) =>
        {
            var items = RailShare.Items(railMovements.SelectedItems.OfType<RailMovement>());
            railShareButton.IsEnabled = false; railShareStatus.Text = $"Sharing {items.Count} unit{(items.Count == 1 ? "" : "s")}...";
            try { railShareStatus.Text = await RailShare.Share(Path.Combine(dataFolder, "website-sync"), items); Log("Rail share: " + railShareStatus.Text); }
            catch (Exception ex) { railShareStatus.Text = SyncJson.Safe(ex.Message); }
            finally { railShareButton.IsEnabled = true; }
        };
        var row = new WrapPanel(); row.Children.Add(railShareButton); row.Children.Add(railShareStatus);
        var panel = new StackPanel(); panel.Children.Add(railMovements); panel.Children.Add(row);
        return panel;
    }
}

internal static class RailShareTests
{
    private sealed class Handler : HttpMessageHandler
    {
        internal string? Query, Token, Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Query = request.RequestUri?.Query; Token = request.Headers.TryGetValues("X-KE8-Token", out var v) ? v.Single() : null;
            Body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var items = JsonNode.Parse(Body ?? "{}")?["items"]?.AsArray() ?? [];
            var results = new JsonArray(items.Select((it, n) => (JsonNode)new JsonObject { ["status"] = n == 0 ? "created" : n == 1 ? "updated" : "error", ["errors"] = n > 1 ? new JsonArray("unit must be a whole number") : null }).ToArray());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new JsonObject { ["api"] = 1, ["results"] = results }.ToJsonString(), Encoding.UTF8, "application/json") };
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var t0 = new DateTimeOffset(2026, 12, 14, 15, 18, 0, TimeSpan.Zero);
        RailUnits.Clear();
        RailUnits.ObserveHot(4606, t0); RailUnits.ObserveEot(4606, t0.AddSeconds(2), 87, 1); RailUnits.ObserveEot(4606, t0.AddSeconds(60), 87, 1);
        RailUnits.ObserveHot(7100, t0.AddSeconds(30));
        var items = RailShare.Items(RailUnits.Movements());
        check(items.Count == 3 && items.Single(i => i.Kind == "EOT" && i.Unit == 4606).LastSeen == t0.AddSeconds(60) && items.Single(i => i.Kind == "HOT" && i.Unit == 4606).LastSeen == t0
            && items.Any(i => i.Kind == "HOT" && i.Unit == 7100) && !items.Any(i => i.Kind == "EOT" && i.Unit == 7100),
            "Rail share lists each HOT and EOT unit once with its own last-observed time");
        string body = RailShare.Body(items).ToJsonString();
        check(body.Contains("\"kind\":\"EOT\",\"unit\":4606,\"last_seen\":" + t0.AddSeconds(60).ToUnixTimeSeconds()) && !body.Contains("psig") && !body.Contains("87"),
            "Rail share sends only kind, unit id and last-observed time");
        string root = Path.Combine(Path.GetTempPath(), "mrs-rail-share-" + Guid.NewGuid().ToString("N"));
        try
        {
            bool missing = false; try { RailShare.Share(root, items).GetAwaiter().GetResult(); } catch (IOException e) { missing = e.Message.Contains("Website sync"); }
            check(missing, "Rail share asks for the Website sync connection when no token is saved");
            Directory.CreateDirectory(root); WebsiteCredentials.Save(Path.Combine(root, "token.bin"), WebsiteFixture.Secret);
            File.WriteAllText(Path.Combine(root, "connection.json"), "{\"endpoint\":\"https://mrs-fixture.invalid/account/api.php\"}");
            var handler = new Handler();
            string summary = RailShare.Share(root, items, (url, key) => new WebsiteApi(url, key, handler)).GetAwaiter().GetResult();
            check(handler.Query == "?r=rail" && handler.Token == WebsiteFixture.Secret && summary.StartsWith("Shared 3 units to ke8vpc.net: 1 new, 1 updated, 0 unchanged, 1 rejected"),
                "Rail share posts to api.php ?r=rail with the saved token and reports created/updated/rejected");
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } RailUnits.Clear(); }
    }
}
