using System.IO;

using System.Text.Json;

using System.Windows;

using System.Windows.Controls;

using System.Windows.Media;

namespace MRS;

public partial class MainWindow

{

    private readonly TriggeredIqRecorder automaticIq=new();

    private readonly VoxMp3Recorder automaticAudio=new();

    private string automaticMessage="";
    private int automaticFormat;private double voxThreshold=-35;private bool voxStereo;

    private readonly ComboBox automaticFormatBox=new(){ItemsSource=new[]{"I/Q (RF trigger)","MP3 audio (VOX)","Both MP3 + I/Q (VOX)"},SelectedIndex=0};

    private sealed record TriggerGate(long Center,int Rate,int Gain,ChannelSettings Channel,double Threshold,DateTimeOffset Updated);

    private TriggerGate? triggerGate;

    private readonly TextBlock automaticIqStatus=new(){Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};

    private Button automaticIqArm=new(){Content="Arm automatic I/Q"},automaticIqStop=new(){Content="Disarm / finish clip"};

    private string automaticFolder="";

    private TriggeredIqOptions automaticOptions=new();

    private sealed record TriggerPreferences(string Folder,TriggeredIqOptions Options,int Format=0,double VoxThreshold=-35,bool Stereo=false);

    private void InitializeTriggeredRecording()

    {

        automaticFolder=Path.Combine(diagnosticWorkspace?dataFolder:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"MRS Recordings","Automatic");

        string settings=Path.Combine(dataFolder,"automatic-iq.json");

        try{if(File.Exists(settings)&&JsonSerializer.Deserialize<TriggerPreferences>(File.ReadAllText(settings)) is {} p){automaticFolder=p.Folder;automaticOptions=p.Options.Normalize();automaticFormat=Math.Clamp(p.Format,0,2);voxThreshold=double.IsFinite(p.VoxThreshold)?Math.Clamp(p.VoxThreshold,-80,-3):-35;voxStereo=p.Stereo;}}catch(Exception ex){Log("Automatic recording preferences: "+ex.Message);}

        var body=TriggeredRecordingHost;var folderRow=new DockPanel{Margin=new Thickness(0,2,0,4)};body.Children.Add(folderRow);var folder=new TextBlock{Text=automaticFolder,Foreground=Brushes.LightSteelBlue,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};

        var choose=new Button{Content="Choose recording folder…"};choose.Content="Change…";choose.ToolTip="Choose the recording folder";choose.Padding=new Thickness(8,2,8,2);choose.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(choose,Dock.Right);folderRow.Children.Add(choose);folderRow.Children.Add(folder);folder.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("Text"){RelativeSource=System.Windows.Data.RelativeSource.Self});

        void Save(){try{AtomicFile.WriteAllText(settings,JsonSerializer.Serialize(new TriggerPreferences(automaticFolder,automaticOptions,automaticFormat,voxThreshold,voxStereo)));}catch(Exception ex){automaticIqStatus.Text="Settings save failed: "+ex.Message;}}

        choose.Click+=(_,_)=>{if(automaticIq.Armed||automaticAudio.Armed)return;var picker=new Microsoft.Win32.OpenFolderDialog();if(picker.ShowDialog(this)==true){folder.Text=automaticFolder=picker.FolderName;Save();}};

        // Number boxes with units instead of full-width sliders; values step in round amounts (UI audit #54/#21).
        var numbers=new WrapPanel{Margin=new Thickness(0,2,0,0)};
        void Slider(string title,double min,double max,Func<TriggeredIqOptions,double> read,Func<TriggeredIqOptions,double,TriggeredIqOptions> set,double wheel,string unit="",string tip="")

        {

            string Shown()=>read(automaticOptions).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
            var label=new TextBlock{Text=title,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,4,0),ToolTip=tip.Length>0?tip:null};
            var box=new TextBox{Width=56,Margin=new Thickness(0,6,3,0),Text=Shown(),ToolTip=(tip.Length>0?tip+"\n":"")+$"{min:0.##} to {max:0.##} {unit}. Enter applies."};
            System.Windows.Automation.AutomationProperties.SetName(box,title);
            numbers.Children.Add(label);numbers.Children.Add(box);numbers.Children.Add(new TextBlock{Text=unit,Foreground=Brushes.LightSteelBlue,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,12,0)});
            void Commit()
            {
                if(double.TryParse(box.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value)&&double.IsFinite(value))
                {value=Math.Clamp(Math.Round(Math.Round(value/wheel)*wheel,6),min,max);automaticOptions=set(automaticOptions,value).Normalize();Save();}
                box.Text=Shown();
            }
            box.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Commit();e.Handled=true;}};box.LostKeyboardFocus+=(_,_)=>Commit();



        }

        body.Children.Add(automaticFormatBox);automaticFormatBox.SelectedIndex=automaticFormat;

        automaticFormatBox.SelectionChanged+=(_,_)=>{if(automaticIq.Armed||automaticAudio.Armed){automaticFormatBox.SelectedIndex=automaticFormat;return;}automaticFormat=automaticFormatBox.SelectedIndex;Save();};

        var voxRow=new WrapPanel{Margin=new Thickness(0,2,0,0)};body.Children.Add(voxRow);
        voxRow.Children.Add(new TextBlock{Text="VOX",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,4,0),ToolTip="Audio VOX threshold; applies on the next Arm."});
        var voxBox=new TextBox{Width=56,Margin=new Thickness(0,6,3,0),Text=voxThreshold.ToString("0",System.Globalization.CultureInfo.InvariantCulture),ToolTip="Audio VOX threshold, -80 to -3 dBFS; applies on the next Arm. Enter applies."};
        System.Windows.Automation.AutomationProperties.SetName(voxBox,"Audio VOX threshold in dBFS");voxRow.Children.Add(voxBox);
        voxRow.Children.Add(new TextBlock{Text="dBFS",Foreground=Brushes.LightSteelBlue,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,12,0)});
        void CommitVox(){if(double.TryParse(voxBox.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value)&&double.IsFinite(value)){voxThreshold=Math.Clamp(Math.Round(value),-80,-3);Save();}voxBox.Text=voxThreshold.ToString("0",System.Globalization.CultureInfo.InvariantCulture);}
        voxBox.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){CommitVox();e.Handled=true;}};voxBox.LostKeyboardFocus+=(_,_)=>CommitVox();
        void VoxVisible()=>voxRow.Visibility=automaticFormatBox.SelectedIndex==0?Visibility.Collapsed:Visibility.Visible;VoxVisible();automaticFormatBox.SelectionChanged+=(_,_)=>VoxVisible();

        var stereo=new CheckBox{Content="Stereo MP3",ToolTip="Stereo MP3 for FM broadcast",IsChecked=voxStereo,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,0,0)};voxRow.Children.Add(stereo);stereo.Checked+=(_,_)=>{voxStereo=true;Save();};stereo.Unchecked+=(_,_)=>{voxStereo=false;Save();};

        body.Children.Add(numbers);
        Slider("Pre-trigger",0,3,p=>p.PreSeconds,(p,v)=>p with{PreSeconds=v},.1,"s","Audio kept from before the trigger (64 MB cap).");

        Slider("Tail",.2,15,p=>p.TailSeconds,(p,v)=>p with{TailSeconds=v},.1,"s","Quiet time recorded after the signal ends.");

        Slider("Max clip",1,300,p=>p.MaximumSeconds,(p,v)=>p with{MaximumSeconds=v},1,"s","Longest single clip; longer activity continues in a new clip.");

        Slider("Limit",64,16384,p=>p.BudgetMb,(p,v)=>p with{BudgetMb=(int)v},64,"MB","Storage limit per recorder; recording disarms before exceeding it.");


        var actions=new WrapPanel{Margin=new Thickness(0,8,0,0)};actions.Children.Add(automaticIqArm);actions.Children.Add(automaticIqStop);automaticIqStatus.VerticalAlignment=VerticalAlignment.Center;automaticIqStatus.Margin=new Thickness(8,0,0,0);actions.Children.Add(automaticIqStatus);body.Children.Add(actions);

        automaticIqArm.Click+=(_,_)=>

        {

            try

            {

                automaticMessage="";
                if(automaticFormat!=1&&(!ActivityLive||receiver.IsRecording))throw new InvalidOperationException("Start live SDR and finish manual I/Q recording first.");

                if(automaticFormat==1&&!engine.Active)throw new InvalidOperationException("Start a listening source before arming MP3 VOX.");

                if(automaticFormat==0&&(Volatile.Read(ref triggerGate) is not {} g||DateTimeOffset.UtcNow-g.Updated>TimeSpan.FromSeconds(2)))throw new InvalidOperationException("Wait for RF noise-floor calibration before arming I/Q.");

                if(automaticFormat!=0)automaticAudio.Arm(automaticFolder,workspaceSlot,new(voxThreshold,automaticOptions.PreSeconds,automaticOptions.TailSeconds,automaticOptions.MaximumSeconds,automaticOptions.BudgetMb,voxStereo));

                try{if(automaticFormat!=1)automaticIq.Arm(automaticFolder,workspaceSlot,new(3,DateTimeOffset.UtcNow,receiver.AppliedChannel!.Mode=="WFM",receiver.RequestedGain,recoveryPlan?.Identity,receiver.AppliedChannel.Mode,receiver.SamplingMode,receiver.Backend,receiver.AppliedPpm),automaticOptions);}catch{automaticAudio.Disarm();throw;}Save();



            }

            catch(Exception ex){automaticMessage=ex.Message;automaticIqStatus.Text=ex.Message;Log("Automatic recording: "+ex.Message);}

        };

        automaticIqStop.Click+=(_,_)=>{automaticMessage="";automaticIq.Disarm();automaticAudio.Disarm();};

        engine.RecordingAudio+=(pcm,channels)=>automaticAudio.Feed(pcm,pcm.Length,channels,$"{(receiver.IsReplay?"replay":"source")}:{Interlocked.Read(ref session)}:{FollowingAudioHz}:{receiver.AppliedChannel?.Mode}",rfMode?FollowingAudioHz:0);

        engine.PcmBoundary+=automaticAudio.Boundary;

        receiver.TriggeredIq+= (frame,db)=>

        {

            var g=Volatile.Read(ref triggerGate);

            bool valid=g!=null&&g.Center==frame.Frequency&&g.Rate==frame.Rate&&g.Gain==frame.Gain&&g.Channel==frame.Channel&&DateTimeOffset.UtcNow-g.Updated<TimeSpan.FromSeconds(2);

            automaticIq.Feed(frame,Volatile.Read(ref automaticFormat)==2?automaticAudio.SignalOpen:valid&&double.IsFinite(db)&&db>=g!.Threshold);

        };

        receiver.Ended+=_=>{automaticIq.Disarm("Disarmed - receiver ended");automaticAudio.Disarm("Disarmed - receiver ended");};

    }

    private void UpdateTriggerGate()

    {

        Volatile.Write(ref triggerGate,ActivityLive&&activity.Ready&&receiver.AppliedChannel is {} ch?new(receiver.AppliedFrequency,receiver.AppliedRate,receiver.AppliedGain,ch,activity.ChannelThresholdDb,DateTimeOffset.UtcNow):null);

    }

    private void RefreshTriggeredRecording()

    {

        automaticIqArm.Content=automaticFormat==0?"Arm automatic I/Q":automaticFormat==1?"Arm MP3 VOX":"Arm MP3 + I/Q VOX";

        automaticIqArm.IsEnabled=(automaticFormat==1?engine.Active:ActivityLive&&!receiver.IsRecording)&&!automaticIq.Armed&&!automaticAudio.Armed;

        automaticIqStop.IsEnabled=automaticIq.Armed||automaticAudio.Armed;

        automaticFormatBox.IsEnabled=!automaticIq.Armed&&!automaticAudio.Armed;

        if(automaticFormat==2&&automaticIq.Armed&&!automaticAudio.Armed)automaticIq.Disarm("Disarmed · audio VOX stopped");

        if(automaticFormat==2&&automaticAudio.Armed&&!automaticIq.Armed)automaticAudio.Disarm("Disarmed - I/Q recorder stopped");
        automaticIqStatus.Text=automaticFormat==0?$"{automaticIq.Status}\n{automaticIq.Clips} I/Q clips · {automaticIq.TotalBytes/1000000.0:0.0} MB":$"{automaticAudio.Status}\n{automaticAudio.Clips} MP3 clips · {automaticAudio.Bytes/1000000.0:0.0} MB"+(automaticFormat==2?$"\n{automaticIq.Status} · {automaticIq.Clips} I/Q clips":"");
        if(automaticMessage.Length>0)automaticIqStatus.Text=automaticMessage+"\n"+automaticIqStatus.Text;

    }

}
