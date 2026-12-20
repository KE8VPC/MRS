using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace MRS;

public partial class MainWindow
{
    private readonly object receiveModeSync = new();
    private ConversationCw? conversationCw;
    private WeatherFax? weatherFax;
    private RailDecoder railReceiver = new();
    private volatile bool railEnabled;
    private readonly Queue<PacketObservation> railPending = new();
    private readonly StringBuilder cwPending = new();
    private readonly List<byte[]> faxLines = [];
    private PacketContext? railContext;
    private string? audioModeSource;
    private readonly TextBox cwTranscript = new() { IsReadOnly=true, TextWrapping=TextWrapping.Wrap,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
    private readonly TextBlock cwStatus = ModeStatus(), faxStatus = ModeStatus(), cellularSurveyStatus = ModeStatus();
    private readonly Image faxImage = new() { Stretch=Stretch.None, HorizontalAlignment=HorizontalAlignment.Left,
        VerticalAlignment=VerticalAlignment.Top };
    private readonly PacketPanel railMessages = new();
    // 0.56.0 Round 1.5 (Claude): railroad counters and the per-train movements log (RailUnits, shared by all receivers).
    private readonly TextBlock railStatus = ModeStatus();
    private readonly DataGrid railMovements = new() { AutoGenerateColumns=false, IsReadOnly=true, CanUserAddRows=false, MaxHeight=180,
        Background=Brushes.White, Foreground=Brushes.Black };
    private long railFailedShown;
    // 0.57.0 (field Dec 14): counters survive decoder resets (retune, replay gap, source change); the status line no longer
    // falls back to the idle hint while decoding is on.
    private long railValidTotal, railCorrectedTotal, railHotTotal, railFailedTotal;
    private const string RailIdle = "NFM · tune the applicable channel, then enable railroad decoding";
    private readonly ComboBox surveyBand = new() { Width=260, ItemsSource=CellularActivity.Bands, SelectedIndex=0 };
    private readonly TextBox surveyMargin = new() { Text="8", Width=56 };
    // 0.60.0 (owner, Dec 16): band graph + carrier table replace the text list; optional band sweep.
    private readonly CellularBandGraph surveyGraph = new();
    private readonly TextBlock cellSurveySummary = ModeStatus();
    private readonly DataGrid surveyTable = new() { AutoGenerateColumns=false, IsReadOnly=true, Height=170, HeadersVisibility=DataGridHeadersVisibility.Column, SelectionMode=DataGridSelectionMode.Single, CanUserAddRows=false };
    private readonly CheckBox surveySweep = new() { Content="Sweep whole band", Foreground=Brushes.Gainsboro, VerticalAlignment=VerticalAlignment.Center, Margin=new(6,3,6,3), ToolTip="Step the HackRF across a band wider than one capture (listen-only; retunes the receiver)." };
    private CellularBandMap? surveyMap;
    private long[] surveyCenters = [];
    private int surveyStep, surveyStepFrames;
    private long surveyStepTarget;
    private volatile bool surveyActive;
    private int activeSurveyMargin = 8;
    private (float[] Bins,long Center,int Rate,double Usable,long Stamp)? surveyFrame;
    private long nextSurveyAt, lastSurveyFrame;
    private int displayedFaxRows, faxShift;

    private static TextBlock ModeStatus() => new() { Foreground=Brushes.LightSteelBlue,
        TextWrapping=TextWrapping.Wrap, Margin=new(0,5,0,5) };
    private static DockPanel AddModePage(TabControl tabs,string name,UIElement body,out WrapPanel tools,out StackPanel header)
    {
        var root=new DockPanel{Margin=new(10)};
        header=new StackPanel();
        DockPanel.SetDock(header,Dock.Top);
        root.Children.Add(header);
        tools=new WrapPanel();
        header.Children.Add(tools);
        root.Children.Add(body);
        tabs.Items.Add(new TabItem { Header=name, Content=root });
        return root;
    }
    private static void ModeButton(Panel row,string title,Action action)
    {
        var button=new Button { Content=title, Margin=new(3), Padding=new(9,4,9,4) };
        row.Children.Add(button);
        button.Click+=(_,_)=>{
            try { action(); }
            catch(Exception ex) when(ex is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
            { MessageBox.Show(ex.Message,title); }
        };
    }
    private static void ModeFields(Panel row, params (string Label, Control Field)[] entries)
    {
        foreach(var (label,field) in entries)
        {
            // Label beside its field, same height as the buttons in the row (UI audit #45: tiny boxes under floating labels).
            var box=new StackPanel { Orientation=Orientation.Horizontal, Margin=new(3,3,10,3), VerticalAlignment=VerticalAlignment.Center };
            box.Children.Add(new TextBlock{Text=label,Foreground=Brushes.Gainsboro,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,5,0)});
            field.VerticalAlignment=VerticalAlignment.Center;
            if(field is TextBox text){text.MinWidth=Math.Max(text.MinWidth,60);text.Padding=new(4,2,4,2);text.VerticalContentAlignment=VerticalAlignment.Center;}
            box.Children.Add(field);
            row.Children.Add(box);
        }
    }
    private static int ModeNumber(TextBox box,string name,int min,int max)
    {
        if(!int.TryParse(box.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out int n)||n<min||n>max)
            throw new ArgumentException($"{name} must be {min}–{max}.");
        return n;
    }
    private void InitializeAdditionalReceive()
    {
        var amateur=(TabControl)AmateurTab.Content;
        InitializeSstv(amateur);
        InitializeRtty(amateur);
        var pitch=new TextBox{Text="700",Width=65};
        var wpm=new TextBox{Text="18",Width=55};
        var spacing=new TextBox{Text="18",Width=55};
        AddModePage(amateur,"CW",cwTranscript,out var cwTools,out var cwHeader);
        ModeFields(cwTools,("Tone Hz",pitch),("Character WPM",wpm),("Spacing WPM",spacing));
        cwHeader.Children.Add(cwStatus);
        cwStatus.Text="Stopped · CW/USB/LSB receiver audio, Windows audio input or WAV";
        ModeButton(cwTools,"Use receiver pitch",()=>pitch.Text=receiver.CwPitchHz.ToString("F0",CultureInfo.InvariantCulture));
        ModeButton(cwTools,"Start CW decoding",()=>{
            if(rfMode&&receiver.AppliedChannel?.Mode is not ("CW" or "USB" or "LSB"))
                throw new IOException("Select CW, USB or LSB before decoding SDR audio.");
            var decoder=new ConversationCw(ModeNumber(pitch,"Tone",300,1600),ModeNumber(wpm,"Character WPM",5,45),
                ModeNumber(spacing,"Spacing WPM",3,45));
            decoder.Character+=c=>{if(cwPending.Length<4000)cwPending.Append(c);};
            lock(receiveModeSync){conversationCw=decoder;cwPending.Clear();}
            cwStatus.Text="Decoding · match tone and speed to the station";
        });
        ModeButton(cwTools,"Stop",()=>{
            lock(receiveModeSync){conversationCw?.FlushCharacter();conversationCw=null;}
            cwStatus.Text="Stopped";
        });
        ModeButton(cwTools,"Clear text",()=>{lock(receiveModeSync)cwPending.Clear();cwTranscript.Clear();});

        var ioc=new ComboBox{ItemsSource=new[]{576,288},SelectedIndex=0,Width=64};
        var lpm=new ComboBox{ItemsSource=new[]{60,90,120,180,240},SelectedIndex=2,Width=64};
        var offset=new TextBox{Text="0",Width=55};
        var ppm=new TextBox{Text="0",Width=60};
        var align=new TextBox{Text="0",Width=55};
        var weatherTabs=CreateWeatherWorkspace();
        AddModePage(weatherTabs,"WEFAX",new ScrollViewer { Content=faxImage, HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto },out var faxTools,out var faxHeader);
        AddFaxSchedule(faxHeader);
        InitializeNoaaWeather(weatherTabs);
        ModeFields(faxTools,("IOC",ioc),("Lines/min",lpm),("Tone offset Hz",offset),("Slant ppm",ppm),("Shift pixels",align));
        faxHeader.Children.Add(faxStatus);
        faxStatus.Text="Manual start · use USB with a clear 1500–2300 Hz fax tone, or open an audio WAV";
        ModeButton(faxTools,"Start image",()=>{
            if(rfMode&&receiver.AppliedChannel?.Mode!="USB")
                throw new IOException("Select USB before starting an SDR weather fax.");
            var decoder=new WeatherFax((int)ioc.SelectedItem,(int)lpm.SelectedItem,
                ModeNumber(offset,"Tone offset",-300,300),ModeNumber(ppm,"Slant",-10000,10000));
            decoder.Line+=line=>{if(faxLines.Count<2400)faxLines.Add(line);};
            lock(receiveModeSync){faxLines.Clear();weatherFax=decoder;}
            displayedFaxRows=0;faxShift=0;faxImage.Source=null;
            faxStatus.Text="Receiving · manual start";
        });
        ModeButton(faxTools,"Stop",()=>{lock(receiveModeSync)weatherFax=null;faxStatus.Text="Stopped";});
        ModeButton(faxTools,"Align",()=>{faxShift=ModeNumber(align,"Shift",-1809,1809);DrawFax(true);});
        ModeButton(faxTools,"Save PNG…",()=>{
            DrawFax(true);
            if(faxImage.Source is not BitmapSource bitmap)throw new IOException("Capture at least one line first.");
            var dialog=new SaveFileDialog{Filter="PNG image|*.png",FileName="MRS-WEFAX-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")};
            if(dialog.ShowDialog(this)!=true)return;
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var output=File.Create(dialog.FileName);encoder.Save(output);
        });

        railMessages.ConfigureWorkspace("RadioData");
        AddModePage((TabControl)ProfessionalTab.Content,"Railroad",railMessages,out var railTools,out var railHeader);

        railStatus.Text="NFM · tune the applicable channel, then enable railroad decoding";
        railHeader.Children.Add(railStatus);
        var railToggle=new CheckBox{Content="Decode HOT / EOT",Foreground=Brushes.Gainsboro,Margin=new(6)};
        railTools.Children.Add(railToggle);
        railToggle.Checked+=(_,_)=>{railEnabled=true;UpdateDataCapture();};
        railToggle.Unchecked+=(_,_)=>{railEnabled=false;ResetAdditionalReceive(false);UpdateDataCapture();};
        ModeButton(railTools,"Tune HOT",()=>{StopRailAuto("stopped by manual tuning.");TuneRail(452937500);});((Button)railTools.Children[^1]).ToolTip="HOT (head of train) 452.9375 MHz";
        ModeButton(railTools,"Tune EOT",()=>{StopRailAuto("stopped by manual tuning.");TuneRail(457937500);});((Button)railTools.Children[^1]).ToolTip="EOT (end of train) 457.9375 MHz";
        // 0.63.0 (owner, Dec 20): AAR channel drop-down + Tune to the right of the HOT / EOT buttons.
        var aar=new ComboBox{Width=230,Margin=new(3),VerticalAlignment=VerticalAlignment.Center,ToolTip="AAR railroad channels 07-97 (160.215-161.565 MHz, 15 kHz steps), DPU telemetry, and your own presets with protocol Railroad (Edit presets)."};
        void RefreshAar(){var keep=(aar.SelectedItem as RailChannel)?.Hz;var list=RailChannels.Standard().Concat(localPresets.Where(p=>p.Protocol.Equals("Railroad",StringComparison.OrdinalIgnoreCase)).Select(p=>new RailChannel($"{p.Name} · {p.Hz/1e6:0.0000} MHz (yours)",p.Hz))).OrderBy(c=>c.Hz).ToArray();aar.ItemsSource=list;aar.SelectedItem=list.FirstOrDefault(c=>c.Hz==keep)??list.FirstOrDefault(c=>c.Hz==160230000)??list.FirstOrDefault();}
        RefreshAar();refreshPresetBars.Add(RefreshAar);railTools.Children.Add(aar);
        ModeButton(railTools,"Tune",()=>{if(aar.SelectedItem is RailChannel c){StopRailAuto("stopped by manual tuning.");TuneRail(c.Hz);}});
        ModeButton(railTools,"Edit presets",()=>EditListeningPresets());((Button)railTools.Children[^1]).ToolTip="Add your local road, dispatcher, yard or detector channels with protocol Railroad.";
        BuildRailBoard(railTools,railHeader);
        monitorOrders.Add(new(railMessages.MonitorGrid,Path.Combine(dataFolder,"rail-monitor-order.json")));

        var surveyBody=new DockPanel();
        DockPanel.SetDock(surveyGraph,Dock.Top);surveyBody.Children.Add(surveyGraph);
        DockPanel.SetDock(cellSurveySummary,Dock.Top);surveyBody.Children.Add(cellSurveySummary);
        foreach(var (header,path,width) in new[]{("Start – end","Range",170.0),("Width","Width",80.0),("Level","Level",70.0),("Over floor","OverFloor",80.0),("First seen","First",80.0),("Last seen","Last",80.0)})
            surveyTable.Columns.Add(new DataGridTextColumn{Header=header,Binding=new System.Windows.Data.Binding(path),Width=width});
        surveyTable.ToolTip="Double-click a carrier to tune to its centre.";
        ClaudeTheme.Darken(surveyTable);
        surveyBody.Children.Add(surveyTable);
        AddModePage(AnalysisTabs,"Cellular survey",surveyBody,out var surveyTools,out var surveyHeader);
        ModeFields(surveyTools,("U.S. reference band",surveyBand),("Above floor dB",surveyMargin));
        surveyTools.Children.Add(surveySweep);
        surveyHeader.Children.Add(cellularSurveyStatus);
        cellularSurveyStatus.Text="Start a live HackRF capture. The survey measures downlink RF energy (no cell or phone identity).";
        ModeButton(surveyTools,"Start survey",()=>{
            if(!rfMode||receiver.IsReplay||!receiver.IsHackRf)throw new IOException("Start the live HackRF receiver first.");
            activeSurveyMargin=ModeNumber(surveyMargin,"Margin",3,30);
            if(surveyBand.SelectedItem is not CellularBand band)return;
            surveyMap=new CellularBandMap(band){MarginDb=activeSurveyMargin};
            surveyCenters=surveySweep.IsChecked==true?CellularBandMap.SweepCenters(band,Math.Min(receiver.AppliedBandwidth,receiver.AppliedRate)):[];
            surveyStep=0;surveyStepFrames=0;surveyStepTarget=0;
            surveyActive=true;surveyGraph.Show(surveyMap);surveyTable.ItemsSource=null;
            if(surveyCenters.Length>1)SurveyTuneStep();
        });
        ModeButton(surveyTools,"Stop",()=>{surveyActive=false;surveyCenters=[];cellularSurveyStatus.Text="Stopped · results kept";});
        ModeButton(surveyTools,"Export CSV",()=>{
            if(surveyMap==null||surveyMap.Carriers.Count==0)throw new InvalidOperationException("No carriers to export yet.");
            var dialog=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName=$"cell-survey-{DateTime.Now:yyyyMMdd-HHmm}.csv"};
            if(dialog.ShowDialog(this)==true)File.WriteAllText(dialog.FileName,surveyMap.Csv());
        });
        surveyTable.MouseDoubleClick+=async (_,_)=>{if(surveyTable.SelectedItem is CellularCarrier c){surveyActive=false;surveyCenters=[];cellularSurveyStatus.Text="Survey stopped · tuning to carrier centre";await LiveTune((long)Math.Round(c.CenterHz/1000)*1000);}};
        surveyBand.SelectionChanged+=(_,_)=>{surveyActive=false;surveyMap=null;surveyCenters=[];surveyGraph.Show(null);surveyTable.ItemsSource=null;cellSurveySummary.Text="";lastSurveyFrame=0;};

        receiver.Spectrum+=bins=>{
            if(!surveyActive || receiver.IsReplay || !receiver.IsHackRf)return;
            lock(frameSync)surveyFrame=(bins,receiver.AppliedFrequency,receiver.AppliedRate,receiver.AppliedBandwidth,Environment.TickCount64);
        };
        receiver.DataSamples+=samples=>{
            if(!railEnabled || receiver.AppliedChannel is not {Mode:"NFM"} ch || RailProfile(ch.Frequency)==null)return;
            var context=RadioContext("rail",ch.Frequency,receiver.IsReplay?receiver.ReplayPosition.TotalSeconds:null);
            lock(receiveModeSync)
            {
                if(!railEnabled)return;
                if(railContext?.Key!=context.Key)NewRailDecoder();
                railContext=context;
                railReceiver.Feed(samples);
            }
        };
        receiver.Audio+=pcm=>{
            if(receiver.AppliedChannel is {Mode:"CW" or "USB" or "LSB" or "AM" or "NFM"} ch)
                FeedAdditionalAudio(pcm,1,RadioContext("audio-modes",ch.Frequency,
                    receiver.IsReplay?receiver.ReplayPosition.TotalSeconds:null),ch.Mode=="USB");
        };
        engine.PcmReady+=(bytes,count,channels,seconds)=>{
            if(!rfMode)FeedAdditionalAudio(bytes.AsSpan(0,count),channels,
                RadioContext("audio-modes",null,packetAudioReplay?seconds:null),true);
        };
        receiver.ChannelChanged+=()=>ResetAdditionalReceive(true);
        receiver.ReplayGap+=()=>ResetAdditionalReceive(true);
        receiver.Ended+=_=>ResetAdditionalReceive(true);
        engine.PcmBoundary+=()=>ResetAdditionalReceive(true);
        engine.Ended+=_=>ResetAdditionalReceive(true);
        Closed+=(_,_)=>ResetAdditionalReceive(true);
    }

    private async void TuneRail(long hz)
    {
        try{await TuneRailCore(hz);}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"Railroad tuning");}
    }
    private async Task TuneRailCore(long hz)
    {
        {
            if(!rfMode || receiver.IsReplay)throw new IOException("Start live SDR reception before tuning.");
            if(!receiver.CanTune(hz))throw new IOException("Frequency is outside the active receiver range.");
            if(trunkRadio.Running||dmrTrunkRadio.Running||lcnSurvey.Running||surveyTuneBusy)StopAllTrunk();
            StopFolderScan("Folder scan stopped for railroad tuning.");
            StopActivity("Scanner stopped for railroad tuning.");
            var channel=new ChannelSettings(hz,"NFM",RailFilterHz);
            if((!receiver.IsHackRf||!receiver.Offset.Enabled)&&channel.Fits(receiver.AppliedFrequency,receiver.AppliedBandwidth))
                receiver.SetChannel(channel);
            else await receiver.Retune(hz,channel);
        }
    }

    // 0.56.1: must be one of ChannelSettings.Widths("NFM"). 0.56.0 used 10 kHz, which NFM does not offer, so
    // "Tune HOT/EOT" failed with "Unsupported channel mode or filter bandwidth". A tighter neighbour filter needs
    // a supported width first (8 kHz is too narrow for 1200-baud FFSK at full deviation).
    internal const int RailFilterHz = 12500;
    internal static string? RailProfile(long? hz) => hz switch {452937500=>"HOT",457937500=>"EOT",_=>null};

    private void NewRailDecoder()
    {
        railValidTotal+=railReceiver.ValidFrames;railCorrectedTotal+=railReceiver.CorrectedFrames;railHotTotal+=railReceiver.HotFrames;railFailedTotal+=railReceiver.FailedChecks;
        railReceiver=new RailDecoder{KnownUnit=unit=>RailUnits.Known(unit,DateTimeOffset.UtcNow)};
        // EOT frames are only meaningful on 457.9375 and HOT frames on 452.9375; the other framing is ignored per channel.
        railReceiver.Frame+=frame=>{
            if(railContext is not {} context || RailProfile(context.FrequencyHz)!="EOT")return;
            if(railPending.Count>=128)railPending.Dequeue();
            int unit=frame.Field(7,17);var now=DateTimeOffset.UtcNow;Interlocked.Exchange(ref railEotTick,Environment.TickCount64);
            railPending.Enqueue(new PacketObservation(now,context.Source,context.Replay,context.FrequencyHz,
                context.PositionSeconds,frame.Corrected>0?$"BCH corrected ({frame.Corrected} bit{(frame.Corrected==1?"":"s")})":"BCH accepted",unit.ToString(CultureInfo.InvariantCulture),
                "","","EOT",frame.Summary()+RailUnits.ObserveEot(unit,now,frame.Pressure,frame.Motion,frame.Corrected,!context.Replay),null,frame.Raw,"Railroad EOT",true,SourceKey:context.Key));
        };
        railReceiver.Hot+=frame=>{
            if(railContext is not {} context || RailProfile(context.FrequencyHz)!="HOT")return;
            if(railPending.Count>=128)railPending.Dequeue();
            var now=DateTimeOffset.UtcNow;Interlocked.Exchange(ref railHotTick,Environment.TickCount64);
            railPending.Enqueue(new PacketObservation(now,context.Source,context.Replay,context.FrequencyHz,
                context.PositionSeconds,"Repeats agree (check unverified)",frame.Unit.ToString(CultureInfo.InvariantCulture),
                "","","HOT",frame.Summary+RailUnits.ObserveHot(frame.Unit,now,!context.Replay),null,frame.Raw,"Railroad HOT",true,SourceKey:context.Key));
        };
    }

    private void ResetAdditionalReceive(bool audio)
    {
        lock(receiveModeSync)
        {
            railContext=null;
            if(!audio)return;
            conversationCw?.FlushCharacter();
            conversationCw=null;weatherFax=null;sstvDecoder=null;rttyReceiver=null;audioModeSource=null;sstvAudioContext=null;
        }
    }

    private void FeedAdditionalAudio(ReadOnlySpan<byte> pcm,int channels,PacketContext context,bool faxCompatible)
    {
        lock(receiveModeSync)
        {
            if(conversationCw==null&&weatherFax==null&&sstvDecoder==null&&rttyReceiver==null)return;
            if(audioModeSource!=null&&audioModeSource!=context.Key)
            {
                conversationCw?.FlushCharacter();
                conversationCw=null;weatherFax=null;sstvDecoder=null;rttyReceiver=null;audioModeSource=null;sstvAudioContext=null;
                return;
            }
            audioModeSource=context.Key;
            sstvAudioContext=context;
            int stride=2*channels;
            for(int i=0;i+stride<=pcm.Length;i+=stride)
            {
                double value=0;
                for(int ch=0;ch<channels;ch++)
                    value+=System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(pcm[(i+2*ch)..]);
                value/=32768*channels;
                conversationCw?.Feed(value);
                sstvDecoder?.Feed(value);
                rttyReceiver?.Feed(value);
                if(faxCompatible&&faxLines.Count<2400)weatherFax?.Feed(value);
            }
        }
    }

    private void DrawFax(bool force)
    {
        byte[][] lines;
        lock(receiveModeSync)
        {
            if(!force&&faxLines.Count==displayedFaxRows)return;
            lines=faxLines.ToArray();
        }
        if(lines.Length==0)return;
        int width=lines[0].Length;
        var image=new byte[width*lines.Length];
        int shift=(faxShift%width+width)%width;
        for(int n=0;n<lines.Length;n++)
        {
            lines[n].AsSpan(shift).CopyTo(image.AsSpan(width*n));
            lines[n].AsSpan(0,shift).CopyTo(image.AsSpan(width*(n+1)-shift));
        }
        faxImage.Source=BitmapSource.Create(width,lines.Length,96,96,PixelFormats.Gray8,null,image,width);
        displayedFaxRows=lines.Length;
    }

    private void TickAdditionalReceive()
    {
        TickWeather();
        TickSstv();
        TickRtty();
        PacketObservation[] packets;
        string text, railCounts;
        bool cwRunning, faxRunning;
        lock(receiveModeSync)
        {
            packets=railPending.ToArray();railPending.Clear();
            railCounts=!railEnabled?RailIdle:$"{(railContext is {} rc&&RailProfile(rc.FrequencyHz) is string mode?"On "+mode:"Decode on · tune 452.9375 (HOT) or 457.9375 (EOT), NFM")} · EOT {railValidTotal+railReceiver.ValidFrames} (+{railCorrectedTotal+railReceiver.CorrectedFrames} corrected) · HOT {railHotTotal+railReceiver.HotFrames}";railFailedShown=railFailedTotal+railReceiver.FailedChecks;
            text=cwPending.ToString();cwPending.Clear();
            cwRunning=conversationCw!=null;faxRunning=weatherFax!=null;
        }
        foreach(var packet in packets)railMessages.Add(packet);
        railCounts+=RailAutoStatus(Environment.TickCount64);
        if(railStatus.Text!=railCounts)railStatus.Text=railCounts;
        // 0.58.0: rejected sync matches are mostly noise; the count moves to the tooltip.
        string railTip=$"Sync matches that failed the error check: {railFailedShown} (mostly noise; not frames).";if(!Equals(railStatus.ToolTip,railTip))railStatus.ToolTip=railTip;
        TickRailBoard();
        if(text.Length>0)
        {
            cwTranscript.AppendText(text);
            if(cwTranscript.Text.Length>30000)cwTranscript.Text=cwTranscript.Text[^24000..];
            cwTranscript.ScrollToEnd();
        }
        if(!cwRunning&&cwStatus.Text.StartsWith("Decoding",StringComparison.Ordinal))cwStatus.Text="Stopped · source changed";
        DrawFax(false);
        if(faxRunning)faxStatus.Text=displayedFaxRows>=2400?"Image limit reached · save or start a new image":$"Receiving · {displayedFaxRows} lines";
        else if(faxStatus.Text.StartsWith("Receiving",StringComparison.Ordinal))faxStatus.Text=$"Stopped · {displayedFaxRows} lines retained";
        if(!surveyActive||Environment.TickCount64<nextSurveyAt)return;
        nextSurveyAt=Environment.TickCount64+500;
        ShowCellularActivity();
    }

    private void ShowCellularActivity()
    {
        (float[] Bins,long Center,int Rate,double Usable,long Stamp)? frame;
        lock(frameSync)frame=surveyFrame;
        if(!rfMode||receiver.IsReplay||!receiver.IsHackRf||frame is not {} snapshot||
            Environment.TickCount64-snapshot.Stamp>1500||snapshot.Center!=receiver.AppliedFrequency||
            snapshot.Rate!=receiver.AppliedRate||snapshot.Usable!=receiver.AppliedBandwidth)
        {
            cellularSurveyStatus.Text=surveyStepTarget!=0?"Sweeping · waiting for the HackRF to settle":"Waiting for a fresh live HackRF spectrum";
            return;
        }
        if(snapshot.Stamp==lastSurveyFrame||surveyMap==null)return;
        lastSurveyFrame=snapshot.Stamp;
        if(surveyStepTarget!=0&&Math.Abs(snapshot.Center-surveyStepTarget)>2000)return;
        if(!surveyMap.Update(snapshot.Bins,snapshot.Center,snapshot.Rate,snapshot.Usable,DateTimeOffset.UtcNow))
        {
            cellularSurveyStatus.Text="The selected band is outside the usable capture. Tune into the band, or tick Sweep whole band.";
            return;
        }
        surveyGraph.Show(surveyMap);
        var selected=surveyTable.SelectedItem as CellularCarrier;
        surveyTable.ItemsSource=surveyMap.Carriers.ToArray();
        if(selected!=null)surveyTable.SelectedItem=surveyMap.Carriers.FirstOrDefault(c=>c.LowHz<selected.HighHz&&c.HighHz>selected.LowHz);
        string sweep=surveyCenters.Length>1?$" · sweep step {surveyStep+1}/{surveyCenters.Length}":"";
        cellularSurveyStatus.Text=FormattableString.Invariant(
            $"{surveyMap.Band} · coverage {surveyMap.Coverage:P0} · floor {surveyMap.Floor:0.0} dB · threshold +{surveyMap.MarginDb:0} dB{sweep}");
        cellSurveySummary.Text=(surveyMap.Carriers.Count==0?$"No 100 kHz slices exceeded the floor by {surveyMap.MarginDb:0} dB yet.":
            $"{surveyMap.Carriers.Count} carrier{(surveyMap.Carriers.Count==1?"":"s")} found (approximate edges, 100 kHz resolution; protocol and operator unidentified).")+
            (surveyMap.SpurCount>0?$" {surveyMap.SpurCount} narrow spike{(surveyMap.SpurCount==1?"":"s")} (under 25 kHz, likely spurs) hidden.":"")+
            (surveyMap.Coverage<.95&&surveyCenters.Length<2?" Grey areas were not captured: tick Sweep whole band to step across it.":"");
        if(surveyCenters.Length>1&&++surveyStepFrames>=4)
        {
            surveyStep=(surveyStep+1)%surveyCenters.Length;
            SurveyTuneStep();
        }
    }

    private async void SurveyTuneStep()
    {
        if(!surveyActive||surveyCenters.Length==0)return;
        surveyStepFrames=0;
        long capture=surveyCenters[surveyStep];
        surveyStepTarget=capture;
        long listen=capture-(receiver.IsHackRf?receiver.Offset.Hz:0);
        if(Math.Abs(receiver.AppliedFrequency-capture)<=2000)return;
        await LiveTune(listen);
        if(Math.Abs(receiver.AppliedFrequency-capture)>2000&&surveyActive)
        {
            // The receiver chose its own capture centre (offset rules); follow it rather than stalling.
            surveyStepTarget=receiver.AppliedFrequency;
        }
    }
}