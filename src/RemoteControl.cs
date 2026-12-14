using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MRS;

// Local remote control (0.55.1). Off by default. Listens only on 127.0.0.1 and requires the
// X-MRS-Token header from remote-control.json, so web pages cannot drive it. Receive-side
// commands only: there is no transmit command. Every command is written to the Session log.
internal sealed class RemoteControlServer
{
 internal sealed record Settings(bool Enabled=false,int Port=8765,string Token="");
 // DefaultFile must be declared before Shared: static initializers run in order, and Shared copies it (0.55.3 field bug:
 // Shared got a null path, so the saved token was never read and a random one was used).
 internal static readonly string DefaultFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MRS","remote-control.json");
 internal static RemoteControlServer Shared{get;}=new();
 internal string File{get;init;}=DefaultFile;
 internal Settings Current{get;private set;}=new();internal string Status{get;private set;}="Remote control off";internal event Action? Changed;
 internal Func<string,string,Dictionary<string,string>,Task<(int Code,object Body)>>? Handler;
 private TcpListener? listener;private CancellationTokenSource? stop;private bool loaded;private bool direct;
 // Audit A4-1: at most 8 requests at once, and a request must arrive within 15 s.
 private readonly SemaphoreSlim slots=new(8,8);internal const int RequestSeconds=15;
 // Self-test only: ephemeral port, in-memory token, handler called without the UI dispatcher; nothing is saved.
 internal int StartForTest(string token,Func<string,string,Dictionary<string,string>,Task<(int,object)>> handler){loaded=true;direct=true;Current=new(true,0,token);Handler=handler;listener=new TcpListener(IPAddress.Loopback,0);listener.Start();stop=new();_=Accept(listener,stop.Token);return ((IPEndPoint)listener.LocalEndpoint).Port;}
 internal void StopForTest()=>Stop("stopped");
 // Audit batch 1 (Codex C3/C2): every value is validated (a JSON null token used to crash startup), and an
 // unreadable file is kept as remote-control.damaged-<time>.json before safe defaults (off) are written.
 internal void Load()
 {
  if(loaded)return;loaded=true;bool changed=false;
  try{if(System.IO.File.Exists(File))Current=JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File))??new();else changed=true;}
  catch(Exception ex){Status="Remote control settings could not be read ("+ex.Message+"); remote control is off."+DamagedFiles.Note(DamagedFiles.Preserve(File));Current=new();changed=true;}
  string token=Current.Token??"";bool tokenOk=token.Length>=32&&token.Length<=256&&token.All(Uri.IsHexDigit);
  if(!tokenOk||Current.Port is <1024 or >65535){Current=Current with{Token=tokenOk?token:Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),Port=Current.Port is <1024 or >65535?8765:Current.Port};changed=true;}
  if(changed)Save();
 }
 private void Save(){try{Directory.CreateDirectory(Path.GetDirectoryName(File)!);System.IO.File.WriteAllText(File+".tmp",JsonSerializer.Serialize(Current,new JsonSerializerOptions{WriteIndented=true}));System.IO.File.Move(File+".tmp",File,true);}catch(Exception ex){Status="Remote control settings could not be saved: "+ex.Message;}}
 internal void SetEnabled(bool on){Load();if(Current.Enabled==on&&(listener!=null)==on)return;Current=Current with{Enabled=on};Save();if(on)Start();else Stop("Remote control off");}
 internal void StartIfEnabled(){Load();if(Current.Enabled&&listener==null)Start();}
 private void Start()
 {
  try{listener=new TcpListener(IPAddress.Loopback,Current.Port);listener.Start();stop=new();_=Accept(listener,stop.Token);Status=$"Listening on 127.0.0.1:{Current.Port} (this PC only); token in {File}";}
  catch(Exception ex){listener=null;Status="Remote control could not start: "+ex.Message;}
  Changed?.Invoke();
 }
 private void Stop(string status){try{stop?.Cancel();listener?.Stop();}catch{}listener=null;stop=null;Status=status;Changed?.Invoke();}
 private async Task Accept(TcpListener l,CancellationToken token)
 {
  while(!token.IsCancellationRequested){TcpClient client;try{client=await l.AcceptTcpClientAsync(token);}catch{return;}
   if(!slots.Wait(0)){try{client.Close();}catch{}continue;}
   _=Task.Run(async()=>{try{await Serve(client);}finally{slots.Release();}});}
 }
 internal static bool TokenMatches(string? given,string expected)=>given!=null&&given.Length==expected.Length&&CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(given),Encoding.ASCII.GetBytes(expected));
 internal static Dictionary<string,string> Query(string q)
 {
  var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(var part in q.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)){int i=part.IndexOf('=');string k=Uri.UnescapeDataString((i<0?part:part[..i]).Replace('+',' '));string v=i<0?"":Uri.UnescapeDataString(part[(i+1)..].Replace('+',' '));if(k.Length>0)d[k]=v;}return d;
 }
 private async Task Serve(TcpClient client)
 {
  using var c=client;c.ReceiveTimeout=c.SendTimeout=10000;var stream=c.GetStream();int code;object body;
  try{
   using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(RequestSeconds));
   var head=new List<byte>();var one=new byte[1];while(head.Count<16384){int n=await stream.ReadAsync(one,deadline.Token);if(n==0)break;head.Add(one[0]);if(head.Count>=4&&head[^4]=='\r'&&head[^3]=='\n'&&head[^2]=='\r'&&head[^1]=='\n')break;}
   var lines=Encoding.ASCII.GetString(head.ToArray()).Split("\r\n");var first=lines[0].Split(' ');
   var headers=lines.Skip(1).Where(l=>l.Contains(':')).ToDictionary(l=>l[..l.IndexOf(':')].Trim(),l=>l[(l.IndexOf(':')+1)..].Trim(),StringComparer.OrdinalIgnoreCase);
   if(first.Length<2){code=400;body=new{error="Bad request"};}
   else if(!TokenMatches(headers.GetValueOrDefault("X-MRS-Token"),Current.Token)){code=401;body=new{error="Missing or wrong X-MRS-Token header"};}
   else if(Handler==null){code=503;body=new{error="No receiver window is open"};}
   else{string target=first[1];int qi=target.IndexOf('?');string path=(qi<0?target:target[..qi]).TrimEnd('/').ToLowerInvariant();var query=Query(qi<0?"":target[qi..]);
    if(direct)(code,body)=await Handler(first[0].ToUpperInvariant(),path,query);
    else{var op=Application.Current.Dispatcher.InvokeAsync(()=>Handler(first[0].ToUpperInvariant(),path,query));(code,body)=await await op.Task;}}
  }catch(Exception ex){code=500;body=new{error=ex.Message};}
  try{byte[] json=JsonSerializer.SerializeToUtf8Bytes(body,new JsonSerializerOptions{WriteIndented=true});byte[] header=Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {(code<300?"OK":"Error")}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {json.Length}\r\nConnection: close\r\n\r\n");await stream.WriteAsync(header);await stream.WriteAsync(json);}catch{}
 }
}

public partial class MainWindow
{
 private readonly CheckBox remoteToggle=new(){Content="Allow remote control from this PC (Claude / scripts, localhost only)",Foreground=Brushes.White,Margin=new(0,0,0,4)};
 private readonly TextBlock remoteStatus=new(){Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,8)};
 private void InitializeRemoteControl()
 {
  if(diagnosticWorkspace)return;
  var server=RemoteControlServer.Shared;server.Load();
  if(SessionLogTab.Content is UIElement log){SessionLogTab.Content=null;var dock=new DockPanel();var top=new StackPanel{Margin=new(10,10,10,0)};top.Children.Add(remoteToggle);top.Children.Add(remoteStatus);DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);dock.Children.Add(log);SessionLogTab.Content=dock;}
  bool sync=false;void Reflect(){sync=true;remoteToggle.IsChecked=server.Current.Enabled;remoteStatus.Text=server.Status+". Receive-side commands only; no transmit. Each command is logged here.";sync=false;}
  remoteToggle.Checked+=(_,_)=>{if(!sync)server.SetEnabled(true);};remoteToggle.Unchecked+=(_,_)=>{if(!sync)server.SetEnabled(false);};
  server.Changed+=()=>Dispatcher.BeginInvoke(()=>{if(!closing)Reflect();});
  server.Handler??=RemoteHandle;
  // Normal launches only: self-tests and smoke runs never open the port.
  if(Environment.GetCommandLineArgs().Length==1)server.StartIfEnabled();
  Reflect();
 }
 private static IEnumerable<MainWindow> RemoteWindows()=>Application.Current.Windows.OfType<MainWindow>().Where(w=>!w.closing&&!w.diagnosticWorkspace);
 private static MainWindow? RemoteWindow(Dictionary<string,string> q)
 {
  var all=RemoteWindows().ToArray();if(!q.TryGetValue("receiver",out string? name)||name.Length==0)return all.FirstOrDefault(w=>w==Application.Current.MainWindow)??all.FirstOrDefault();
  return all.FirstOrDefault(w=>w.workspaceSlot.Equals(name,StringComparison.OrdinalIgnoreCase)||w.fleetProfile.Name.Equals(name,StringComparison.OrdinalIgnoreCase)||w.fleetProfile.Name.EndsWith(" "+name,StringComparison.OrdinalIgnoreCase));
 }
 private object RemoteState()=>new{
  receiver=fleetProfile.Name,slot=workspaceSlot,running=rfMode,replay=receiver.IsReplay,source=rfMode?receiver.ReceiverName:"",
  frequencyMHz=receiver.AppliedChannel is {} ch?PlanCsv.MHz(ch.Frequency):"",mode=receiver.AppliedChannel?.Mode??tunedMode,bandwidthHz=receiver.AppliedChannel?.Bandwidth,
  status=RtlStatus.Text,subaudible=SubaudibleRemote(),controlledBy=ReceiverController,dmrDecode=Dmr.Enabled,cwId=Packets.CwToggle.IsChecked==true,digitalVoice=digitalMode.SelectedItem?.ToString()??"",
  recordingIq=receiver.IsRecording,
  lcn=new{scope=lcnSurvey.Data.Scope,phase=lcnSurvey.Phase,message=lcnSurvey.Message,summary=lcnSurvey.Summary,camping=lcnSurvey.Camping?surveyCampWindow?.fleetProfile.Name:null,campingFor=surveyCampOwner?.fleetProfile.Name,access=lcnSurvey.Data.Access}};
 private static string Tail(string text,int lines)=>string.Join("\n",text.Replace("\r","").Split('\n',StringSplitOptions.RemoveEmptyEntries).TakeLast(Math.Clamp(lines,1,500)));
 private static bool On(string v)=>v.ToLowerInvariant() is "1" or "on" or "yes" or "true";
 private static async Task<(int,object)> RemoteHandle(string method,string path,Dictionary<string,string> q)
 {
  if(path is "" or "/help")return(200,new{commands=new[]{"GET /status","GET /log?receiver=A&lines=80","GET /diagnostics?receiver=A&lines=80","GET /lcn?receiver=A","GET /library?q=451.6","POST /tune?receiver=A&mhz=451.6","POST /decode?receiver=A&dmr=on&cw=on&voice=off|dmr|nxdn48|nxdn96","POST /lcn/start?receiver=A&folder=DMR/Capacity Plus/CC 7 group&camp=B&campSeconds=45&merge=yes","POST /lcn/stop?receiver=A","POST /lcn/suggest?receiver=A&lcn=73&mhz=451.7","GET /lcn/carriers?receiver=A","POST /iq/start?receiver=A&seconds=20&label=name","POST /iq/stop?receiver=A","POST /close?receiver=B","GET /p25?receiver=A","GET /ids?system=&kind=Talkgroup&q=","POST /ids/label?system=...&kind=Talkgroup&id=91&alias=Maintenance&tags=&notes=&confidence=Known","POST /library/add?mhz=453.0125&name=&folder=Remote finds&notes=&tags=","POST /sweep/start?receiver=A&from=450&to=470&dwell=1.5&passes=2&minDb=12","GET /sweep?receiver=A","POST /sweep/stop?receiver=A"},header="X-MRS-Token from remote-control.json"});
  if(path=="/status"&&method=="GET")return(200,new{version=typeof(MainWindow).Assembly.GetName().Version?.ToString(),receivers=RemoteWindows().Select(w=>w.RemoteState()).ToArray()});
  var w=RemoteWindow(q);if(w==null)return(404,new{error="Receiver not found",receivers=RemoteWindows().Select(x=>x.fleetProfile.Name).ToArray()});
  bool post=method=="POST";if(!post&&method!="GET")return(405,new{error="Use GET or POST"});
  if(post)w.Log($"Remote control: {path} "+string.Join(" ",q.Where(p=>!p.Key.Equals("receiver",StringComparison.OrdinalIgnoreCase)).Select(p=>p.Key+"="+p.Value)));
  try{
   if(await w.RemoteExtra(post,path,q) is {} extra)return extra;
   switch(post,path){
    case(false,"/log"):return(200,new{receiver=w.fleetProfile.Name,log=Tail(w.LogBox.Text,int.TryParse(q.GetValueOrDefault("lines"),out int l)?l:80)});
    case(false,"/diagnostics"):return(200,new{receiver=w.fleetProfile.Name,digital=w.digitalStatus.Text,diagnostics=Tail(w.digitalVoice.Diagnostics,int.TryParse(q.GetValueOrDefault("lines"),out int d)?d:80),dmr=w.Dmr.RemoteRows(),dmrLog=Tail(w.DmrDiagnostics,int.TryParse(q.GetValueOrDefault("lines"),out int dl)?dl:80)});
    case(false,"/lcn"):return(200,new{receiver=w.fleetProfile.Name,state=w.RemoteState(),rows=w.lcnSurvey.Rows(),events=w.lcnSurvey.Events.Reverse().Take(40).ToArray()});
    case(false,"/library"):return(200,new{items=w.FrequencyManager.RemoteSearch(q.GetValueOrDefault("q")??"")});
    case(true,"/tune"):{
     if(!decimal.TryParse(q.GetValueOrDefault("mhz"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out decimal mhz)||mhz<=0||mhz>6000)return(400,new{error="mhz is required, for example mhz=451.6"});
     await w.LiveTune((long)Math.Round(mhz*1000000m));await Task.Delay(300);return(200,w.RemoteState());}
    case(true,"/decode"):{
     if(q.TryGetValue("dmr",out string? dmr))w.Dmr.DecodeToggle.IsChecked=On(dmr);
     if(q.TryGetValue("cw",out string? cw))w.Packets.CwToggle.IsChecked=On(cw);
     if(q.TryGetValue("voice",out string? v)){int i=v.ToLowerInvariant() switch{"off" or "0" or "no"=>0,"dmr"=>1,"nxdn48"=>2,"nxdn96"=>3,_=>-1};if(i<0)return(400,new{error="voice must be off, dmr, nxdn48 or nxdn96"});w.digitalMode.SelectedIndex=i;}
     return(200,w.RemoteState());}
    case(true,"/lcn/start"):{
     string folder=q.GetValueOrDefault("folder")??"";if(folder.Length>0){var id=w.FrequencyManager.RemoteFolder(folder);w.FrequencyManager.DiscoverFolder(id,On(q.GetValueOrDefault("merge")??"no"));}
     w.RefreshSurveyCampChoices();string camp=q.GetValueOrDefault("camp")??"";
     if(camp.Length>0){var partner=RemoteWindow(new(){["receiver"]=camp});if(partner==null||partner==w)return(404,new{error="Camping receiver not found"});w.surveyCampReceiver.SelectedItem=w.surveyCampReceiver.Items.OfType<SurveyCampChoice>().First(c=>c.Slot==partner.workspaceSlot);}
     else if(q.ContainsKey("camp"))w.surveyCampReceiver.SelectedIndex=0;
     if(int.TryParse(q.GetValueOrDefault("campSeconds"),out int seconds)){if(seconds is not(20 or 30 or 45 or 60 or 90 or 120))return(400,new{error="campSeconds must be 20, 30, 45, 60, 90 or 120"});w.surveyCampSeconds.SelectedItem=seconds;}
     w.StartLcnSurvey();return(200,w.RemoteState());}
    case(true,"/lcn/stop"):w.StopLcnSurvey("Stopped by remote control; progress retained",true);return(200,w.RemoteState());
    case(true,"/iq/start"):{
     string label=new string((q.GetValueOrDefault("label")??"remote").Where(ch=>char.IsLetterOrDigit(ch)||ch is '-' or '_' or '.').Take(60).ToArray());string folderPath=Path.Combine(AppContext.BaseDirectory,"iq");Directory.CreateDirectory(folderPath);
     string file=Path.Combine(folderPath,$"MRS-IQ-{w.workspaceSlot}-{DateTime.Now:yyyyMMdd-HHmmss}-{label}.mrsiq");string? problem=w.StartIqRecording(file);if(problem!=null)return(409,new{error=problem});
     if(int.TryParse(q.GetValueOrDefault("seconds"),out int s)&&s>0){s=Math.Min(s,600);_=w.Dispatcher.InvokeAsync(async()=>{await Task.Delay(s*1000);if(w.receiver.IsRecording&&w.lastIqFile==file){w.receiver.FinishIq();w.Log("Remote control: I/Q recording finished after "+s+" s");}});}
     return(200,new{file,state=w.RemoteState()});}
    case(true,"/iq/stop"):w.receiver.FinishIq();return(200,w.RemoteState());
    case(true,"/close"):w.Close();return(200,new{closed=w.fleetProfile.Name});
   }
  }catch(Exception ex){w.Log("Remote control error: "+ex.Message);return(409,new{error=ex.Message});}
  // Field (Dec 12): GET on a POST-only command said "Unknown command", which hid the real problem.
  if(!post&&path is "/tune" or "/decode" or "/lcn/start" or "/lcn/stop" or "/iq/start" or "/iq/stop" or "/close" or "/sweep/start" or "/sweep/stop" or "/library/add" or "/ids/label" or "/lcn/suggest")return(405,new{error=$"{path} changes the receiver; send it as POST"});
  return(404,new{error="Unknown command; GET /help lists them"});
 }
}

public sealed partial class FrequencyPanel
{
 // Folder by path ("DMR/Capacity Plus/CC 7 group") or by a unique folder name; partial last names match.
 internal Guid RemoteFolder(string path)
 {
  var items=RequireLibrary().Items;var parts=path.Split('/',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);if(parts.Length==0)throw new IOException("folder is required");
  string Path(FrequencyItem f){var names=new List<string>{f.Name};var p=f.ParentId;for(int n=0;p!=null&&n<64;n++){var parent=items.FirstOrDefault(i=>i.Id==p);if(parent==null)break;names.Insert(0,parent.Name);p=parent.ParentId;}return string.Join("/",names);}
  var folders=items.Where(i=>i.IsFolder).Select(f=>(f,Path:Path(f))).ToArray();string wanted=string.Join("/",parts);
  var exact=folders.Where(x=>x.Path.Equals(wanted,StringComparison.OrdinalIgnoreCase)||parts.Length==1&&x.f.Name.Equals(wanted,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(exact.Length==0)exact=folders.Where(x=>x.Path.EndsWith(wanted,StringComparison.OrdinalIgnoreCase)||x.Path.Split('/')[^1].StartsWith(parts[^1],StringComparison.OrdinalIgnoreCase)&&x.Path.Contains(string.Join("/",parts[..^1]),StringComparison.OrdinalIgnoreCase)).ToArray();
  if(exact.Length==1)return exact[0].f.Id;
  throw new IOException(exact.Length==0?"No folder matches "+path:"Several folders match "+path+": "+string.Join(" | ",exact.Take(8).Select(x=>x.Path)));
 }
 internal object[] RemoteSearch(string q)
 {
  var items=RequireLibrary().Items;q=q.Trim();
  return items.Where(i=>!i.IsFolder&&(q.Length==0||i.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||PlanCsv.MHz(i.FrequencyHz).StartsWith(q,StringComparison.Ordinal)||i.SiteScope.Contains(q,StringComparison.OrdinalIgnoreCase)||i.Tags.Contains(q,StringComparison.OrdinalIgnoreCase))).Take(100)
   .Select(i=>(object)new{name=i.Name,mhz=PlanCsv.MHz(i.FrequencyHz),folder=items.FirstOrDefault(f=>f.Id==i.ParentId)?.Name??"",scope=i.SiteScope,roles=i.ChannelRoles,ids=i.ChannelIds,tags=i.Tags}).ToArray();
 }
}
