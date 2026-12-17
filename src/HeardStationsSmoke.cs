using System.Windows.Controls;
namespace MRS;
public partial class MainWindow
{
    // 0.60.0: renders Broadcast > Heard stations with synthetic entries (not shared, removed afterwards).
    private Task RenderHeardStationsSmoke(Action<string> capture)
    {
        var saved = heardStations.ToList();
        var t = DateTimeOffset.UtcNow;
        heardStations = [];
        HeardStations.Observe(heardStations, "FM", 101700, "strong", t, HeardStations.RbdsCallsign(0x70FA) ?? "", "SYNTHETIC", "Top 40 · stereo");
        HeardStations.Observe(heardStations, "AM", 1150, "weak", t);
        HeardStations.Observe(heardStations, "TV", 9, "fair", t, name: "SYNTH-HD", info: "SYNTH-2 · SYNTH-3");
        RefreshHeard();
        var page = BroadcastTabs.Items.OfType<TabItem>().First(i => Equals(i.Header, "Heard stations"));
        SelectWorkspace(page); UpdateLayout();
        if (heardGrid.Items.Count != 3) throw new InvalidOperationException("Heard stations grid did not render");
        capture("ui-heard-stations.png");
        heardStations = saved; RefreshHeard(); WorkspaceTabs.SelectedIndex = 0;
        return Task.CompletedTask;
    }
}
