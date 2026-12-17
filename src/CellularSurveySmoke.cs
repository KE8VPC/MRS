using System.Windows.Controls;
namespace MRS;
public partial class MainWindow
{
    // 0.60.0: renders the cellular survey band graph and carrier table from the synthetic 850 downlink capture.
    private Task RenderCellularSurveySmoke(Action<string> capture)
    {
        var page = AnalysisTabs.Items.OfType<TabItem>().First(t => Equals(t.Header, "Cellular survey"));
        SelectWorkspace(page);
        surveyBand.SelectedItem = CellularActivity.Bands.First(b => b.Name == "Cellular 850 downlink");
        var map = new CellularBandMap((CellularBand)surveyBand.SelectedItem) { MarginDb = 8 };
        for (int i = 0; i < 6; i++) map.Update(CellularSurveyTests.Synthetic(true), CellularSurveyTests.Center, CellularSurveyTests.Rate, CellularSurveyTests.Rate, DateTimeOffset.UtcNow);
        surveyMap = map; surveyGraph.Show(map); surveyTable.ItemsSource = map.Carriers.ToArray();
        cellSurveySummary.Text = $"{map.Carriers.Count} carrier found (synthetic). {map.SpurCount} narrow spikes (under 25 kHz, likely spurs) hidden.";
        cellularSurveyStatus.Text = $"{map.Band} · coverage {map.Coverage:P0} · floor {map.Floor:0.0} dB · threshold +8 dB (synthetic)";
        UpdateLayout();
        if (surveyTable.Items.Count != 1 || surveyGraph.ActualHeight < 200) throw new InvalidOperationException("Cellular survey graph/table did not render");
        capture("ui-cellular-survey.png");
        surveyMap = null; surveyGraph.Show(null); surveyTable.ItemsSource = null; cellSurveySummary.Text = ""; cellularSurveyStatus.Text = "";
        WorkspaceTabs.SelectedIndex = 0;
        return Task.CompletedTask;
    }
}
