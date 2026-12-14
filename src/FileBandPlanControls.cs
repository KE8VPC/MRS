using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MRS;
public partial class MainWindow
{
    private TabItem? bandplansTab;private bool updatingBandList;private CsvBandPlans? filePlans;private P25BandCollector? siteCollector;private string bandSettingsPath="";
    private readonly TextBlock bandFolderPath=new(){Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap,MaxWidth=450};private readonly StackPanel bandList=new();private readonly TextBlock bandStatus=new(){Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap};
    private readonly CheckBox collectP25=new(){Content="Collect P25 site plans",ToolTip="Collect validated live P25 site bandplans into the P25 sites group (updates every 5 seconds).",Foreground=Brushes.White};
    private sealed record BandPreferences(string Root,string[] Hidden,bool Uplinks,bool Grid,bool Collect);
    private void InitializeFilePlans()
    {
        bandSettingsPath=Path.Combine(dataFolder,"bandplans.json");BandPreferences? saved=null;try{if(File.Exists(bandSettingsPath))saved=JsonSerializer.Deserialize<BandPreferences>(File.ReadAllText(bandSettingsPath));}catch(Exception ex){Log("Bandplan settings: "+ex.Message);}
        string root=saved?.Root??Path.Combine(diagnosticWorkspace?dataFolder:AppContext.BaseDirectory,"bandplans");
        var host=new DockPanel{Margin=new Thickness(0,4,0,0)};var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);host.Children.Add(top);
        var up=new CheckBox{Content="Uplinks",ToolTip="Also show repeater input (uplink) frequencies.",Foreground=Brushes.White,IsChecked=saved?.Uplinks==true};var grid=new CheckBox{Content="Calculated grid",ToolTip="Gray dashed markers: calculated channel grid, not observed.",Foreground=Brushes.White,IsChecked=saved?.Grid==true};collectP25.IsChecked=saved?.Collect==true;
        var optionRow=new WrapPanel();top.Children.Add(optionRow);
        var actions=new WrapPanel();top.Children.Add(new Expander{Header="Files and tools",Foreground=Brushes.White,Content=actions,IsExpanded=false,Margin=new Thickness(0,6,0,4),ToolTip="New, edit, duplicate, import, export or delete plans; reload CSV edits; open or choose the bandplans folder."});AddBandManagerActions(actions);actions.Children.Add(bandFolderPath);
        void Button(string title,Action action){var b=new Button{Content=title,Margin=new Thickness(0,0,8,6)};b.Click+=(_,_)=>{try{action();}catch(Exception ex){bandStatus.Text=ex.Message;}};actions.Children.Add(b);}
        Button("Add reference channels to frequencies",ImportReferenceChannels);Button("Reload CSV",()=>ReloadFilePlans());Button("Create missing reference CSVs",()=>{if(filePlans!=null){CsvBandPlans.Seed(filePlans.Root);DiscoveryReferences.Seed(filePlans.Root);ReloadFilePlans();}});Button("Open folder",()=>{if(filePlans!=null)Process.Start(new ProcessStartInfo(filePlans.Root){UseShellExecute=true});});
        Button("Choose folder…",()=>{var picker=new Microsoft.Win32.OpenFolderDialog{Title="Choose editable bandplans folder"};if(picker.ShowDialog(this)==true){siteCollector?.Flush(true);SetRoot(picker.FolderName,null);SaveBandSettings();}});

        foreach(var c in new[]{up,grid,collectP25}){c.Margin=new Thickness(0,3,12,3);optionRow.Children.Add(c);}
        bandStatus.FontSize=11;bandStatus.Margin=new Thickness(0,0,0,4);top.Children.Add(bandStatus);
        // One bandplan manager in the third-row sidebar tab; the existing six tabs retain their positions.
        host.Children.Add(new Expander{Header="Plans",Foreground=Brushes.White,Content=bandList,IsExpanded=false});DisplayControls.BandManagerHost.Content=host;DisplayControls.ManagePlansRequested+=ShowBandManager;
        bandplansTab=new TabItem{Header="Bandplans",Content=new ScrollViewer{Content=DisplayControls.TakeBandplanControls(),VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};SidebarTabs.Items.Add(bandplansTab);DisplayTab.ToolTip="Display only: spectrum detail, view, colors and smoothing; does not retune or change audio.";
        void Changed(){if(filePlans==null)return;filePlans.Uplinks=up.IsChecked==true;filePlans.Grid=grid.IsChecked==true;if(siteCollector!=null)siteCollector.Enabled=collectP25.IsChecked==true;SaveBandSettings();Spectrum.InvalidateVisual();}
        foreach(var c in new[]{collectP25,up,grid}){c.Checked+=(_,_)=>Changed();c.Unchecked+=(_,_)=>Changed();}
        void SetRoot(string path,BandPreferences? preferences){filePlans=new(path){Hidden=preferences?.Hidden.ToHashSet()??new(),Uplinks=up.IsChecked==true,Grid=grid.IsChecked==true};siteCollector=new(path){Enabled=collectP25.IsChecked==true};Spectrum.FilePlans=filePlans;ReloadFilePlans();}
        try{DiscoveryReferences.Seed(root);RailroadPlan.SeedExpanded(root);BroadcastChannels.Seed(root);}catch(Exception ex){Log("Expanded railroad references: "+ex.Message);}if(diagnosticWorkspace){CsvBandPlans.Seed(root);}SetRoot(root,saved);SaveBandSettings();
        DisplayControls.Changed+=settings=>{updatingBandList=true;try{foreach(var c in bandList.Children.OfType<CheckBox>())if(c.Tag is string p&&LegacyReference(p))c.IsChecked=ReferenceShown(p,settings);}finally{updatingBandList=false;}};
        receiver.ChannelChanged+=()=>Dispatcher.BeginInvoke(()=>siteCollector?.Reset());receiver.ReplayGap+=()=>Dispatcher.BeginInvoke(()=>siteCollector?.Reset());receiver.Ended+=_=>Dispatcher.BeginInvoke(()=>siteCollector?.Reset());
    }
    private static bool LegacyReference(string plan)=>plan is "reference/us" or "reference/arrl" or "reference/nifog" or "reference/tv";
    private static bool ReferenceShown(string p,DisplaySettings s)=>p switch{"reference/us"=>s.ShowBandPlan,"reference/arrl"=>s.ShowArrlPlan,"reference/nifog"=>s.ShowNifogPlan,"reference/tv"=>s.ShowTvPlan,_=>true};
    private void SaveBandSettings(){if(filePlans==null)return;try{File.WriteAllText(bandSettingsPath,JsonSerializer.Serialize(new BandPreferences(filePlans.Root,filePlans.Hidden.ToArray(),filePlans.Uplinks,filePlans.Grid,collectP25.IsChecked==true)));}catch(Exception ex){bandStatus.Text="Could not save settings: "+ex.Message;}}
    private void ReloadFilePlans()
    {
        if(filePlans==null)return;filePlans.Reload();bandList.Children.Clear();string? lastGroup=null;
        foreach(string plan in filePlans.Plans.OrderBy(p=>PlanNames.GroupOrder(PlanNames.Group(p))).ThenBy(p=>p,StringComparer.OrdinalIgnoreCase)){string group=PlanNames.Group(plan);if(group!=lastGroup){bandList.Children.Add(new TextBlock{Text=group,Foreground=Brushes.LightSteelBlue,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,lastGroup==null?2:8,0,2)});lastGroup=group;}var c=new CheckBox{Content=PlanNames.Group(plan)=="Reference"?PlanNames.Friendly(plan).Replace("Reference · ",""):PlanNames.Friendly(plan),Tag=plan,ToolTip="Folder: "+plan,IsChecked=LegacyReference(plan)?ReferenceShown(plan,Spectrum.Settings):!filePlans.Hidden.Contains(plan),Foreground=Brushes.White,Margin=new Thickness(0,4,0,4)};void Changed(){if(updatingBandList)return;if(LegacyReference(plan)){filePlans.Hidden.Remove(plan);DisplayControls.SetReferencePlan(plan,c.IsChecked==true);}else if(c.IsChecked==true)filePlans.Hidden.Remove(plan);else filePlans.Hidden.Add(plan);SaveBandSettings();Spectrum.InvalidateVisual();}c.Checked+=(_,_)=>Changed();c.Unchecked+=(_,_)=>Changed();bandList.Children.Add(c);}Spectrum.InvalidateVisual();RefreshBandStatus();
    }
    private void RefreshBandStatus(){if(filePlans==null)return;bandFolderPath.Text="Folder: "+filePlans.Root;bandStatus.Text=$"{filePlans.Plans.Count} plans · {filePlans.Markers.Count(m=>!m.Uplink)} entries · unresolved observations: {siteCollector?.PendingCount??0}\n{filePlans.Error}\n{siteCollector?.Error}";}
    private void TickFilePlans(){if(siteCollector?.Flush()==true)ReloadFilePlans();RefreshBandStatus();}
    private static readonly Brush TxBrush=new SolidColorBrush(Color.FromRgb(255,85,93)),RxBrush=new SolidColorBrush(Color.FromRgb(67,219,130)),IdleBrush=new SolidColorBrush(Color.FromRgb(115,128,146));
    private bool txIndicatorActive;private long lastLiveFrame;
    private void RefreshRxTxIndicator(){string state=txIndicatorActive?"TX":(!receiver.IsReplay&&rfMode&&DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-Interlocked.Read(ref lastLiveFrame)<1500)?"RX":"Idle";RxTxLabel.Text=state;RxTxLight.Fill=state=="TX"?TxBrush:state=="RX"?RxBrush:IdleBrush;RxTxPanel.ToolTip=state=="TX"?"Transmitter reports active; not confirmation of radiated RF":state=="RX"?"Live receiver is delivering samples":"Receiver stopped, awaiting samples, or replaying";System.Windows.Automation.AutomationProperties.SetName(RxTxPanel,state);}
}
