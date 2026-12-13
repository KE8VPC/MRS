using System.Globalization;
using System.IO;
namespace MRS;

// 0.55.2 remote commands: /p25, /sweep, /library/add, /ids.
internal sealed record SweepCarrier(double Hz,double SnrDb,double WidthHz);
internal static class RemoteSweepMath
{
 // Carriers in an averaged spectrum: smoothed bins at least minDb over the median floor, within the usable span,
 // away from the capture center (DC), no wider than 40 kHz. Power-weighted centers.
 internal static SweepCarrier[] Carriers(float[] bins,double start,double span,double usable,double minDb=12)
 {
  int n=bins.Length;if(n<64||span<=0)return [];double width=span/n,center=start+span/2;var sorted=bins.Order().ToArray();double floor=sorted[n/2];
  int k=Math.Max(1,(int)(6000/width));var sm=new double[n];double run=0;for(int i=0;i<n;i++){run+=bins[i];if(i>=k)run-=bins[i-k];sm[Math.Max(0,i-k/2)]=run/Math.Min(i+1,k);}
  var list=new List<SweepCarrier>();int j=0;
  while(j<n){double hz=start+(j+.5)*width;bool ok=Math.Abs(hz-center)<=usable/2*0.95&&Math.Abs(hz-center)>8000&&sm[j]>=floor+minDb;if(!ok){j++;continue;}
   int a=j;while(j<n&&sm[j]>=floor+minDb&&Math.Abs(start+(j+.5)*width-center)<=usable/2*0.95)j++;int b=j-1;double sum=0,w=0,peak=0;
   for(int i=a;i<=b;i++){double p=Math.Pow(10,(bins[i]-floor)/10);sum+=p;w+=p*(start+(i+.5)*width);peak=Math.Max(peak,bins[i]-floor);}
   double wd=(b-a+1)*width;if(wd<=40000&&sum>0)list.Add(new(w/sum,peak,wd));}
  return list.ToArray();
 }
}
internal sealed class RemoteSweep
{
 internal bool Running;internal string Message="Not started";internal string Reason="";internal int Done,Total;internal double FromMHz,ToMHz;internal CancellationTokenSource? Stop;
 internal readonly Dictionary<long,(double Hz,double Snr,double Width,int Hits)> Found=[];
}
public partial class MainWindow
{
 private readonly List<object> recentP25=[];private readonly RemoteSweep remoteSweep=new();private bool sweepTuning;
 // Codex review Dec 12 #3: a sweep gives way. Anything else that takes this receiver cancels it, and the sweep
 // re-checks ownership before every retune and before accepting spectrum samples.
 internal void CancelSweep(string reason){if(remoteSweep.Running&&!sweepTuning&&!(remoteSweep.Stop?.IsCancellationRequested??true)){remoteSweep.Reason=reason;remoteSweep.Stop!.Cancel();}}
 private string? SweepConflict()=>closing?"window closing":!rfMode||receiver.IsReplay?"receiver stopped":ExclusiveTask() is {} owner?owner+" took the receiver":activity.Running?"scanner started":FolderRunning?"folder scan started":null;
 private void RememberP25(PacketObservation p)
 {
  if(!p.IsValidated||p.P25Identity is not {} id)return;if(recentP25.Count>=200)recentP25.RemoveAt(0);
  recentP25.Add(new{utc=p.ObservedUtc.ToString("HH:mm:ss"),mhz=p.FrequencyHz is long hz?PlanCsv.MHz(hz):"",system=IdsBook.P25System(id),nac=id.Nac.ToString("X3"),wacn=id.Wacn?.ToString("X5"),systemId=id.SystemId?.ToString("X3"),rfss=id.RfssId,site=id.SiteId,kind=p.Kind,
   grants=(p.P25Assignments??[]).Select(a=>new{tg=a.TalkgroupId,tgAlias=ids.Alias(IdsBook.P25System(id),"Talkgroup",a.TalkgroupId.ToString(CultureInfo.InvariantCulture)),radio=a.SourceRadioId,channelMHz=a.Channel.DownlinkHz is long c&&c>0?PlanCsv.MHz(c):""}).ToArray(),
   info=p.Information.Length>200?p.Information[..200]:p.Information});
 }
 private async Task<(int,object)?> RemoteExtra(bool post,string path,Dictionary<string,string> q)
 {
  switch(post,path){
   case(false,"/p25"):{
    var tgs=talkgroupRows.OrderByDescending(r=>r.Seen).Take(int.TryParse(q.GetValueOrDefault("limit"),out int l)?Math.Clamp(l,1,500):50).Select(r=>new{system=P25TalkgroupHistory.Display(r),talkgroup=r.Talkgroup,label=r.Label,alias=r.System.StartsWith("P25:",StringComparison.OrdinalIgnoreCase)&&r.Wacn is int wa&&r.SystemId is int si?ids.Alias($"P25 · {wa:X5}-{si:X3}","Talkgroup",r.Talkgroup.ToString(CultureInfo.InvariantCulture)):"",count=r.Count,seenUtc=r.Seen}).ToArray();
    return(200,new{receiver=fleetProfile.Name,recent=recentP25.AsEnumerable().Reverse().Take(60).ToArray(),talkgroups=tgs});}
   case(false,"/ids"):{
    string sys=q.GetValueOrDefault("system")??"",kind=q.GetValueOrDefault("kind")??"",text=q.GetValueOrDefault("q")??"";
    var rows=ids.Entries().Where(e=>(sys.Length==0||e.System.Contains(sys,StringComparison.OrdinalIgnoreCase))&&(kind.Length==0||e.Kind.StartsWith(kind,StringComparison.OrdinalIgnoreCase))&&(text.Length==0||e.Id==text||e.Alias.Contains(text,StringComparison.OrdinalIgnoreCase)||e.Tags.Contains(text,StringComparison.OrdinalIgnoreCase)))
     .OrderByDescending(e=>e.Last).Take(int.TryParse(q.GetValueOrDefault("limit"),out int l)?Math.Clamp(l,1,2000):300).ToArray();
    return(200,new{systems=ids.Systems(),count=rows.Length,ids=rows});}
   case(true,"/lcn/suggest"):{
    if(!int.TryParse(q.GetValueOrDefault("lcn"),out int lcn)||!decimal.TryParse(q.GetValueOrDefault("mhz"),NumberStyles.Float,CultureInfo.InvariantCulture,out decimal smhz))return(400,new{error="lcn and mhz are required"});
    lcnSurvey.Suggest(lcn,(long)Math.Round(smhz*1000000m),DateTimeOffset.UtcNow);SaveLcnSurvey();RefreshSurvey();return(200,new{suggested=lcnSurvey.Data.Suggested});}
   case(false,"/lcn/carriers"):return(200,new{watching=lcnSurveyRadio.Carriers.Snapshot(),line=CarrierLine().Trim()});
   case(true,"/ids/label"):{
    string kind=(q.GetValueOrDefault("kind")??"Talkgroup").StartsWith("r",StringComparison.OrdinalIgnoreCase)?"Radio":"Talkgroup";
    var e=ids.Label(q.GetValueOrDefault("system")??"",kind,q.GetValueOrDefault("id")??"",q.GetValueOrDefault("alias"),q.GetValueOrDefault("tags"),q.GetValueOrDefault("notes"),q.GetValueOrDefault("confidence"));ids.Save();RefreshIds(true);return(200,e);}
   case(true,"/library/add"):{
    if(!decimal.TryParse(q.GetValueOrDefault("mhz"),NumberStyles.Float,CultureInfo.InvariantCulture,out decimal mhz)||mhz<=0||mhz>6000)return(400,new{error="mhz is required"});
    var item=FrequencyManager.RemoteAdd((long)Math.Round(mhz*1000000m),q.GetValueOrDefault("name")??"",q.GetValueOrDefault("folder")??"Remote finds",q.GetValueOrDefault("notes")??"",q.GetValueOrDefault("tags")??"",q.GetValueOrDefault("mode")??"NFM",double.TryParse(q.GetValueOrDefault("bandwidth"),NumberStyles.Float,CultureInfo.InvariantCulture,out double bw)?bw:12500);
    return(200,new{added=item.Name,mhz=PlanCsv.MHz(item.FrequencyHz)});}
   case(false,"/sweep"):return(200,SweepState());
   case(true,"/sweep/stop"):if(remoteSweep.Running){remoteSweep.Reason="stop requested";remoteSweep.Stop?.Cancel();}return(200,SweepState());
   case(true,"/sweep/start"):{
    if(remoteSweep.Running)return(409,new{error="A sweep is already running; POST /sweep/stop first"});
    if(!double.TryParse(q.GetValueOrDefault("from"),NumberStyles.Float,CultureInfo.InvariantCulture,out double from)||!double.TryParse(q.GetValueOrDefault("to"),NumberStyles.Float,CultureInfo.InvariantCulture,out double to)||from<=0||to<=from||to-from>200)return(400,new{error="from and to (MHz) are required; at most 200 MHz wide"});
    double dwell=double.TryParse(q.GetValueOrDefault("dwell"),NumberStyles.Float,CultureInfo.InvariantCulture,out double d)?Math.Clamp(d,0.5,30):1.5;int passes=int.TryParse(q.GetValueOrDefault("passes"),out int p)?Math.Clamp(p,1,100):2;double minDb=double.TryParse(q.GetValueOrDefault("minDb"),NumberStyles.Float,CultureInfo.InvariantCulture,out double m)?Math.Clamp(m,6,40):12;
    if(!rfMode||receiver.IsReplay||Spectrum.Snapshot() is not {} snap)return(409,new{error="Start a live SDR receiver first"});
    if(SweepConflict() is {} busy)return(409,new{error="Receiver is busy: "+busy});
    _=RunSweep(from,to,dwell,passes,minDb,snap.Usable);await Task.Delay(50);return(200,SweepState());}
  }
  return null;
 }
 private object SweepState(){var lib=FrequencyManager;return new{receiver=fleetProfile.Name,running=remoteSweep.Running,message=remoteSweep.Message,progress=$"{remoteSweep.Done}/{remoteSweep.Total}",fromMHz=remoteSweep.FromMHz,toMHz=remoteSweep.ToMHz,
  carriers=remoteSweep.Found.Values.OrderBy(c=>c.Hz).Select(c=>{var near=lib.Nearest((long)c.Hz,3000);return new{mhz=PlanCsv.MHz((long)Math.Round(c.Hz/50)*50),snrDb=Math.Round(c.Snr,1),widthKHz=Math.Round(c.Width/1000,1),hits=c.Hits,library=near?.Name??"NEW",scope=near?.SiteScope??""};}).ToArray()};}
 private async Task RunSweep(double from,double to,double dwell,int passes,double minDb,double usable)
 {
  var s=remoteSweep;s.Running=true;s.Reason="";s.Found.Clear();s.FromMHz=from;s.ToMHz=to;s.Stop=new();var token=s.Stop.Token;
  double step=Math.Max(100000,usable*0.8);var centers=new List<long>();for(double c=from*1e6+step/2;c-step/2<to*1e6;c+=step)centers.Add((long)Math.Round(c/1000)*1000);
  s.Total=centers.Count*passes;s.Done=0;Log($"Remote sweep {from:0.###}-{to:0.###} MHz: {centers.Count} steps x {passes} passes, {dwell:0.#} s dwell");
  try{
   for(int pass=1;pass<=passes;pass++)foreach(long c in centers){
    token.ThrowIfCancellationRequested();if(SweepConflict() is {} busy){s.Reason=busy;throw new OperationCanceledException();}
    sweepTuning=true;try{await LiveTune(c);}finally{sweepTuning=false;}
    token.ThrowIfCancellationRequested();if(SweepConflict() is {} busy2){s.Reason=busy2;throw new OperationCanceledException();}
    if(receiver.AppliedChannel?.Frequency!=c){s.Message=$"Tune to {PlanCsv.MHz(c)} MHz not applied: {RtlStatus.Text}";s.Done++;continue;}
    await Task.Delay(TimeSpan.FromSeconds(0.6),token);
    // Max-hold of the averaged spectrum over the dwell catches short bursts.
    float[]? hold=null;double start=0,span=0,use=usable;var until=DateTime.UtcNow.AddSeconds(dwell);
    while(DateTime.UtcNow<until){await Task.Delay(150,token);if(SweepConflict() is {} busy3){s.Reason=busy3;throw new OperationCanceledException();}if(receiver.AppliedChannel?.Frequency!=c){s.Reason="receiver tuned elsewhere";throw new OperationCanceledException();}if(Spectrum.Snapshot() is not {} snap)continue;if(hold==null||hold.Length!=snap.Bins.Length||snap.Start!=start){hold=snap.Bins;start=snap.Start;span=snap.Span;use=snap.Usable;}else for(int i=0;i<hold.Length;i++)hold[i]=Math.Max(hold[i],snap.Bins[i]);}
    if(hold!=null)foreach(var car in RemoteSweepMath.Carriers(hold,start,span,use,minDb)){long key=(long)Math.Round(car.Hz/5000)*5000;s.Found[key]=s.Found.TryGetValue(key,out var old)?(old.Snr>=car.SnrDb?old.Hz:car.Hz,Math.Max(old.Snr,car.SnrDb),Math.Max(old.Width,car.WidthHz),old.Hits+1):(car.Hz,car.SnrDb,car.WidthHz,1);}
    s.Done++;s.Message=$"Pass {pass}/{passes} · {PlanCsv.MHz(c)} MHz · {s.Found.Count} carriers so far";}
   s.Message=$"Finished: {s.Found.Count} carriers";
  }catch(Exception ex){s.Message=$"Stopped after {s.Done}/{s.Total} steps: "+(ex is OperationCanceledException?(s.Reason.Length>0?"stopped because "+s.Reason:"cancelled"):ex.Message);}
  finally{s.Running=false;Log("Remote sweep: "+s.Message);}
 }
}
public sealed partial class FrequencyPanel
{
 internal FrequencyItem? Nearest(long hz,long tolerance)=>RequireLibrary().Items.Where(i=>!i.IsFolder&&Math.Abs(i.FrequencyHz-hz)<=tolerance).OrderBy(i=>Math.Abs(i.FrequencyHz-hz)).FirstOrDefault();
 // Remote add: into an existing folder (path or unique name), or a top-level folder created by that name.
 internal FrequencyItem RemoteAdd(long hz,string name,string folder,string notes,string tags,string mode,double bandwidth)
 {
  var store=RequireLibrary();if(hz<=0||hz>6000000000)throw new IOException("Frequency out of range");
  if(store.Items.Any(i=>!i.IsFolder&&Math.Abs(i.FrequencyHz-hz)<=500))throw new IOException("An entry already exists within 0.5 kHz: "+store.Items.First(i=>!i.IsFolder&&Math.Abs(i.FrequencyHz-hz)<=500).Name);
  Guid parent;try{parent=RemoteFolder(folder);}catch(IOException){if(folder.Contains('/'))throw;var created=new FrequencyItem{IsFolder=true,Name=folder.Trim().Length>0?folder.Trim():"Remote finds"};store.Upsert(created);parent=created.Id;}
  string m=mode.ToUpperInvariant() is "NFM" or "AM" or "WFM" or "USB" or "LSB" or "CW"?mode.ToUpperInvariant():"NFM";
  var item=new FrequencyItem{ParentId=parent,Name=name.Trim().Length>0?name.Trim():PlanCsv.MHz(hz)+" (remote find)",FrequencyHz=hz,Mode=m,BandwidthHz=Math.Clamp(bandwidth,250,200000),Notes=(notes+"\nAdded by remote control "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm")).Trim(),Tags=string.Join("; ",new[]{tags.Trim(),"Remote find"}.Where(t=>t.Length>0))};
  store.Upsert(item);Rebuild(item.Id);Notify("Added "+item.Name+" by remote control. Undo removes it.");return item;
 }
}
