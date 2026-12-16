using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
namespace MRS;

public partial class MainWindow
{
 private readonly DataGrid idsGrid=new(){AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,Background=Brushes.White,Foreground=Brushes.Black,SelectionMode=DataGridSelectionMode.Extended};
 private readonly TextBox idsFilter=new(){Width=220,ToolTip="Search ID, alias, tags or notes"};private readonly ComboBox idsSystem=new(){Width=330},idsKind=new(){Width=110,ItemsSource=new[]{"All kinds","Talkgroup","Radio"},SelectedIndex=0};
 private readonly TextBlock idsStatus=new(){Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap,Margin=new(0,4,0,4)};
 private TabItem? idsTab;private int idsShownVersion=-1;private bool idsEditing;private DispatcherTimer? idsSaveTimer;
 // Audit C6: each window uses its own IDs store. Normal launches share the real list; diagnostic and smoke
 // workspaces get an isolated list in their own data folder, so the real UI can be tested without touching user data.
 private IdsBook ids=IdsBook.Shared;
 private const string IdsAllSystems="All systems";
 private void InitializeIds()
 {
  // Diagnostic / smoke-test workspaces never touch the user's real IDs list (0.55.2 field: a P25 smoke wrote synthetic IDs).
  if(diagnosticWorkspace)ids=new IdsBook(Path.Combine(dataFolder,"ids.json"));
  else if(Environment.GetCommandLineArgs().Length>1)ids=new IdsBook(Path.Combine(Path.GetTempPath(),$"mrs-ids-{Environment.ProcessId}-{workspaceSlot}","ids.json"));
  var book=ids;book.Load();
  var body=new DockPanel{Margin=new(8)};var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
  var row=new WrapPanel();top.Children.Add(row);void Text(string t)=>row.Children.Add(new TextBlock{Text=t,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new(4)});
  Text("Search");row.Children.Add(idsFilter);Text("System");row.Children.Add(idsSystem);row.Children.Add(idsKind);
  var actions=new WrapPanel();top.Children.Add(actions);void Button(string name,Action action){var b=new Button{Content=name,Foreground=Brushes.Black,Padding=new(8,4,8,4),Margin=new(0,4,6,4)};actions.Children.Add(b);b.Click+=(_,_)=>{try{action();}catch(Exception ex){idsStatus.Text=ex.Message;}};}
  Button("Import CSV",ImportIdsCsv);Button("Import DSD+ groups / radios",ImportIdsDsd);Button("Export CSV",ExportIdsCsv);Button("Backup all…",BackupIds);Button("Restore backup…",RestoreIds);Button("Delete selected",DeleteIds);
  top.Children.Add(idsStatus);
  top.Children.Add(new TextBlock{Text="Talkgroups and radio IDs are recorded automatically from validated DMR, Capacity Plus, Connect Plus, Tier III, LTR and P25 decodes, grouped by system (the saved site scope without the site). Type an alias, tags, notes or a confidence (Known / Guess) directly in the table. This list stays on this PC: it is never shared, synced or packaged.",Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,6)});
  foreach(var (title,path,edit,width) in new[]{("System","System",false,220.0),("Kind","Kind",false,72),("ID","Id",false,80),("Alias","Alias",true,170),("Last TG","LastTg",false,170),("Notes","Notes",true,220),("Confidence","Confidence",true,90),("Tags","Tags",true,120),("Count","Count",false,62),("Last heard","LastHeard",false,140),("Frequencies","Frequencies",false,150),("Related (newest first)","RelatedView",false,260)})
  {var column=new DataGridTextColumn{Header=title,Binding=new Binding(path){Mode=edit?BindingMode.TwoWay:BindingMode.OneWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},IsReadOnly=!edit,Width=width};
   // Audit batch 1 (Codex C1): the editor enforces the same limits the file uses, so nothing can be typed that would not reload.
   if(edit){var style=new Style(typeof(TextBox));style.Setters.Add(new Setter(TextBox.MaxLengthProperty,path switch{"Alias"=>IdsBook.AliasMax,"Tags"=>IdsBook.TagsMax,"Notes"=>IdsBook.NotesMax,_=>IdsBook.ConfidenceMax}));if(path=="Notes")style.Setters.Add(new Setter(TextBox.AcceptsReturnProperty,true));column.EditingElementStyle=style;}
   // 0.57.0 (UI audit #50): long system names were cut with no way to read them; show the full text on hover.
   if(path is "System" or "Notes" or "RelatedView" or "Frequencies" or "LastTg"){var cell=new Style(typeof(TextBlock));cell.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));cell.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(path)));column.ElementStyle=cell;}
   idsGrid.Columns.Add(column);}
  string? suggested=null;
  {var alertCol=new DataGridTemplateColumn{Header="Alert",Width=46,SortMemberPath="Alert"};var cb=new FrameworkElementFactory(typeof(CheckBox));cb.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,new Binding("Alert"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});cb.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);cb.SetValue(ToolTipProperty,"Play the alert sound when this talkgroup or radio is heard (Call log)");cb.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,new RoutedEventHandler((_,_)=>{book.Touched();idsShownVersion=book.Version;}));alertCol.CellTemplate=new DataTemplate{VisualTree=cb};idsGrid.Columns.Insert(3,alertCol);}
  idsGrid.BeginningEdit+=(_,_)=>idsEditing=true;
  idsGrid.CellEditEnding+=(_,e)=>{idsEditing=false;
   // 0.58.0: a suggested alias that was cancelled is not kept.
   if(e.EditAction==DataGridEditAction.Cancel&&suggested!=null&&e.Row.Item is IdEntry r&&r.Alias==suggested.Trim())r.Alias="";suggested=null;
   Dispatcher.BeginInvoke(()=>{book.Touched();idsShownVersion=book.Version;},DispatcherPriority.Background);};
  // 0.58.0: naming an unnamed radio starts from its most-used talkgroup's alias (owner: avoid mixing up "unit 10" across agencies).
  idsGrid.PreparingCellForEdit+=(_,e)=>{if(Equals(e.Column.Header,"Alias")&&e.Row.Item is IdEntry {Kind:"Radio",Alias.Length:0} r&&e.EditingElement is TextBox tb){string s=book.SuggestAlias(r);if(s.Length>0){suggested=s;tb.Text=s;tb.CaretIndex=s.Length;}}};
  // Talkgroup -> radios heard on it.
  var tgPanel=new StackPanel{Visibility=Visibility.Collapsed,Margin=new(0,6,0,0)};DockPanel.SetDock(tgPanel,Dock.Bottom);
  var tgTitle=new TextBlock{Foreground=Brushes.White,Margin=new(0,0,0,4)};var tgGrid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,MaxHeight=200,Background=Brushes.White,Foreground=Brushes.Black};
  foreach(var (title,path,width) in new[]{("Radio ID","Radio",90.0),("Alias","Alias",220),("Last on this talkgroup","LastOnTg",170),("Times","Times",60)})tgGrid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(path),Width=width});
  tgPanel.Children.Add(tgTitle);tgPanel.Children.Add(tgGrid);body.Children.Add(tgPanel);
  idsGrid.SelectionChanged+=(_,_)=>{if(idsGrid.SelectedItems.Count==1&&idsGrid.SelectedItem is IdEntry {Kind:"Talkgroup"} tg){var radios=book.RadiosOn(tg.System,tg.Id);tgTitle.Text=$"Radios heard on talkgroup {IdsBook.WithAlias(tg.Id,tg.Alias)} ({tg.System}): {radios.Length}";tgGrid.ItemsSource=radios;tgPanel.Visibility=Visibility.Visible;}else tgPanel.Visibility=Visibility.Collapsed;};
  body.Children.Add(idsGrid);
  idsFilter.TextChanged+=(_,_)=>RefreshIds(true);idsSystem.SelectionChanged+=(_,_)=>RefreshIds(true);idsKind.SelectionChanged+=(_,_)=>RefreshIds(true);
  idsTab=new(){Header="IDs",Content=body};((TabControl)ProfessionalTab.Content).Items.Add(idsTab);
  Dmr.Observed+=r=>{if(r.Context.FrequencyHz is long hz&&!r.Context.Replay){var scope=ScopeAt(hz);book.ObserveDmr(r.Fields,hz,r.Seen,scope);LogCall(CallEvents.FromDmr(r.Fields,hz,r.Seen,scope));}};
  idsSaveTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};idsSaveTimer.Tick+=(_,_)=>book.Save();idsSaveTimer.Start();Closed+=(_,_)=>{idsSaveTimer.Stop();book.Save();};
  RefreshIds(true);
  InitializeCallLog();
 }
 private readonly Dictionary<long,(string? Scope,DateTimeOffset At)> scopeCache=[];
 // Saved site scope at a frequency (±1 kHz), cached for a minute. Used to name the system of a decode.
 private string? ScopeAt(long hz)
 {
  var now=DateTimeOffset.UtcNow;if(scopeCache.TryGetValue(hz,out var c)&&(now-c.At).TotalSeconds<60)return c.Scope;
  string? scope=null;try{scope=FrequencyManager.ScopeAt(hz);}catch{}if(scopeCache.Count>2000)scopeCache.Clear();scopeCache[hz]=(scope,now);return scope;
 }
 private bool IdsActive=>idsTab!=null;
 private void ObserveIdsFromSurvey(DmrReception r){if(IdsActive&&r.Context.FrequencyHz is long hz)ids.ObserveDmr(r.Fields,hz,r.Seen,ScopeAt(hz));}
 private void RefreshIds(bool force=false)
 {
  if(idsTab==null)return;SyncTalkgroupNames();var book=ids;if(!force&&(idsEditing||book.Version==idsShownVersion||idsTab.IsSelected!=true))return;
  string? keepSystem=idsSystem.SelectedItem as string;var systems=new[]{IdsAllSystems}.Concat(book.Systems()).ToArray();
  if(!(idsSystem.ItemsSource is string[] old&&old.SequenceEqual(systems))){idsSystem.ItemsSource=systems;idsSystem.SelectedItem=systems.Contains(keepSystem)?keepSystem:IdsAllSystems;}
  string q=idsFilter.Text.Trim();string? sys=idsSystem.SelectedItem as string;string kind=idsKind.SelectedItem as string??"All kinds";
  var rows=book.Entries().Where(e=>(sys is null or IdsAllSystems||e.System.Equals(sys,StringComparison.OrdinalIgnoreCase))&&(kind=="All kinds"||e.Kind==kind)&&(q.Length==0||e.Id.Contains(q,StringComparison.OrdinalIgnoreCase)||e.Alias.Contains(q,StringComparison.OrdinalIgnoreCase)||e.Tags.Contains(q,StringComparison.OrdinalIgnoreCase)||e.Notes.Contains(q,StringComparison.OrdinalIgnoreCase)))
   .OrderBy(e=>e.System).ThenBy(e=>e.Kind).ThenBy(e=>e.Id.Length).ThenBy(e=>e.Id).Take(5000).ToArray();
  foreach(var r in rows)book.Describe(r);
  var selected=idsGrid.SelectedItems.OfType<IdEntry>().Select(e=>e.Key).ToHashSet();idsGrid.ItemsSource=rows;foreach(var r in rows.Where(r=>selected.Contains(r.Key)))idsGrid.SelectedItems.Add(r);
  idsShownVersion=book.Version;int total=book.Entries().Length;idsStatus.Text=(book.Error.Length>0?book.Error+" · ":"")+(book.Warning.Length>0?book.Warning+" · ":"")+$"{rows.Length} shown of {total} · {rows.Count(r=>r.Alias.Length>0)} named";
 }
 private string? IdsTargetSystem()=>idsSystem.SelectedItem is string s&&s!=IdsAllSystems?s:null;
 private void ImportIdsCsv()
 {
  var d=new Microsoft.Win32.OpenFileDialog{Filter="CSV|*.csv"};if(d.ShowDialog(this)!=true)return;var book=ids;
  // Dry run on a copy first, so conflicts can be shown before anything changes.
  string temp=Path.Combine(Path.GetTempPath(),"mrs-ids-preview-"+Guid.NewGuid().ToString("N")+".json");IdsBook.ImportResult probe;
  // Codex C5: the temporary copy of the catalog is always removed, even when the CSV is rejected.
  try{book.Backup(temp);var preview=new IdsBook(temp);preview.Restore(temp);probe=preview.ImportCsv(d.FileName);}finally{try{File.Delete(temp);}catch{}}
  bool replace=false;
  if(probe.Conflicts.Length>0){string list=string.Join("\n",probe.Conflicts.Take(15).Select(c=>$"{c.Kind} {c.Id} {c.Field}: yours \"{c.Existing}\" / file \"{c.Incoming}\""));
   var answer=MessageBox.Show(this,$"{probe.Conflicts.Length} value(s) in the file differ from names you already have:\n\n{list}{(probe.Conflicts.Length>15?"\n…":"")}\n\nYes = use the file's values, No = keep yours (blank fields are always filled in), Cancel = import nothing.","Import IDs: conflicts",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
   if(answer==MessageBoxResult.Cancel)return;replace=answer==MessageBoxResult.Yes;}
  var r=book.ImportCsv(d.FileName,replace);book.Save();RefreshIds(true);
  idsStatus.Text=$"Imported {r.Rows} rows from {Path.GetFileName(d.FileName)}: {r.Added} new, {r.Filled} updated"+(r.Conflicts.Length>0?$", {r.Conflicts.Length} conflicts kept as yours":"")+". Counts and history are not changed by CSV import. "+idsStatus.Text;
 }
 private void BackupIds(){var d=new Microsoft.Win32.SaveFileDialog{Filter="M.R.S. IDs backup|*.json",FileName=$"mrs-ids-backup-{DateTime.Now:yyyyMMdd-HHmm}.json"};if(d.ShowDialog(this)!=true)return;ids.Backup(d.FileName);idsStatus.Text="Backup saved with full history. Radio IDs can identify people; keep it private.";}
 private void RestoreIds()
 {
  var d=new Microsoft.Win32.OpenFileDialog{Filter="M.R.S. IDs backup|*.json"};if(d.ShowDialog(this)!=true)return;
  if(MessageBox.Show(this,"Replace the whole IDs list with this backup? Your current list is saved first as ids.before-restore-<time>.json next to ids.json.","Restore IDs backup",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  ids.Backup(Path.Combine(dataFolder,$"ids.before-restore-{DateTime.Now:yyyyMMdd-HHmmss}.json"));int n=ids.Restore(d.FileName);ids.Save();RefreshIds(true);idsStatus.Text=$"Restored {n} IDs from backup. "+idsStatus.Text;
 }
 private void ImportIdsDsd()
 {
  var d=new Microsoft.Win32.OpenFileDialog{Filter="DSD+ groups / radios|DSDPlus.groups;DSDPlus.radios|All files|*.*",Multiselect=true};if(d.ShowDialog(this)!=true)return;
  string? target=IdsTargetSystem();int n=0;foreach(var file in d.FileNames)n+=ids.ImportDsdPlus(file,file.EndsWith(".radios",StringComparison.OrdinalIgnoreCase)?"Radio":"Talkgroup",target);
  ids.Save();RefreshIds(true);idsStatus.Text=$"Imported {n} DSD+ records"+(target!=null?" into "+target:" (choose a System first to import into it; otherwise each DSD+ network becomes its own system)")+". "+idsStatus.Text;
 }
 private void ExportIdsCsv(){var d=new Microsoft.Win32.SaveFileDialog{Filter="CSV|*.csv",FileName="mrs-ids.csv"};if(d.ShowDialog(this)!=true)return;ids.ExportCsv(d.FileName,idsGrid.ItemsSource as IEnumerable<IdEntry>??ids.Entries());idsStatus.Text="Exported the shown rows. Radio IDs can identify people; share with care.";}
 private void DeleteIds(){var rows=idsGrid.SelectedItems.OfType<IdEntry>().ToArray();if(rows.Length==0)return;if(MessageBox.Show(this,$"Delete {rows.Length} selected ID(s) and their aliases? Undo is not available; Export CSV first if unsure.","Delete IDs",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;ids.Remove(rows);ids.Save();RefreshIds(true);}
 // Alias for a DMR trunk-following talkgroup: the profile label first, then the IDs list for the control frequency's system.
 private string DmrTgLabel(int tg)
 {
  string label=dmrTrunkRadio.Model.Labels.GetValueOrDefault(tg,"");if(label.Length>0)return label;
  try{long control=CommercialParseMHz(dmrTrunkControl.Text);var scope=ScopeAt(control);if(scope!=null)return ids.Alias(IdsBook.FromScope(scope),"Talkgroup",tg.ToString(System.Globalization.CultureInfo.InvariantCulture));}catch{}return "";
 }
}

public sealed partial class FrequencyPanel
{
 internal string? ScopeAt(long hz)=>RequireLibrary().Items.Where(i=>!i.IsFolder&&i.SiteScope.Length>0&&Math.Abs(i.FrequencyHz-hz)<=1000).OrderBy(i=>Math.Abs(i.FrequencyHz-hz)).FirstOrDefault()?.SiteScope;
}
