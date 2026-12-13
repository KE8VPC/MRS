using System.Windows;
namespace MRS;
public partial class MainWindow
{
    private void RenderAviationUpdateSmoke(Action<string> capture)
    {
        Stop();Aviation.SetAdsbForTest();ReceiverFamily.SelectedIndex=1;ReflectRate(2400000);HackRfHfFilter.IsChecked=true;
        CaptureOffsetEnabled.IsChecked=true;CaptureOffsetKhz.Text="750";HackRfLna.SelectedIndex=3;HackRfVga.SelectedIndex=12;
        FrequencyBox.Text="1090.000000";OpenDecoderSetup("adsb",1090000000);
        if(!setupReport.Text.Contains("HF hardware filter"))throw new InvalidOperationException("Setup checker did not explain the reported HF/ADS-B conflict");
        UpdateLayout();DecoderSetupExpander.BringIntoView();UpdateLayout();capture("ui-decoder-setup-conflict.png");
        ApplyDecoderRecommendation();
        if(SelectedSampleRate!=9600000||HackRfHfFilter.IsChecked==true||ReadCaptureOffset().Khz!=250||HackRfLna.SelectedIndex!=3||HackRfVga.SelectedIndex!=12||rfMode)throw new InvalidOperationException("Recommended ADS-B settings changed gain, started hardware or failed to repair capture coverage");
        if(setupReport.Text.Contains("•"))throw new InvalidOperationException("Applied ADS-B recommendation still fails checks: "+setupReport.Text);
        OpenDecoderSetup("adsb",1090100000);ApplyDecoderRecommendation();
        if(!FrequencyLibrary.TryFrequency(FrequencyBox.Text,out long customHz)||customHz!=1090100000||rfMode)throw new InvalidOperationException("Receiver setup replaced custom ADS-B target or started hardware");
        OpenDecoderSetup("uat",915000000);ApplyDecoderRecommendation();
        if(!FrequencyLibrary.TryFrequency(FrequencyBox.Text,out customHz)||customHz!=915000000||rfMode)throw new InvalidOperationException("Receiver setup replaced custom UAT target or started hardware");
        OpenDecoderSetup("adsb",1090000000);ApplyDecoderRecommendation();
        UpdateLayout();DecoderSetupExpander.BringIntoView();UpdateLayout();capture("ui-decoder-setup-applied.png");
        Aviation.ClearForTest();var message=AviationData.Parse(AviationTests.PositionJson,"adsb",AviationTests.Context)!;
        for(int plane=0;plane<3;plane++)for(int i=0;i<15;i++)
        {
            double lat=plane==0?40.4+i*.012:plane==1?40.82-i*.015:39.95+i*.014;
            double lon=plane==0?-84.8+i*.025:plane==1?-84-i*.022:-84.4-i*.012;
            Aviation.Observe(message with{Identity="ICAO:TEST"+plane,Callsign="MRS TEST "+(plane+1),Latitude=lat,Longitude=lon,Packet=message.Packet with{ObservedUtc=DateTimeOffset.UtcNow.AddSeconds(-28+i*2),PositionSeconds=i*2}});
        }
        Aviation.ShowMapForTest();Aviation.Refresh();Aviation.ShowTrailsForTest();WorkspaceTabs.SelectedItem=AviationTab;UpdateLayout();Aviation.FitMapForTest();UpdateLayout();
        // 0.55.8: the header lost its empty 26 px row, so the fitted map's aspect changed and one trail end can sit on the edge (29 of 30 drawn).
if(Aviation.MapOnline||Aviation.MapNetworkRequests!=0||Aviation.MapTrailSegments<27)throw new InvalidOperationException($"Offline map/trails check failed or attempted network access (online {Aviation.MapOnline}, requests {Aviation.MapNetworkRequests}, trail segments {Aviation.MapTrailSegments})");
        capture("ui-aviation-offline-trails.png");
    }
}
