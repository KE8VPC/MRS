using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace MRS;

internal sealed record SurveyGrant(int Lcn,int Slot,uint Group,uint? Radio,int ColorCode,string Call,DateTimeOffset Seen);
internal sealed record SurveyEvidence(int Lcn,long Hz,int Slot,uint Group,uint? Radio,int ColorCode,string Call,DateTimeOffset Seen,string Result);
internal sealed record SurveyRow(int Lcn,long Hz,int Calls,int Required,string Status,string Evidence)
{public string MHz=>Hz==0?"Unknown":PlanCsv.MHz(Hz);public string Attempts=>$"{Calls}/{Required}";}
internal sealed class SurveyDocument
{
 public int Version{get;set;}=1;public string Scope{get;set;}="";public long ControlHz{get;set;}public long[] Frequencies{get;set;}=[];
 public long[] Excluded{get;set;}=[];
 public int Required{get;set;}=3;public int DwellSeconds{get;set;}=4;public int FollowSeconds{get;set;}=20;
 public int? ControlColorCode{get;set;}
 public bool WaitForEnd{get;set;}=true;
 public int CampSeconds{get;set;}=45;
 public bool SaveToLibrary{get;set;}=true;
 public bool Follow{get;set;}public bool TryTentative{get;set;}public string Protocol{get;set;}="";
 public Dictionary<string,string> Calls{get;set;}=[];public Dictionary<int,int> NextCandidate{get;set;}=[];
 public List<SurveyEvidence> Evidence{get;set;}=[];public List<int> Observed{get;set;}=[];public Dictionary<long,string> Roles{get;set;}=[];
 public Dictionary<string,long> Rejected{get;set;}=[];
 // User suggestions (Dec 12): LCN -> frequency to test first on its next assignment. Never evidence by itself.
 public Dictionary<int,long> Suggested{get;set;}=[];
 // Test order (Dec 12): tests and silent (inconclusive) tests per "lcn:hz", used to choose the next candidate.
 public Dictionary<string,int> Tries{get;set;}=[];public Dictionary<string,int> Silent{get;set;}=[];
 // Set when control CSBKs fail CRC while the Tier III Short LC decodes (Motorola RAS). Grants cannot be read; this is never worked around.
 public string Access{get;set;}="";
}

// UI-thread state machine. A tune request is never considered applied until the receiver acknowledges it.
internal sealed class LcnSurvey
{
 internal SurveyDocument Data{get;private set;}=new();internal bool Running{get;private set;}internal long DesiredHz{get;private set;}
 internal long AppliedHz{get;private set;}internal string Phase{get;private set;}="Stopped";internal string Message{get;private set;}="Select a saved DMR site folder";
 internal int? PendingSlot=>pending?.Slot;internal bool Dirty{get;private set;}internal int Generation{get;private set;}internal bool IsProbe=>Phase is "Probe" or "Following";
 private SurveyGrant? pending;private CapStatusDecoder cap=new();private DateTimeOffset deadline,lastControl;private int recoveryIndex;private bool confirmedThisProbe;
 // RAS detection counters for the current tuning (reset on every tune request).
 private int rasFailed,rasValid,rasShortLc,rasAloha;internal const int RasFailures=20;
 internal const string RasMessage="RAS-protected site: clean Tier III control CSBKs all fail CRC (site ID or steady ALOHA seen). Grants are read as unverified hints (repeated twice, clean FEC); a carrier passes on validated voice heard on it or on separate calls matched by its carrier key-up. The RAS key is not used or recovered.";
 // RAS hint mode (user decision Dec 12, 2026): lasts for the whole run; reset on Start.
 private bool rasHints;
 // Carrier key-up matching (Dec 12, user: "verify by automation"). The UI supplies the meter snapshot.
 internal Func<CarrierState[]>? Carriers;private (SurveyGrant Grant,DateTimeOffset First,DateTimeOffset Until)? awaitingCarrier;private readonly Dictionary<string,DateTimeOffset> lastHintAt=[];
 internal const double CarrierBeforeSeconds=1.5,CarrierWaitSeconds=1.5,NewCallGapSeconds=10;private (int Lcn,int Slot,uint Tg,uint Radio,DateTimeOffset At)? lastHint;internal const double HintRepeatSeconds=3;
 // Capacity Plus rest self-identification: the rest repeater's channel status names its own LSN.
 private DateTimeOffset restEpisodeAt,campEpisodeAt,lastRestMove=DateTimeOffset.MinValue;private readonly Dictionary<int,DateTimeOffset> restUnknownLogged=[];
 // 0.55.2 field finding: a repeater that is not the rest also sends channel status naming the current rest.
 // A self-ID therefore needs a sustained run of the same LSN with no voice or other LSN on that frequency.
 internal const int RestRunReports=5;internal const double RestRunSeconds=15;
 internal sealed class RestRun{internal int Lsn;internal DateTimeOffset Start;internal int Count;internal bool Counted;
  internal void Reset(){Lsn=0;Count=0;Counted=false;}
  internal bool Feed(int lsn,DateTimeOffset now){if(lsn!=Lsn){Lsn=lsn;Start=now;Count=1;Counted=false;return false;}Count++;if(Counted||Count<RestRunReports||(now-Start).TotalSeconds<RestRunSeconds)return false;Counted=true;return true;}}
 private readonly RestRun mainRun=new(),campRun=new();
 internal readonly Queue<string> Events=[];
 internal static string Role(DmrObservation f)
 {
  if(!f.LinkValid||f.SlotCorrections>1)return "";
  if(f.SystemType=="Connect Plus"&&f.Detail=="Control-channel identity")return "Control — decoded";
  if(f.SystemType=="Connect Plus"&&f.Detail=="Traffic-channel identity")return "Voice — observed";
  if(f.SystemType=="DMR Tier III"&&f.DataType==3&&(f.GrantChannel.HasValue||f.Detail.StartsWith("ALOHA")))return "Control — decoded";
  if(f.SystemType=="DMR Tier III"&&f.DataType==-2&&f.Detail.StartsWith(DmrShortControl.ControlParms))return "Control — Short LC";
  if(f.SystemType=="DMR Tier III"&&f.DataType==-2&&f.Detail.StartsWith(DmrShortControl.TrafficParms))return "Traffic — Short LC";
  if(f.SystemType=="Capacity Plus"&&f.DataType==3&&f.Detail.StartsWith("Capacity Plus channel status"))return "Rest — last observed";
  return "";
 }
 private void Log(DateTimeOffset now,string text){if(Events.Count>=200)Events.Dequeue();Events.Enqueue(now.ToString("HH:mm:ss")+" · "+text);Message=text;}
 internal void Configure(string scope,long control,IEnumerable<long> frequencies,int required=3)
 {
  var list=frequencies.Distinct().Order().ToArray();if(string.IsNullOrWhiteSpace(scope)||scope.Length>1000||control<=0||control>6000000000||list.Length is 0 or >512||!list.Contains(control)||list.Any(h=>h<=0||h>6000000000))throw new IOException("Choose one site, with its control/rest frequency included in the saved candidate list (maximum 512).");
  Data=new(){Scope=scope,ControlHz=control,Frequencies=list,Required=Math.Clamp(required,1,20)};Dirty=true;Stop("Site selected");
 }
 internal void Start(DateTimeOffset now,bool camp=false){Dirty=true;rasHints=false;lastHint=null;if(Data.Access.Length>0){Log(now,"Previously flagged: "+Data.Access+" Trying again.");Data.Access="";}if(Data.Frequencies.Length==0)throw new IOException("Select a site first.");Running=true;this.camp=camp;campGrants.Clear();campCurrent=0;campIndex=-1;CampAppliedHz=0;CampUnmatched=0;campCheckAt=default;campActivity=DateTimeOffset.MinValue;pending=null;cap=new();lastControl=now;Request(Data.ControlHz,"Returning",now);Log(now,"Returning to selected control/rest; waiting for validated signaling");}
 internal void Stop(string reason="Stopped; progress retained"){Running=false;camp=false;CampAppliedHz=0;campCurrent=0;Generation++;AppliedHz=0;DesiredHz=0;pending=null;Phase="Stopped";Message=reason;}
 private void Request(long hz,string phase,DateTimeOffset now){DesiredHz=hz;AppliedHz=0;Phase=phase;Generation++;deadline=now.AddSeconds(6);cap=new();rasFailed=rasValid=rasShortLc=rasAloha=0;mainRun.Reset();}
 internal void Applied(long hz,DateTimeOffset now){if(!Running||hz!=DesiredHz)return;AppliedHz=hz;restEpisodeAt=now;if(Phase=="Tuning probe"){Phase="Probe";deadline=now.AddSeconds(Data.DwellSeconds);confirmedThisProbe=false;}else {Phase="Reacquiring";deadline=now.AddSeconds(5);}Log(now,Phase+" · "+PlanCsv.MHz(hz)+" MHz");}
 internal void Tick(DateTimeOffset now)
 {
  if(!Running)return;if(AppliedHz==0){if(now>=deadline)Stop("Tune acknowledgement timed out; progress retained");return;}
  if(Phase=="Control")NoteKeyUps();EvaluateCarrier(now);
  if(IsProbe&&now>=deadline){if(!confirmedThisProbe&&pending is {} silentGrant&&AppliedHz>0){string k=$"{silentGrant.Lcn}:{AppliedHz}";Data.Silent[k]=Data.Silent.GetValueOrDefault(k)+1;Dirty=true;}Log(now,confirmedThisProbe?"Probe finished; returning to control":"Inconclusive — no matching full LC; returning to control");pending=null;Request(Data.ControlHz,"Returning",now);}
  else if(Phase=="Reacquiring"&&now>=deadline||Phase=="Control"&&(now-lastControl).TotalSeconds>12){var list=new[]{Data.ControlHz}.Concat(Data.Frequencies).Distinct().ToArray();long next=list[(++recoveryIndex)%list.Length];Request(next,"Searching control/rest",now);Log(now,"Searching control/rest · "+PlanCsv.MHz(next));}
 }
 private bool Compatible(DmrObservation f)
 {
  int? Id(string name){var m=Regex.Match(Data.Scope,@"\b"+name+@" (\d+)");return m.Success?int.Parse(m.Groups[1].Value):null;}
  if(f.Network.HasValue&&Id("Network") is int n&&n!=f.Network||f.Site.HasValue&&Id("Site") is int s&&s!=f.Site)return false;
  string type=Data.Protocol;if(type.Length>0&&f.SystemType is "Capacity Plus" or "Connect Plus" or "DMR Tier III"&&type!=f.SystemType)return false;
  return true;
 }
 private string Call(int lcn,int slot,uint tg,uint? radio)
 {
  string key=$"{lcn}:{slot}";string signature=$"{tg}:{radio}";if(Data.Calls.TryGetValue(key,out string? old)&&old.Split('|')[0].Split(':') is var previous&&previous[0]==tg.ToString()&&(previous.Length<2||previous[1].Length==0||!radio.HasValue||previous[1]==radio.ToString()))return old;
  string token=signature+"|"+Guid.NewGuid().ToString("N");Data.Calls[key]=token;Dirty=true;return token;
 }
 internal void Observe(DmrReception r)
 {
  if(!Running||AppliedHz==0||r.Context.Replay||r.Context.FrequencyHz!=AppliedHz)return;var f=r.Fields;var now=r.Seen;
  if(!IsProbe&&CheckRas(f,now))return;
  if(!IsProbe&&rasHints&&Phase=="Control"&&AppliedHz==Data.ControlHz&&(CleanAloha(f)||f.DataType==-2&&f.LinkValid))lastControl=now;
  if(!IsProbe&&rasHints&&Phase=="Control"&&RasHint(f,now) is {} hint){if(!camp)BeginProbe(hint,now);return;}
  if(!f.LinkValid||f.SlotCorrections>1||f.ColorCode is <0 or >15||!Compatible(f))return;
  if(IsProbe){ObserveVoice(f,now);return;}
  if(Data.ControlColorCode is int expectedCc&&f.ColorCode!=expectedCc)return;
  string role=Role(f);bool manualControl=AppliedHz==Data.ControlHz&&Phase!="Searching control/rest";
  bool grant=f.DataType==3&&f.GrantChannel.HasValue&&f.GrantSlot.HasValue;
  if(role is "Control — decoded" or "Control — Short LC" or "Rest — last observed"||manualControl&&grant){
   Data.ControlColorCode??=f.ColorCode;Data.ControlHz=AppliedHz;if(role.Length>0)Data.Roles[AppliedHz]=role;else if(!Data.Roles.ContainsKey(AppliedHz))Data.Roles[AppliedHz]="Control — user assigned; grants observed";
   if(f.SystemType is "Capacity Plus" or "Connect Plus" or "DMR Tier III")Data.Protocol=f.SystemType;
   Dirty=true;lastControl=now;Phase="Control";
  }
  if(role=="Rest — last observed"&&f.RestChannel is int self&&self is >=1 and <=16){if(RestStatus(AppliedHz,self,f.ColorCode,restEpisodeAt,now,mainRun))return;}
  else if(RestElsewhere(f) is int moved){mainRun.Reset();if(FollowRest(moved,now))return;}
  else if(f.DataType is 1 or 2)mainRun.Reset();
  if(Phase!="Control")return;
  // Maintain call identity even for passed channels and complete Cap+ busy/idle transitions.
  var assignments=new List<(int Lcn,int Slot,uint Tg,uint? Radio,bool Status)>();
  if(grant&&f.Group&&f.Destination is uint tg)assignments.Add((f.GrantChannel!.Value,f.GrantSlot!.Value,tg,f.Source,false));
  if(cap.Feed(f,now) is {} status){var active=status.Groups.Select(g=>$"{(g.Lsn+1)/2}:{(g.Lsn-1)%2+1}").ToHashSet();foreach(var key in Data.Calls.Keys.Where(k=>!active.Contains(k)).ToArray()){Data.Calls.Remove(key);Dirty=true;}foreach(var g in status.Groups)assignments.Add(((g.Lsn+1)/2,(g.Lsn-1)%2+1,(uint)g.Talkgroup,null,true));}
  SurveyGrant? choice=null;
  foreach(var a in assignments){if(a.Lcn is <1 or >4094||a.Slot is not(1 or 2)||a.Tg==0)continue;if(!Data.Observed.Contains(a.Lcn)){Data.Observed.Add(a.Lcn);Dirty=true;}uint? radio=a.Radio is >0?a.Radio:null;string token=Call(a.Lcn,a.Slot,a.Tg,radio);var next=new SurveyGrant(a.Lcn,a.Slot,a.Tg,radio,f.ColorCode,token,now);
   if(camp){RecordCampGrant(a.Lcn,a.Slot,a.Tg,radio,f.ColorCode,a.Status,now);continue;}
   if(choice==null&&(!Passed(a.Lcn)||Data.Follow))choice=next;
  }
  if(choice!=null&&!camp)BeginProbe(choice,now);
 }
 internal const int RasAlohaMin=10;
 private static bool CleanAloha(DmrObservation f)=>f.DataType==3&&!f.LinkValid&&f.SlotCorrections==0&&f.Payload.Length==24&&(Convert.ToByte(f.Payload[..2],16)&63)==25;
 // An unverified grant counts as a hint only when the identical grant repeats within a few seconds on a clean burst
 // of the control color code; the probe then needs validated voice LC on the candidate to record any evidence.
 private SurveyGrant? RasHint(DmrObservation f,DateTimeOffset now)
 {
  if(f.LinkValid||f.SlotCorrections!=0||Data.ControlColorCode is int cc&&f.ColorCode!=cc||TrunkSignaling.UnverifiedTierIIIGrant(f) is not {} g)return null;
  bool repeat=lastHint is {} h&&h.Lcn==g.Lcn&&h.Slot==g.Slot&&h.Tg==g.Tg&&(now-h.At).TotalSeconds<=HintRepeatSeconds;
  var first=repeat?lastHint!.Value.At:now;
  lastHint=(g.Lcn,g.Slot,g.Tg,g.Radio,now);if(!repeat)return null;lastHint=null;
  // No terminators are readable on RAS sites, so a quiet gap starts a new call identity for the same LCN/slot.
  string slotKey=$"{g.Lcn}:{g.Slot}";if(lastHintAt.TryGetValue(slotKey,out var previous)&&(now-previous).TotalSeconds>NewCallGapSeconds){Data.Calls.Remove(slotKey);Dirty=true;}lastHintAt[slotKey]=now;
  if(!Data.Observed.Contains(g.Lcn)){Data.Observed.Add(g.Lcn);Dirty=true;}
  if(Passed(g.Lcn)&&!Data.Follow)return null;
  uint? radio=g.Radio is >0 and <0xFFFFF0?g.Radio:null;
  var grant=new SurveyGrant(g.Lcn,g.Slot,g.Tg,radio,f.ColorCode,Call(g.Lcn,g.Slot,g.Tg,radio),now);
  if(Carriers==null){Log(now,$"RAS hint: LCN {g.Lcn} slot {g.Slot} TG {g.Tg} (unverified grant, repeated) — probing for validated voice");return grant;}
  Log(now,$"RAS hint: LCN {g.Lcn} slot {g.Slot} TG {g.Tg} (unverified grant, repeated) — watching candidates for a carrier key-up");
  awaitingCarrier=(grant,first,now.AddSeconds(CarrierWaitSeconds));EvaluateCarrier(now);return null;
 }
 // A grant is matched to a carrier only when exactly one candidate (other than control) keyed up from its noise floor
 // between shortly before the first copy of the grant and now. That match is automatic evidence; the probe still follows.
 internal CarrierState[] KeyedFor(SurveyGrant g,DateTimeOffset first,DateTimeOffset now)=>(Carriers?.Invoke()??[]).Where(c=>c.InSpan&&c.Keyed&&c.Since>=first.AddSeconds(-CarrierBeforeSeconds)&&c.Since<=now&&c.Hz!=Data.ControlHz&&Data.Frequencies.Contains(c.Hz)&&!Data.Rejected.ContainsKey($"{g.Lcn}:{c.Hz}")).ToArray();
 private void EvaluateCarrier(DateTimeOffset now)
 {
  if(awaitingCarrier is not {} a||Phase!="Control")return;var keyed=KeyedFor(a.Grant,a.First,now);
  if(keyed.Length==1){awaitingCarrier=null;var c=keyed[0];AddCarrierEvidence(a.Grant,c.Hz,now,(c.Since-a.First).TotalSeconds);BeginProbe(a.Grant,now,c.Hz,"carrier keyed");return;}
  if(now<a.Until)return;awaitingCarrier=null;
  Log(now,keyed.Length>1?$"LCN {a.Grant.Lcn}: {keyed.Length} carriers keyed at once ({string.Join(", ",keyed.Select(k=>PlanCsv.MHz(k.Hz)))}); no carrier evidence":$"LCN {a.Grant.Lcn}: no candidate keyed up in the capture");
  BeginProbe(a.Grant,now);
 }
 private void AddCarrierEvidence(SurveyGrant g,long hz,DateTimeOffset now,double delay)
 {
  string call="carrier:"+g.Call;if(Data.Evidence.Any(e=>e.Call==call&&e.Lcn==g.Lcn&&e.Hz==hz))return;if(Data.Evidence.Count>=20000)return;
  Data.Evidence.Add(new(g.Lcn,hz,g.Slot,g.Group,g.Radio,g.ColorCode,call,now,"Match"));Dirty=true;
  Log(now,$"LCN {g.Lcn}: carrier keyed on {PlanCsv.MHz(hz)} MHz {delay:+0.0;-0.0} s from the grant (TG {g.Group}) · "+Rows().First(r=>r.Lcn==g.Lcn&&r.Hz==hz).Status);
 }
 internal const int SilentLimit=3;
 // Carrier activity seen while on control (key-ups per frequency), used only to order tests.
 private readonly Dictionary<long,int> recentKeyUps=[];private readonly Dictionary<long,DateTimeOffset> keyUpSeen=[];
 private void NoteKeyUps(){foreach(var c in Carriers?.Invoke()??[])if(c.InSpan&&c.Keyed&&(!keyUpSeen.TryGetValue(c.Hz,out var s)||s!=c.Since)){keyUpSeen[c.Hz]=c.Since;recentKeyUps[c.Hz]=recentKeyUps.GetValueOrDefault(c.Hz)+1;}}
 // Tier III channel numbers usually follow the site's plan (base + number x step). With two or more passed channels that
 // agree on one linear plan, predict the frequency for another LCN. A prediction only steers a test; it is never evidence.
 internal long? PredictHz(int lcn)
 {
  if(Data.Protocol!="DMR Tier III"&&!rasHints)return null;
  var pts=Rows().Where(r=>r.Status=="Passed"&&r.Hz>0).GroupBy(r=>r.Lcn).Where(g=>g.Count()==1).Select(g=>(Lcn:(double)g.Key,Hz:(double)g.First().Hz)).OrderBy(p=>p.Lcn).ToArray();
  if(pts.Length<2||pts[^1].Lcn==pts[0].Lcn)return null;double step=(pts[^1].Hz-pts[0].Hz)/(pts[^1].Lcn-pts[0].Lcn);if(step<=0||step>100000)return null;double baseHz=pts[0].Hz-pts[0].Lcn*step;
  if(pts.Any(p=>Math.Abs(baseHz+p.Lcn*step-p.Hz)>500))return null;return (long)Math.Round(baseHz+lcn*step);
 }
 internal void Suggest(int lcn,long hz,DateTimeOffset now){if(!Data.Frequencies.Contains(hz))throw new IOException("Pick one of this site's candidate frequencies.");if(!Data.Observed.Contains(lcn))Data.Observed.Add(lcn);Data.Suggested[lcn]=hz;Dirty=true;Log(now,$"Suggestion: test LCN {lcn} on {PlanCsv.MHz(hz)} MHz first at its next assignment (a suggestion is never evidence)");}
 // Strong CSBKs (slot type clean) that all fail CRC while the Tier III Short LC decodes: Motorola RAS.
 private bool CheckRas(DmrObservation f,DateTimeOffset now)
 {
  if(f.DataType==3&&f.SlotCorrections<=1&&f.ColorCode is >=0 and <=15){if(f.LinkValid)rasValid++;else rasFailed++;}
  if(f.DataType==-2&&f.LinkValid&&f.SystemType=="DMR Tier III")rasShortLc++;
  if(CleanAloha(f))rasAloha++;
  // Dec 12 field (Net 2 / Site 1): an idle RAS control channel may send no decodable Short LC, only a steady stream of
  // ALOHA CSBKs (opcode 25) on clean bursts. A consistent opcode across many clean bursts is not weak-signal noise.
  if(rasValid>0||rasShortLc==0&&rasAloha<RasAlohaMin||rasFailed<RasFailures)return false;
  Data.Access=$"RAS suspected at {PlanCsv.MHz(AppliedHz)} MHz ({rasFailed} CRC-failed control CSBKs, {rasShortLc} valid Short LC, no valid CSBK) {now:u}";Dirty=true;
  if(!rasHints){rasHints=true;Log(now,RasMessage);}Message=RasMessage;
  if(Phase!="Control"&&!IsProbe){Data.ControlHz=AppliedHz;Data.Roles[AppliedHz]="Control — RAS (CSBKs unverifiable)";Data.ControlColorCode??=f.ColorCode;Phase="Control";lastControl=now;Dirty=true;}
  return false;
 }
 // Cap+ voice full LC and the rest-signaling Short LC carry the current rest LSN on non-rest repeaters.
 private static int? RestElsewhere(DmrObservation f)=>f.RestChannel is int lsn&&lsn is >=1 and <=16&&(f.SystemType=="Capacity Plus"&&f.DataType is 1 or 2||f.SystemType=="Motorola rest signaling")?lsn:null;
 internal static int RepeaterOf(int lsn)=>(lsn+1)/2;
 // Best known frequency for a Cap+ repeater (LCN): passed first, then the strongest tentative row.
 internal long RepeaterHz(int lcn)=>Rows().Where(r=>r.Lcn==lcn&&r.Hz>0&&r.Calls>0&&r.Status is "Passed" or "Tentative").OrderByDescending(r=>r.Status=="Passed").ThenByDescending(r=>r.Calls).FirstOrDefault()?.Hz??0;
 private bool FollowRest(int lsn,DateTimeOffset now)
 {
  int lcn=RepeaterOf(lsn);long hz=RepeaterHz(lcn);
  if(hz==AppliedHz)return false;
  if(hz==0||!Data.Frequencies.Contains(hz)){if(!restUnknownLogged.TryGetValue(lsn,out var at)||(now-at).TotalSeconds>=30){restUnknownLogged[lsn]=now;Log(now,$"Rest moved to LSN {lsn} (repeater {lcn}): "+(hz==0?"not yet mapped to a candidate":"mapped outside the candidate list")+"; waiting / searching");}return false;}
  if((now-lastRestMove).TotalSeconds<3)return false;lastRestMove=now;
  Log(now,$"Rest moved to LSN {lsn} (repeater {lcn}); jumping to {PlanCsv.MHz(hz)} MHz");Request(hz,"Returning",now);return true;
 }
 // Returns true when discovery jumped to another frequency.
 private bool RestStatus(long hz,int lsn,int cc,DateTimeOffset episode,DateTimeOffset now,RestRun run,bool camping=false)
 {
  int lcn=RepeaterOf(lsn);long known=RepeaterHz(lcn);
  if(known!=0&&known!=hz){run.Reset();if(!camping&&FollowRest(lsn,now))return true;return false;}
  if(run.Feed(lsn,now))AddRestSighting(hz,lsn,cc,episode,now);return false;
 }
 private void AddRestSighting(long hz,int lsn,int cc,DateTimeOffset episode,DateTimeOffset now)
 {
  int lcn=RepeaterOf(lsn);
  string call=$"rest2:{lsn}:{episode.ToUnixTimeMilliseconds()}";if(Data.Evidence.Any(e=>e.Call==call&&e.Hz==hz))return;
  if(Data.Evidence.Count>=20000){Stop("Research evidence limit reached; export and archive before continuing");return;}
  Data.Evidence.Add(new(lcn,hz,(lsn-1)%2+1,0,null,cc,call,now,"Match"));if(!Data.Observed.Contains(lcn))Data.Observed.Add(lcn);Dirty=true;
  var row=Rows().First(c=>c.Lcn==lcn&&c.Hz==hz);Log(now,$"Rest self-ID: LSN {lsn} held on {PlanCsv.MHz(hz)} MHz for {RestRunSeconds:0}+ s = repeater {lcn} · {row.Status}");
 }
 private void BeginProbe(SurveyGrant grant,DateTimeOffset now,long prefer=0,string why="")
 {
  // A frequency that has passed for another LCN belongs to that LCN at this site, so it is not tested for others.
  var claimed=Rows().Where(r=>r.Status=="Passed"&&r.Lcn!=grant.Lcn&&r.Hz>0).Select(r=>r.Hz).ToHashSet();
  var available=Data.Frequencies.Where(h=>h!=Data.ControlHz&&!claimed.Contains(h)&&!Data.Rejected.ContainsKey($"{grant.Lcn}:{h}")).ToArray();if(available.Length==0)return;var rows=Rows().Where(c=>c.Lcn==grant.Lcn&&c.Hz>0&&Data.Frequencies.Contains(c.Hz)&&!c.Status.StartsWith("Rejected")).OrderByDescending(c=>c.Calls).ToArray();
  bool conflict=rows.Any(c=>c.Status.StartsWith("Conflict"));if(conflict){Log(now,$"LCN {grant.Lcn}: conflicting evidence; review required");return;}
  long hz=rows.FirstOrDefault(c=>c.Status=="Passed")?.Hz??0;
  if(hz==0&&prefer>0&&available.Contains(prefer))hz=prefer;
  if(hz==0&&Data.Suggested.TryGetValue(grant.Lcn,out long suggested)){Data.Suggested.Remove(grant.Lcn);Dirty=true;if(available.Contains(suggested)){hz=suggested;why="your suggestion";}}
  if(hz==0&&PredictHz(grant.Lcn) is long predicted&&available.FirstOrDefault(h=>Math.Abs(h-predicted)<=2500) is long near&&near>0&&Data.Silent.GetValueOrDefault($"{grant.Lcn}:{near}")<2){hz=near;why=$"channel-plan prediction {PlanCsv.MHz(predicted)}";}
  if(hz==0){
   // Least-tested first (round robin when counts are equal); recently active carriers first among equals;
   // a frequency silent 3+ times for this LCN goes to the back.
   hz=available.OrderBy(h=>Data.Silent.GetValueOrDefault($"{grant.Lcn}:{h}")>=SilentLimit?1:0).ThenBy(h=>Data.Tries.GetValueOrDefault($"{grant.Lcn}:{h}")).ThenBy(h=>recentKeyUps.GetValueOrDefault(h)>0?0:1).ThenBy(h=>Array.IndexOf(Data.Frequencies,h)).First();
   if(Data.Silent.GetValueOrDefault($"{grant.Lcn}:{hz}")>=SilentLimit)why="all candidates tested; retrying the least silent";
   // Explore all candidates once per call; a known tentative match is revisited on later calls.
   var tentative=rows.FirstOrDefault(c=>c.Calls>0&&!Data.Evidence.Any(e=>e.Call==grant.Call&&e.Lcn==grant.Lcn&&e.Hz==c.Hz&&e.Result=="Match"));if(tentative!=null)hz=tentative.Hz;
  }
  if(Data.Evidence.Any(e=>e.Call==grant.Call&&e.Lcn==grant.Lcn&&e.Hz==hz&&e.Result=="Match"))return;
  string tk=$"{grant.Lcn}:{hz}";Data.Tries[tk]=Data.Tries.GetValueOrDefault(tk)+1;Dirty=true;
  pending=grant;Request(hz,"Tuning probe",now);Log(now,$"Testing LCN {grant.Lcn} / slot {grant.Slot} / TG {grant.Group} at {PlanCsv.MHz(hz)}"+(why.Length>0?$" ({why})":""));
 }
 private void ObserveVoice(DmrObservation f,DateTimeOffset now)
 {
  if(pending is not {} g||now<g.Seen||(now-g.Seen).TotalSeconds>Math.Max(10,Data.FollowSeconds+8)||f.DataType is not(1 or 2)||!f.Group||f.Slot!=g.Slot)return;
  bool same=f.Destination==g.Group&&(!g.Radio.HasValue||f.Source is null or 0||g.Radio==f.Source)&&f.ColorCode==g.ColorCode;
  if(f.DataType==2){if(same&&confirmedThisProbe){Data.Calls.Remove($"{g.Lcn}:{g.Slot}");Dirty=true;Log(now,"Matching call terminator; next call may supply independent evidence");pending=null;Request(Data.ControlHz,"Returning",now);}return;}
  if(!same){AddEvidence(g,f,now,"Contradiction");Log(now,"Different decoded call — retained as contradictory evidence");if(Phase=="Following"){pending=null;Request(Data.ControlHz,"Returning",now);}return;}
  bool first=!confirmedThisProbe;AddEvidence(g,f,now,"Match");confirmedThisProbe=true;Data.Roles[AppliedHz]="Voice — observed";Dirty=true;
  Log(now,$"LCN {g.Lcn}: matching full LC; "+Rows().First(c=>c.Lcn==g.Lcn&&c.Hz==AppliedHz).Status);
  // Keep a short terminator-observation window. Following is bounded even if the terminator is missed.
  bool follow=Data.Follow&&(Passed(g.Lcn)||Data.TryTentative);if(first){deadline=now.AddSeconds(follow||Data.WaitForEnd?Data.FollowSeconds:2);if(follow)Phase="Following";}
 }
 private void AddEvidence(SurveyGrant g,DmrObservation f,DateTimeOffset now,string result)
 {
  if(Data.Evidence.Any(e=>e.Call==g.Call&&e.Lcn==g.Lcn&&e.Hz==AppliedHz&&e.Result==result))return;
  if(Data.Evidence.Count>=20000){Stop("Research evidence limit reached; export and archive before continuing");return;}
  Data.Evidence.Add(new(g.Lcn,AppliedHz,g.Slot,g.Group,f.Source,f.ColorCode,g.Call,now,result));Dirty=true;
 }
 // Two-receiver discovery (camping receiver). This receiver stays on control/rest and records
 // assignments; a second receiver waits on one unresolved candidate and reports group full LC from
 // voice headers and terminators. Because it is already listening when a call starts, it hears the
 // header that a single receiver arriving after the assignment usually misses.
 private sealed record CampGrant(long Id,int Lcn,int Slot,uint Group,uint? Radio,int ColorCode,bool Status,DateTimeOffset First,DateTimeOffset Last);
 private readonly List<CampGrant> campGrants=[];private long campSerial;private bool camp;private long campCurrent;private int campIndex=-1;
 private DateTimeOffset campDeadline,campCheckAt,campActivity=DateTimeOffset.MinValue;
 internal bool Camping=>Running&&camp;internal long CampAppliedHz{get;private set;}internal int CampUnmatched{get;private set;}
 internal const double CampRepeatSeconds=4,CampHeaderSeconds=8,CampTerminatorSeconds=180,CampEarlySeconds=1,CampActivitySeconds=3;
 // Capacity Plus channel status lists one-byte talkgroups; full LC carries the whole ID.
 internal static bool CampGroupMatches(uint assigned,bool fromStatus,uint voice)=>fromStatus?(voice&0xFF)==assigned:voice==assigned;
 private void RecordCampGrant(int lcn,int slot,uint group,uint? radio,int cc,bool status,DateTimeOffset now)
 {
  campGrants.RemoveAll(g=>(now-g.Last).TotalSeconds>CampTerminatorSeconds);
  int i=campGrants.FindLastIndex(g=>g.Lcn==lcn&&g.Slot==slot&&g.Group==group&&(g.Radio==null||radio==null||g.Radio==radio)&&(now-g.Last).TotalSeconds<=CampRepeatSeconds);
  if(i>=0){campGrants[i]=campGrants[i] with{Last=now,Radio=campGrants[i].Radio??radio};return;}
  if(campGrants.Count>=2000)campGrants.RemoveAt(0);
  campGrants.Add(new(++campSerial,lcn,slot,group,radio,cc,status,now,now));
 }
 private long[] CampOpen(){var rows=Rows();return Data.Frequencies.Where(h=>h!=Data.ControlHz&&!(Data.Roles.TryGetValue(h,out string? role)&&role.StartsWith("Control"))&&!rows.Any(r=>r.Hz==h&&r.Status=="Passed")).ToArray();}
 internal long CampTarget(DateTimeOffset now)
 {
  if(!Camping)return 0;if(campCurrent!=0&&now<campCheckAt)return campCurrent;campCheckAt=now.AddSeconds(1);
  var open=CampOpen();
  if(open.Length==0){if(campCurrent!=0)Log(now,"Every candidate is mapped or is control/rest; camping receiver idle");campCurrent=0;CampAppliedHz=0;return 0;}
  bool tuning=campCurrent!=0&&CampAppliedHz!=campCurrent;bool active=(now-campActivity).TotalSeconds<CampActivitySeconds;
  if(campCurrent!=0&&open.Contains(campCurrent)&&(tuning||now<campDeadline||active))return campCurrent;
  campIndex=(campIndex+1)%open.Length;long next=open[campIndex];
  if(next==campCurrent&&CampAppliedHz==next){campDeadline=now.AddSeconds(Data.CampSeconds);return next;}
  campCurrent=next;CampAppliedHz=0;campDeadline=now.AddSeconds(Data.CampSeconds+6);Log(now,"Camping receiver moving to "+PlanCsv.MHz(next)+" MHz");return next;
 }
 internal void CampApplied(long hz,DateTimeOffset now){if(!Camping||hz!=campCurrent)return;CampAppliedHz=hz;campEpisodeAt=now;campRun.Reset();campDeadline=now.AddSeconds(Data.CampSeconds);Log(now,"Camping on "+PlanCsv.MHz(hz)+" MHz; waiting for a call to start there");}
 internal void ObserveCamp(DmrReception r)
 {
  if(!Camping||CampAppliedHz==0||r.Context.Replay||r.Context.FrequencyHz!=CampAppliedHz)return;var f=r.Fields;var now=r.Seen;long hz=CampAppliedHz;
  if(f.LinkValid&&f.SlotCorrections<=1&&Compatible(f)&&(Data.ControlColorCode is not int ccc||ccc==f.ColorCode)&&Role(f)=="Rest — last observed"&&f.RestChannel is int self&&self is >=1 and <=16){RestStatus(hz,self,f.ColorCode,campEpisodeAt,now,campRun,true);campActivity=now;return;}
  if(f.DataType is 1 or 2)campRun.Reset();
  if(!f.LinkValid||f.SlotCorrections>1||f.ColorCode is <0 or >15||f.DataType is not(1 or 2)||!f.Group||f.Destination is not uint tg||tg==0||!Compatible(f))return;
  campActivity=now;bool header=f.DataType==1;string what=header?"call start":"call end";
  var matches=campGrants.Where(g=>CampGroupMatches(g.Group,g.Status,tg)&&(g.Radio==null||f.Source is null or 0||g.Radio==f.Source)&&(f.Slot==null||f.Slot==g.Slot)&&(now-g.First).TotalSeconds>=-CampEarlySeconds&&(header?(now-g.First).TotalSeconds<=CampHeaderSeconds:(now-g.Last).TotalSeconds<=CampTerminatorSeconds)).ToArray();
  var lcns=matches.Select(g=>g.Lcn).Distinct().ToArray();
  if(lcns.Length==0){CampUnmatched++;Log(now,$"{PlanCsv.MHz(hz)} MHz: {what} for TG {tg} without a matching recent assignment; not counted");return;}
  if(lcns.Length>1){Log(now,$"TG {tg} was recently assigned to LCNs {string.Join("/",lcns.Order())}; ambiguous, not counted");return;}
  var g=matches.OrderByDescending(x=>x.First).First();
  if(f.ColorCode!=g.ColorCode){Log(now,$"LCN {g.Lcn}: matching TG on {PlanCsv.MHz(hz)} MHz but color code {f.ColorCode} differs from the assignment's {g.ColorCode}; not counted");return;}
  string call=$"camp:{g.First.ToUnixTimeMilliseconds()}:{g.Id}";
  if(Data.Evidence.Any(e=>e.Call==call&&e.Lcn==g.Lcn&&e.Hz==hz&&e.Result=="Match"))return;
  if(Data.Evidence.Count>=20000){Stop("Research evidence limit reached; export and archive before continuing");return;}
  Data.Evidence.Add(new(g.Lcn,hz,g.Slot,g.Group,f.Source is uint s&&s>0?s:g.Radio,f.ColorCode,call,now,"Match"));Data.Roles[hz]="Voice — observed";if(!Data.Observed.Contains(g.Lcn))Data.Observed.Add(g.Lcn);Dirty=true;
  var row=Rows().First(c=>c.Lcn==g.Lcn&&c.Hz==hz);Log(now,$"LCN {g.Lcn} = {PlanCsv.MHz(hz)} MHz: matching {what} (TG {tg}) · {row.Status} {row.Attempts}");
  if(row.Status=="Passed")campCheckAt=now;
 }
 internal bool Passed(int lcn)=>Rows().Any(c=>c.Lcn==lcn&&c.Status=="Passed");
 internal SurveyRow[] Rows()
 {
  var rows=new List<SurveyRow>();foreach(int lcn in Data.Observed.Order()){
   var groups=Data.Evidence.Where(e=>e.Lcn==lcn).GroupBy(e=>e.Hz).ToArray();if(groups.Length==0){rows.Add(new(lcn,0,0,Data.Required,"Searching","Assignment observed; frequency unresolved"));continue;}
   foreach(var group in groups){long hz=group.Key;bool rejected=Data.Rejected.ContainsKey($"{lcn}:{hz}");int calls=group.Where(e=>e.Result=="Match").Select(e=>e.Call.StartsWith("carrier:")?e.Call[8..]:e.Call).Distinct().Count();int carrier=group.Count(e=>e.Result=="Match"&&e.Call.StartsWith("carrier:"));
    // Rest self-ID episodes: two separate sightings, or one plus a matched call, confirm a Cap+ repeater.
    int rest=group.Where(e=>e.Result=="Match"&&e.Call.StartsWith("rest2:")).Select(e=>e.Call).Distinct().Count(),voiceCalls=calls-rest;
    bool conflict=calls>0&&(Data.Evidence.Any(e=>e.Result=="Match"&&(e.Lcn==lcn&&e.Hz!=hz||e.Hz==hz&&e.Lcn!=lcn)&&!Data.Rejected.ContainsKey($"{e.Lcn}:{e.Hz}"))||group.Any(e=>e.Result=="Contradiction"));
    string state=rejected?"Rejected — user review":!Data.Frequencies.Contains(hz)?"Outside candidate list":conflict?"Conflict — review":calls>=Data.Required||rest>=2||rest>=1&&voiceCalls>=1?"Passed":calls>0?"Tentative":"Inconclusive";
    rows.Add(new(lcn,hz,calls,Data.Required,state,(rest>0?$"{rest} rest self-ID; ":"")+(carrier>0?$"{carrier} carrier key-up; ":"")+$"{group.Count(e=>e.Result=="Contradiction")} contradictions; latest "+group.Max(e=>e.Seen).ToString("u")));
   }
  }return rows.ToArray();
 }
 internal string Summary{get{var ids=Data.Observed.Distinct().ToArray();int mapped=ids.Count(Passed);return ids.Length==0?"Inventory unknown — waiting for assignments":mapped==ids.Length?$"All {mapped} observed carriers mapped — total inventory unknown":$"LCN map incomplete — {mapped}/{ids.Length} observed carriers mapped";}}
 internal void Reject(int lcn,long hz){if(Running)throw new IOException("Stop discovery before reviewing a candidate.");Data.Rejected[$"{lcn}:{hz}"]=hz;Dirty=true;}
 internal void MarkDirty()=>Dirty=true;
 internal void Save(string file){if(!Dirty)return;Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file+".tmp",JsonSerializer.Serialize(Data,new JsonSerializerOptions{WriteIndented=true}));File.Move(file+".tmp",file,true);Dirty=false;}
 internal void Load(string file){if(new FileInfo(file).Length>16000000)throw new IOException("Research file exceeds limit");var d=JsonSerializer.Deserialize<SurveyDocument>(File.ReadAllText(file))??throw new IOException("Empty research file");if(d.Version!=1||d.Excluded==null||d.Excluded.Length>512||d.Frequencies==null||d.Evidence==null||d.Calls==null||d.NextCandidate==null||d.Observed==null||d.Roles==null||d.Rejected==null||d.Roles.Count>512||d.Rejected.Count>20000||d.Required is <1 or >20||d.DwellSeconds is <2 or >15||d.FollowSeconds is <5 or >60||d.CampSeconds is <10 or >600||d.Evidence.Count>20000||d.Observed.Count>4094||d.Calls.Count>8188||d.Frequencies.Length>512)throw new IOException("Invalid research data; original left unchanged");if(d.Protocol==null||d.Protocol.Length>100||d.Frequencies.Distinct().Count()!=d.Frequencies.Length||d.Observed.Distinct().Count()!=d.Observed.Count||d.Excluded.Any(h=>h<=0||h>6000000000)||d.Calls.Any(p=>p.Key.Length>40||p.Value==null||p.Value.Length>200)||d.Roles.Any(p=>p.Key<=0||p.Key>6000000000||p.Value==null||p.Value.Length>500))throw new IOException("Invalid research fields; original left unchanged");new LcnSurvey().Configure(d.Scope,d.ControlHz,d.Frequencies,d.Required);if(d.Evidence.Any(e=>e==null||e.Lcn is <1 or >4094||(e.Hz<=0||e.Hz>6000000000)||e.Slot is not(1 or 2)||e.Result is not("Match" or "Contradiction")||string.IsNullOrEmpty(e.Call)||e.Call.Length>200||e.ColorCode is <0 or >15||e.Group>16777215||e.Group==0&&!e.Call.StartsWith("rest"))||d.Observed.Any(l=>l is <1 or >4094)||d.NextCandidate.Values.Any(i=>i<0))throw new IOException("Invalid evidence; original left unchanged");if(d.ControlColorCode is <0 or >15)throw new IOException("Invalid control color code");d.Access??="";// Single-status rest evidence from 0.54.0-test5 / 0.55.1 proved unreliable in the field; it is discarded.
d.Evidence.RemoveAll(e=>e.Call.StartsWith("rest:"));if(d.Access.Length>500)throw new IOException("Invalid access note");Data=d;Dirty=false;Stop("Saved research loaded — Resume when ready");}
}
