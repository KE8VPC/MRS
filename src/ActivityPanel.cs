using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MRS;
// Scan tab, compact layout (UI audit #51/#52): actions first, options two per row, inline listen/scan rows,
// explanations in tooltips and the Help "Scanning" page.
public sealed class ActivityPanel:UserControl
{
    private ActivityOptions options=new();private string? path;private bool loading;
    private readonly CheckBox automatic=new(){Content="Auto RF squelch",ToolTip="Starting the scanner turns this on. Uncheck to use the Receiver tab's manual threshold; disable RF squelch there to bypass audio muting.",Foreground=Brushes.White,Margin=new Thickness(0,6,14,0)};
    private readonly TextBlock status=new(){Text="Start a live SDR receiver to measure the floor.",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSteelBlue,Margin=new Thickness(0,6,0,2)};
    private readonly TextBlock levels=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSteelBlue,FontSize=11};
    private readonly Button start=new(){Content="Start",ToolTip="Locks the visible RF span and uses the receiver's mode and filter. Strongest qualified signal first; stays until quiet. Live SDR only."},stop=new(){Content="Stop"},skip=new(){Content="Skip",ToolTip="Ignore this channel until Stop/Start or Clear ignored."};
    private readonly CheckBox hold=new(){Content="Hold",ToolTip="Stay on this frequency.",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0)};
    internal ActivityOptions Options=>options;
    internal event Action? StartRequested,StopRequested,SkipRequested,ClearIgnoredRequested,RecalibrateRequested;
    internal event Action<bool>? HoldChanged;
    internal event Action<ActivityOptions>? Changed;
    internal event Action<long>? TuneRequested;
    private readonly List<Action> load=[];
    private static readonly Brush Amber=new SolidColorBrush(Color.FromRgb(232,176,74));
    public ActivityPanel()
    {
        var body=new StackPanel{Margin=new Thickness(8)};Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Button AddButton(Panel panel,Button button,Action? click=null){button.Margin=new Thickness(0,0,6,0);button.Padding=new Thickness(8,3,8,3);if(click!=null)button.Click+=(_,_)=>click();panel.Children.Add(button);return button;}
        Grid Line(params GridLength[] widths){var g=new Grid{Margin=new Thickness(0,6,0,0)};foreach(var w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w});body.Children.Add(g);return g;}
        T Put<T>(Grid g,int column,T element) where T:UIElement{Grid.SetColumn(element,column);g.Children.Add(element);return element;}
        var auto=GridLength.Auto;var star=new GridLength(1,GridUnitType.Star);

        // Actions first, so Start/Stop are always visible.
        var header=new DockPanel();body.Children.Add(header);
        var help=HelpWindow.HelpButton("scanning.md","Scanner: how scanning, skip, hold and automatic squelch work.");DockPanel.SetDock(help,Dock.Right);header.Children.Add(help);
        header.Children.Add(new TextBlock{Text="RF activity scanner · live SDR only",Foreground=Brushes.LightSteelBlue,FontSize=12,VerticalAlignment=VerticalAlignment.Center});
        var actions=new WrapPanel{Margin=new Thickness(0,6,0,0)};body.Children.Add(actions);
        AddButton(actions,start);AddButton(actions,stop);AddButton(actions,skip);
        var clear=AddButton(actions,new Button{Content="Clear ignored"});var reset=AddButton(actions,new Button{Content="Recalibrate floor",ToolTip="Measure the noise floor again."});
        actions.Children.Add(hold);
        stop.Click+=(_,_)=>StopRequested?.Invoke();
        skip.Click+=(_,_)=>SkipRequested?.Invoke();clear.Click+=(_,_)=>ClearIgnoredRequested?.Invoke();reset.Click+=(_,_)=>RecalibrateRequested?.Invoke();
        hold.Checked+=(_,_)=>{if(!loading)HoldChanged?.Invoke(true);};hold.Unchecked+=(_,_)=>{if(!loading)HoldChanged?.Invoke(false);};
        body.Children.Add(status);body.Children.Add(levels);

        // Options, two per row.
        var optionRows=new WrapPanel{Margin=new Thickness(0,4,0,0)};body.Children.Add(optionRows);
        optionRows.Children.Add(automatic);
        automatic.Checked+=(_,_)=>Publish(options with{AutoSquelch=true});automatic.Unchecked+=(_,_)=>Publish(options with{AutoSquelch=false});
        load.Add(()=>automatic.IsChecked=options.AutoSquelch);
        void Check(string name,string tip,Func<ActivityOptions,bool> read,Func<ActivityOptions,bool,ActivityOptions> write)
        {var c=new CheckBox{Content=name,ToolTip=tip.Length>0?tip:null,Foreground=Brushes.White,Margin=new Thickness(0,6,14,0)};optionRows.Children.Add(c);load.Add(()=>c.IsChecked=read(options));c.Checked+=(_,_)=>Publish(write(options,true));c.Unchecked+=(_,_)=>Publish(write(options,false));}
        Check("Floor / trigger lines","Show the floor and trigger levels on the spectrum.",s=>s.ShowLines,(s,v)=>s with{ShowLines=v});
        Check("Save discoveries","Save discovered signals to Frequencies.",s=>s.SaveDiscoveries,(s,v)=>s with{SaveDiscoveries=v});
        Check("Discover only","Keep the listening frequency; only record discoveries.",s=>s.DiscoveryOnly,(s,v)=>s with{DiscoveryOnly=v});
        Check("Exclude birdies","Ignore known receiver birdies when discovering.",s=>s.ExcludeBirdies,(s,v)=>s with{ExcludeBirdies=v});
        Check("Birdie markers","Show known birdies on the spectrum.",s=>s.ShowBirdies,(s,v)=>s with{ShowBirdies=v});
        var birdies=new Button{Content="Manage birdies…",Padding=new Thickness(8,2,8,2),Margin=new Thickness(0,4,0,0)};optionRows.Children.Add(birdies);
        birdies.Click+=(_,_)=>
        {
            var editor=new BirdieEditor(options.Birdies??[]){Owner=Window.GetWindow(this)};
            if(editor.ShowDialog()==true&&editor.Result is {} values)
            {
                Publish(options with{Birdies=values});
                try{Save();}catch(Exception ex){status.Text="Birdies active in this session, but settings could not be saved: "+ex.Message;}
            }
        };

        // Listen MHz [box] [Tune]
        var listen=Line(auto,star,auto);
        Put(listen,0,new TextBlock{Text="Listen MHz",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0),ToolTip="Manual tuning stops scanning."});
        var tune=Put(listen,1,new TextBox{ToolTip="Listening frequency in MHz; Enter tunes. Manual tuning stops scanning.",Padding=new Thickness(3,1,3,1)});
        System.Windows.Automation.AutomationProperties.SetName(tune,"Listening frequency in MHz");
        void Tune(){if(FrequencyLibrary.TryFrequency(tune.Text.Trim(),out long hz))TuneRequested?.Invoke(hz);else status.Text="Enter a valid listening frequency in MHz.";}
        tune.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Tune();e.Handled=true;}};
        var tuneButton=Put(listen,2,new Button{Content="Tune",Padding=new Thickness(10,2,10,2),Margin=new Thickness(6,0,0,0)});tuneButton.Click+=(_,_)=>Tune();

        // Scan From [ ] To [ ] MHz [Apply]
        var range=Line(auto,star,auto,star,auto,auto);
        string rangeTip="Scan limits in MHz. Blank uses the visible capture. Apply while stopped; Start also applies edits.";
        Put(range,0,new TextBlock{Text="Scan from",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0),ToolTip=rangeTip});
        var low=Put(range,1,new TextBox{ToolTip="Lower scan frequency, MHz",Padding=new Thickness(3,1,3,1)});
        Put(range,2,new TextBlock{Text="to",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)});
        var high=Put(range,3,new TextBox{ToolTip="Upper scan frequency, MHz",Padding=new Thickness(3,1,3,1)});
        Put(range,4,new TextBlock{Text="MHz",Foreground=Brushes.LightSteelBlue,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,6,0)});
        System.Windows.Automation.AutomationProperties.SetName(low,"Lower scan frequency in MHz");System.Windows.Automation.AutomationProperties.SetName(high,"Upper scan frequency in MHz");
        load.Add(()=>{low.Text=options.ScanLowHz is {} a?(a/1e6).ToString("0.######",System.Globalization.CultureInfo.InvariantCulture):"";high.Text=options.ScanHighHz is {} b?(b/1e6).ToString("0.######",System.Globalization.CultureInfo.InvariantCulture):"";});
        bool ApplyRange()
        {
            long? a=null,b=null;
            if(!string.IsNullOrWhiteSpace(low.Text)){if(!FrequencyLibrary.TryFrequency(low.Text.Trim(),out long hz)){status.Text="Invalid lower scan frequency.";return false;}a=hz;}
            if(!string.IsNullOrWhiteSpace(high.Text)){if(!FrequencyLibrary.TryFrequency(high.Text.Trim(),out long hz)){status.Text="Invalid upper scan frequency.";return false;}b=hz;}
            if(a.HasValue&&b.HasValue&&a>=b){status.Text="Lower scan frequency must be below upper frequency.";return false;}
            Publish(options with{ScanLowHz=a,ScanHighHz=b});return true;
        }
        var applyRange=Put(range,5,new Button{Content="Apply",Padding=new Thickness(10,2,10,2),ToolTip=rangeTip});applyRange.Click+=(_,_)=>ApplyRange();
        start.Click+=(_,_)=>{if(ApplyRange())StartRequested?.Invoke();};
        low.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){ApplyRange();e.Handled=true;}};
        high.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){ApplyRange();e.Handled=true;}};

        // Threshold, timing and channel grid (collapsed).
        var advanced=new StackPanel();
        void Slider(string name,double min,double max,Func<ActivityOptions,double> read,Func<ActivityOptions,double,ActivityOptions> write,string unit)
        {
            var row=new Grid{Margin=new Thickness(0,6,0,0)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(150)});row.ColumnDefinitions.Add(new ColumnDefinition());
            var label=new TextBlock{Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};var slider=new Slider{Minimum=min,Maximum=max,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(slider,1);
            System.Windows.Automation.AutomationProperties.SetName(slider,name);
            SliderWheel.Enable(slider,unit=="dB"?.1:.01);row.Children.Add(label);row.Children.Add(slider);advanced.Children.Add(row);
            load.Add(()=>{slider.Value=read(options);label.Text=$"{name}: {slider.Value:0.##} {unit}";});
            slider.ValueChanged+=(_,_)=>{label.Text=$"{name}: {slider.Value:0.##} {unit}";Publish(write(options,slider.Value));};
        }
        Slider("Above floor",3,30,s=>s.MarginDb,(s,v)=>s with{MarginDb=v},"dB");
        Slider("Min activity",.15,3,s=>s.MinimumSeconds,(s,v)=>s with{MinimumSeconds=v},"s");
        Slider("Resume after quiet",.3,10,s=>s.QuietSeconds,(s,v)=>s with{QuietSeconds=v},"s");
        var gridRow=new WrapPanel{Margin=new Thickness(0,8,0,0)};advanced.Children.Add(gridRow);
        gridRow.Children.Add(new TextBlock{Text="Grid",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0),ToolTip="Channel grid; use the correct spacing for your band. Independent of the receive filter width."});
        var grid=new ComboBox{MinWidth=170,ToolTip="Snapping applies only near an estimated center; otherwise the measured frequency is kept."};double[] choices=[0,1000,2500,5000,6250,12500,25000,50000,100000,200000];
        System.Windows.Automation.AutomationProperties.SetName(grid,"Channel grid");
        foreach(double value in choices)grid.Items.Add(value==0?"Estimate center (no grid)":$"{value/1000:0.###} kHz");
        load.Add(()=>grid.SelectedIndex=Array.IndexOf(choices,options.GridHz));grid.SelectionChanged+=(_,_)=>{if(grid.SelectedIndex>=0)Publish(options with{GridHz=choices[grid.SelectedIndex]});};gridRow.Children.Add(grid);
        gridRow.Children.Add(new TextBlock{Text="Offset",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,6,0)});
        var origin=new TextBox{Width=70,ToolTip="Grid offset in kHz, e.g. 6.25 for centers halfway between 12.5 kHz multiples. Enter applies."};gridRow.Children.Add(origin);
        System.Windows.Automation.AutomationProperties.SetName(origin,"Grid offset in kHz");
        gridRow.Children.Add(new TextBlock{Text="kHz",Foreground=Brushes.LightSteelBlue,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,0,0)});
        load.Add(()=>origin.Text=(options.GridOffsetHz/1000).ToString("0.######",System.Globalization.CultureInfo.InvariantCulture));
        void ApplyOrigin()
        {
            if(double.TryParse(origin.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double khz)&&double.IsFinite(khz)&&Math.Abs(khz)<=1000)
            {Publish(options with{GridOffsetHz=khz*1000});origin.ToolTip="Grid offset in kHz, e.g. 6.25 for centers halfway between 12.5 kHz multiples. Enter applies.";}
            else origin.ToolTip="Enter a finite offset between -1000 and 1000 kHz.";
        }
        origin.LostKeyboardFocus+=(_,_)=>ApplyOrigin();
        origin.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){ApplyOrigin();e.Handled=true;}};
        body.Children.Add(new Expander{Header="Threshold, timing and channel grid",Foreground=Brushes.White,Content=advanced,Margin=new Thickness(0,8,0,4)});
        Refresh();
    }
    internal void Initialize(string file)
    {
        path=file;
        try{if(File.Exists(file))options=(JsonSerializer.Deserialize<ActivityOptions>(File.ReadAllText(file))??new()).Normalize();}
        catch(Exception ex){status.Text="Scan preferences not restored: "+ex.Message;path=null;}
        Refresh();
    }
    private void Refresh(){loading=true;try{foreach(var action in load)action();}finally{loading=false;}}
    private void Publish(ActivityOptions next){if(loading)return;options=next.Normalize();Changed?.Invoke(options);}
    internal void SetReceiverAuto(bool enabled,double margin,bool lines) { options=(options with{AutoSquelch=enabled,MarginDb=margin,ShowLines=lines}).Normalize(); Refresh(); Changed?.Invoke(options); }
    internal void SetSquelchModel(bool auto,double margin){options=(options with{AutoSquelch=auto,MarginDb=margin,SquelchModel=1}).Normalize();Refresh();Changed?.Invoke(options);try{Save();}catch(IOException){}catch(UnauthorizedAccessException){}}
    internal void EnableAuto(){options=options with{AutoSquelch=true};Refresh();Changed?.Invoke(options);}
    internal void DisableAuto(){options=options with{AutoSquelch=false};Refresh();Changed?.Invoke(options);}
    internal void Save(){if(path!=null){File.WriteAllText(path+".tmp",JsonSerializer.Serialize(options));File.Move(path+".tmp",path,true);}}
    internal void Display(bool live,bool running,bool held,bool hasCurrent,string message,string detail)
    {
        start.IsEnabled=live&&!running;stop.IsEnabled=running;skip.IsEnabled=running&&hasCurrent&&!options.DiscoveryOnly;hold.IsEnabled=running&&!options.DiscoveryOnly;
        loading=true;hold.IsChecked=held;loading=false;status.Text=message;levels.Text=detail;
        // Green only while scanning; a limitation (no live SDR) is amber, idle is neutral (UI audit #52).
        status.Foreground=running?Brushes.LightGreen:!live?Amber:Brushes.LightSteelBlue;
    }
}
