using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MRS;
public partial class MainWindow
{
    private readonly DigitalVoicePipeline digitalVoice=new();
    private readonly ComboBox digitalMode=new(){Width=190,ItemsSource=new[]{"Digital voice off","DMR / MOTOTRBO","NXDN48 / NEXEDGE 6.25k","NXDN96 / NEXEDGE 12.5k"},SelectedIndex=0};
    private readonly TextBlock digitalStatus=new(){Foreground=Brushes.Aquamarine,TextWrapping=TextWrapping.Wrap};
    private readonly TextBox digitalDiagnostics=new(){IsReadOnly=true,Height=150,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=new SolidColorBrush(Color.FromRgb(16,23,34)),Foreground=Brushes.LightSteelBlue};
    private double digitalGainDb=6;
    // Field report (Dec 12): the diagnostics box was empty unless digital voice ran, because it only showed the voice
    // backend's log. It now also shows M.R.S.'s own built-in DMR/LTR decoder, which runs whenever DMR decode is on.
    private readonly Queue<string> dmrDiagnosticLines=new();private int dmrDiagnosticVersion;private int shownDiagnosticVersion=-1;private string shownVoiceDiagnostics="";
    internal string DmrDiagnostics{get{lock(dmrDiagnosticLines)return string.Join(Environment.NewLine,dmrDiagnosticLines);}}
    internal static string DescribeDmr(DmrReception r)
    {
        var f=r.Fields;string mhz=r.Context.FrequencyHz is long hz?PlanCsv.MHz(hz):"?";string head=$"{r.Seen.ToLocalTime():HH:mm:ss} {mhz} {f.Identity}{(f.Slot is int s?" s"+s:"")}";
        if(f.Area.HasValue)return $"{head} LTR {(f.LinkValid?"":"(unverified) ")}{f.Detail}";
        string what=f.DataType switch{-2=>"Short LC",1=>"voice header",2=>"terminator",3=>"CSBK",_=>"type "+f.DataType};
        string op="";if(f.DataType==3&&f.Payload.Length==24){var p=Convert.FromHexString(f.Payload);op=$" op {p[0]&63} FID {p[1]:X2}";}
        string ids=f.Destination is uint d?$" {(f.Group?"TG":"to")} {d}{(f.Source is uint src?" from "+src:"")}":"";
        string check=f.LinkValid?"":f.DataType==3?" · CRC failed (RAS or weak)":" · unverified";
        return head+" "+what+op+ids+(f.Detail.Length>0&&f.LinkValid?" · "+f.Detail:"")+check;
    }
    private void ObserveDmrDiagnostics(DmrReception r){if(r.Context.Replay)return;string line=DescribeDmr(r);lock(dmrDiagnosticLines){dmrDiagnosticLines.Enqueue(line);while(dmrDiagnosticLines.Count>200)dmrDiagnosticLines.Dequeue();dmrDiagnosticVersion++;}}
    private void InitializeDigitalVoice()
    {
        Dmr.Received+=ObserveDmrDiagnostics;
        var row=new WrapPanel();var slots=new ComboBox{Width=110,ItemsSource=new[]{"Both slots","Slot 1","Slot 2"},SelectedIndex=0};var inverse=new CheckBox{Content="Invert polarity",Foreground=Brushes.White};var cw=new CheckBox{Content="CW station ID",Foreground=Brushes.White};
        var gain=new Slider{Minimum=0,Maximum=24,Value=6,Width=100,SmallChange=1,TickFrequency=1,IsSnapToTickEnabled=true};SliderWheel.Enable(gain,1);var gainLabel=new TextBlock{Text="Voice +6 dB",Foreground=Brushes.LightSteelBlue};
        gain.ValueChanged+=(_,_)=>{digitalGainDb=gain.Value;gainLabel.Text=$"Voice +{gain.Value:0} dB";};
        foreach(var control in new FrameworkElement[]{digitalMode,slots,inverse,cw,gainLabel,gain}){control.Margin=new Thickness(0,3,10,3);row.Children.Add(control);}DigitalVoiceControls.Children.Add(row);DigitalVoiceControls.Children.Add(digitalStatus);
        DigitalVoiceControls.Children.Add(WorkspaceHelp.Button("Voice setup help","NXDN","NFM: DMR / NXDN96 typically 12.5–16 kHz filter; NXDN48 6–8 kHz. Current channel only. Encrypted voice is muted by the backend. CW candidates require verification."));
        var diagnosticsPanel=new DockPanel();var clearDiagnostics=new Button{Content="Clear diagnostics view"};DockPanel.SetDock(clearDiagnostics,Dock.Top);diagnosticsPanel.Children.Add(clearDiagnostics);diagnosticsPanel.Children.Add(digitalDiagnostics);clearDiagnostics.Click+=(_,_)=>{digitalVoice.ClearDiagnostics();lock(dmrDiagnosticLines){dmrDiagnosticLines.Clear();dmrDiagnosticVersion++;}digitalDiagnostics.Clear();};DigitalVoiceControls.Children.Add(new Expander{Header="Decoder diagnostics / received identifiers (unverified)",Foreground=Brushes.LightSteelBlue,Content=diagnosticsPanel});
        void Configure(){if(digitalMode.SelectedIndex>0&&RefuseManualVoiceToggle("Digital voice")){digitalMode.SelectedIndex=0;return;}if(digitalMode.SelectedIndex>0&&(trunkRadio.Running||dmrTrunkRadio.Running))StopAllTrunk();if(digitalMode.SelectedIndex>0)P25Packets.VoiceToggle.IsChecked=false;digitalVoice.Configure(digitalMode.SelectedIndex,slots.SelectedIndex==0?3:slots.SelectedIndex,inverse.IsChecked==true);slots.IsEnabled=digitalMode.SelectedIndex==1;UpdateDataCapture();engine.RetuneBoundary();}
        digitalMode.SelectionChanged+=(_,_)=>Configure();slots.SelectionChanged+=(_,_)=>Configure();inverse.Checked+=(_,_)=>Configure();inverse.Unchecked+=(_,_)=>Configure();
        P25Packets.VoiceToggle.Checked+=(_,_)=>digitalMode.SelectedIndex=0;
        cw.Checked+=(_,_)=>Packets.CwToggle.IsChecked=true;cw.Unchecked+=(_,_)=>Packets.CwToggle.IsChecked=false;
        Packets.CwToggle.Checked+=(_,_)=>cw.IsChecked=true;Packets.CwToggle.Unchecked+=(_,_)=>cw.IsChecked=false;
        InitializeNxdnRows();
        digitalVoice.Audio+=pcm=>engine.FeedStereo(VoiceAudioGain.Apply(pcm,digitalGainDb),true);
        void Reset(){digitalVoice.Reset();engine.RetuneBoundary();}
        receiver.ChannelChanged+=Reset;receiver.ReplayGap+=Reset;receiver.Ended+=_=>Reset();
    }
    private void RefreshDigitalVoice()
    {
        digitalStatus.Text=digitalVoice.Status;string voice=digitalVoice.Diagnostics;int version;lock(dmrDiagnosticLines)version=dmrDiagnosticVersion;
        if(voice==shownVoiceDiagnostics&&version==shownDiagnosticVersion)return;shownVoiceDiagnostics=voice;shownDiagnosticVersion=version;
        string dmr=DmrDiagnostics;string text=(voice.Length>0?"Digital voice backend:"+Environment.NewLine+voice+Environment.NewLine+Environment.NewLine:"")+(dmr.Length>0?"Built-in DMR/LTR decoder (newest last):"+Environment.NewLine+dmr:voice.Length==0?"Nothing decoded yet. Turn on Decode DMR / Cap+ and LTR (below) or digital voice.":"");
        if(digitalDiagnostics.Text!=text){bool atEnd=digitalDiagnostics.VerticalOffset+digitalDiagnostics.ViewportHeight>=digitalDiagnostics.ExtentHeight-4;digitalDiagnostics.Text=text;if(atEnd)digitalDiagnostics.ScrollToEnd();}
    }
}
