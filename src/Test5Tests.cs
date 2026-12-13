using System.IO;
namespace MRS;

// 0.54.0-preview2-test5: RAS detection, C/P Short LC, Tier III radio-style numbering, Cap+ rest self-ID mapping.
internal static class Test5Tests
{
 internal static void Run(Action<bool,string> check)
 {
  var now=DateTimeOffset.UtcNow;
  static void Set(byte[] p,int start,int length,int value){for(int i=0;i<length;i++){int bit=start+i;if(((value>>(length-1-i))&1)!=0)p[bit/8]|=(byte)(0x80>>(bit%8));}}
  DmrObservation Short(int op,int net,int site,int cc=6){var p=new byte[4];Set(p,0,4,op);Set(p,4,2,1);Set(p,6,7,net);Set(p,13,5,site);return DmrShortControl.Parse(p,new(cc,7,1,null,null,false,true,"",""))!;}
  var c=Short(2,3,11);var t=Short(3,3,11);
  check(c.Network==3&&c.Site==11&&c.Detail.StartsWith(DmrShortControl.ControlParms)&&c.Detail.Contains("radio-style Net 4 / Site 12"),"Tier III C_SYS_Parms Short LC is labeled as the control channel and shows radio-style +1 numbering beside raw values");
  check(t.Detail.StartsWith(DmrShortControl.TrafficParms)&&LcnSurvey.Role(c)=="Control — Short LC"&&LcnSurvey.Role(t)=="Traffic — Short LC","P_SYS_Parms is labeled as a traffic channel and the two Short LC roles stay distinct");
  DmrReception R(DmrObservation f,long hz,DateTimeOffset time)=>new(f,new("synthetic","Synthetic test5",false,hz),time);
  const long tsc=451600000,tv=452300000;
  DmrObservation Csbk(bool valid)=>new(6,3,1,null,null,false,valid,"",valid?"CRC valid":"CSBK CRC failed"){SystemType=valid?"DMR Tier III":"DMR (type unknown)",Detail=valid?"ALOHA · model 1":"CSBK opcode 19 · FID 00",Network=valid?5:null,Site=valid?1:null};
  LcnSurvey Tier(){var m=new LcnSurvey();m.Configure("DMR:DMR Tier III:Network 5:Site 1",tsc,[tsc,tv]);m.Start(now);m.Applied(tsc,now);return m;}
  var ras=Tier();ras.Observe(R(Short(2,5,1),tsc,now));check(ras.Phase=="Control","A control-channel Short LC holds discovery on the control channel even when CSBKs are unreadable");
  for(int i=0;i<LcnSurvey.RasFailures;i++)ras.Observe(R(Csbk(false),tsc,now.AddMilliseconds(60*i)));
  check(ras.Running&&ras.Phase=="Control"&&ras.Message==LcnSurvey.RasMessage&&ras.Data.Access.Contains("RAS"),"Strong control CSBKs that all fail CRC beside a valid Tier III Short LC are reported as RAS; discovery stays on control in hint mode instead of hopping");
  // RAS hint mode (Dec 12): an unverified grant must repeat on a clean burst before a probe, and records no evidence by itself.
  DmrObservation Grant(int lcn,int tg,int corrections=0){var p=new byte[12];p[0]=49;Set(p,16,12,lcn);Set(p,28,1,1);Set(p,32,24,tg);Set(p,56,24,7001);return new DmrObservation(6,3,1,null,null,false,false,"","CSBK CRC failed"){Payload=Convert.ToHexString(p),SlotCorrections=corrections};}
  var hint=TrunkSignaling.UnverifiedTierIIIGrant(Grant(5,1234));check(hint is {Lcn:5,Slot:2,Tg:1234,Radio:7001},"An unverified Tier III grant is read from a CRC-failed payload without any key");
  int evidence=ras.Data.Evidence.Count;ras.Observe(R(Grant(5,1234),tsc,now.AddSeconds(2)));bool afterOne=ras.Phase=="Control";
  ras.Observe(R(Grant(6,1234,2),tsc,now.AddSeconds(2.2)));ras.Observe(R(Grant(5,1234),tsc,now.AddSeconds(2.4)));
  check(afterOne&&ras.Phase=="Tuning probe"&&ras.DesiredHz==tv&&ras.Data.Evidence.Count==evidence&&ras.Data.Observed.Contains(5),"A RAS grant probes only after the same grant repeats on a clean burst, and adds no evidence until validated voice is heard");
  var open=Tier();open.Observe(R(Short(2,5,1),tsc,now));open.Observe(R(Csbk(true),tsc,now));for(int i=0;i<LcnSurvey.RasFailures*2;i++)open.Observe(R(Csbk(false),tsc,now.AddMilliseconds(60*i)));
  check(open.Running&&open.Data.Access.Length==0,"One CRC-valid control CSBK rules out RAS; weak-signal CRC failures alone never flag a site");
  // Carrier key-up matching (Dec 12, user: verify by automation; suggestions only steer).
  {
   const long tv2=451700000,tv3=451925000;CarrierState[] states=[];
   LcnSurvey Ras(){var m=new LcnSurvey();m.Configure("DMR:DMR Tier III:Network 5:Site 1",tsc,[tsc,tv,tv2,tv3]);m.Data.Required=2;m.Start(now);m.Applied(tsc,now);m.Carriers=()=>states;m.Observe(R(Short(2,5,1,0),tsc,now));for(int i=0;i<LcnSurvey.RasFailures;i++)m.Observe(R(Csbk(false) with{ColorCode=0},tsc,now.AddMilliseconds(30*i)));return m;}
   DmrObservation G(int lcn,int tg){var o=Grant(lcn,tg);return o with{ColorCode=0};}
   var c1=Ras();var t0=now.AddSeconds(5);states=[new(tv2,true,true,t0.AddSeconds(0.3),18),new(tv,true,false,t0,0)];
   c1.Observe(R(G(73,810),tsc,t0));c1.Observe(R(G(73,810),tsc,t0.AddSeconds(0.5)));
   var row=c1.Rows().FirstOrDefault(r=>r.Lcn==73&&r.Hz==tv2);
   check(row is {Calls:1,Status:"Tentative"}&&row.Evidence.Contains("carrier key-up")&&c1.DesiredHz==tv2,"One candidate keying up right after a RAS grant is recorded as automatic carrier evidence and tested first");
   c1.Applied(tv2,t0.AddSeconds(0.8));c1.Tick(t0.AddSeconds(10));c1.Applied(tsc,t0.AddSeconds(10.2));c1.Observe(R(Short(2,5,1,0),tsc,t0.AddSeconds(10.3)));
   var t1=t0.AddSeconds(30);states=[new(tv2,true,true,t1.AddSeconds(0.2),17)];c1.Observe(R(G(73,811),tsc,t1));c1.Observe(R(G(73,811),tsc,t1.AddSeconds(0.4)));
   check(c1.Rows().Any(r=>r.Lcn==73&&r.Hz==tv2&&r.Status=="Passed"),"Two separate calls matched by carrier key-up pass the LCN without readable voice");
   var c2=Ras();var t2=now.AddSeconds(5);states=[new(tv2,true,true,t2.AddSeconds(0.1),15),new(tv3,true,true,t2.AddSeconds(0.2),15)];
   c2.Observe(R(G(6,805),tsc,t2));c2.Observe(R(G(6,805),tsc,t2.AddSeconds(0.4)));c2.Tick(t2.AddSeconds(2.5));
   check(!c2.Data.Evidence.Any(e=>e.Call.StartsWith("carrier:"))&&c2.Events.Any(e=>e.Contains("carriers keyed at once")),"Two carriers keying together give no carrier evidence");
   var c3=Ras();var t3=now.AddSeconds(5);states=[new(tv3,true,true,t3.AddSeconds(-20),15)];c3.Suggest(55,tv3,t3);
   c3.Observe(R(G(55,820),tsc,t3));c3.Observe(R(G(55,820),tsc,t3.AddSeconds(0.4)));c3.Tick(t3.AddSeconds(2.5));
   check(c3.DesiredHz==tv3&&!c3.Data.Evidence.Any(e=>e.Lcn==55)&&c3.Data.Suggested.Count==0&&c3.Events.Any(e=>e.Contains("your suggestion")),"A user suggestion steers the next test only; a carrier already up before the grant and the suggestion itself add no evidence");
  }
  {
   // Test order: claimed frequencies skipped, silent ones pushed back, channel-plan prediction steers.
   const long a=451000000,b=451100000,cc3=451200000;CarrierState[] none=[];
   var m=new LcnSurvey();m.Configure("DMR:DMR Tier III:Network 5:Site 1",tsc,[tsc,a,b,cc3]);m.Data.Required=1;m.Start(now);m.Applied(tsc,now);m.Carriers=()=>none;m.Observe(R(Short(2,5,1,0),tsc,now));for(int i=0;i<LcnSurvey.RasFailures;i++)m.Observe(R(Csbk(false) with{ColorCode=0},tsc,now.AddMilliseconds(30*i)));
   m.Data.Observed.AddRange([10,20]);m.Data.Evidence.Add(new(10,a,1,1,null,0,"carrier:x1",now,"Match"));m.Data.Evidence.Add(new(20,cc3,1,1,null,0,"carrier:x2",now,"Match"));
   check(m.PredictHz(15)==451100000&&m.PredictHz(30)==451400000,"Two passed Tier III channels on one linear plan predict another channel's frequency");
   var t4=now.AddSeconds(5);DmrObservation G2(int lcn,int tg)=>Grant(lcn,tg) with{ColorCode=0};
   m.Observe(R(G2(15,900),tsc,t4));m.Observe(R(G2(15,900),tsc,t4.AddSeconds(0.3)));m.Tick(t4.AddSeconds(2));
   check(m.DesiredHz==b&&m.Events.Any(e=>e.Contains("channel-plan prediction")),"A channel-plan prediction picks the next test (steering only)");
   var n=new LcnSurvey();n.Configure("DMR:DMR Tier III:Network 5:Site 1",tsc,[tsc,a,b,cc3]);n.Data.Observed.AddRange([10,40]);n.Data.Evidence.Add(new(10,a,1,1,null,0,"carrier:y",now,"Match"));n.Data.Required=1;n.Data.Silent["40:451100000"]=3;
   n.Start(now);n.Applied(tsc,now);n.Carriers=()=>none;n.Observe(R(Short(2,5,1,0),tsc,now));for(int i=0;i<LcnSurvey.RasFailures;i++)n.Observe(R(Csbk(false) with{ColorCode=0},tsc,now.AddMilliseconds(30*i)));
   n.Observe(R(G2(40,901),tsc,t4));n.Observe(R(G2(40,901),tsc,t4.AddSeconds(0.3)));n.Tick(t4.AddSeconds(2));
   check(n.DesiredHz==cc3,"A frequency passed for another LCN is skipped, and one silent three times goes to the back");
  }
  {
   var meter=new CarrierMeter();meter.SetCandidates([451700000]);var rng=new Random(1);var tm=now;
   byte[] Block(bool tone){var b=new byte[32768];double ph=0;for(int i=0;i<b.Length/2;i++){double x=rng.NextDouble()*6-3,y=rng.NextDouble()*6-3;if(tone){ph+=2*Math.PI*100000/2400000.0;x+=40*Math.Cos(ph);y+=40*Math.Sin(ph);}b[2*i]=(byte)Math.Clamp(127.5+x,0,255);b[2*i+1]=(byte)Math.Clamp(127.5+y,0,255);}return b;}
   for(int i=0;i<20;i++)meter.Feed(Block(false),false,451600000,2400000,tm.AddMilliseconds(14*i));bool idle=!meter.Snapshot()[0].Keyed;
   meter.Feed(Block(true),false,451600000,2400000,tm.AddSeconds(1));var s=meter.Snapshot()[0];
   check(idle&&s.InSpan&&s.Keyed&&s.AboveFloorDb>10,"The carrier meter sees a candidate inside the capture key up above its noise floor");
  }
  // Dec 12 field: an idle RAS control channel with no Short LC, only clean ALOHA CSBKs, is still recognised and held.
  DmrObservation Aloha(){var p=new byte[12];p[0]=25;return new DmrObservation(0,3,1,null,null,false,false,"","CSBK CRC failed"){Payload=Convert.ToHexString(p)};}
  var quiet=new LcnSurvey();quiet.Configure("DMR:DMR Tier III:Network 2:Site 1",tsc,[tsc,tv]);quiet.Start(now);quiet.Applied(tsc,now);
  for(int i=0;i<LcnSurvey.RasFailures;i++)quiet.Observe(R(Aloha(),tsc,now.AddMilliseconds(60*i)));
  check(quiet.Running&&quiet.Phase=="Control"&&quiet.Message==LcnSurvey.RasMessage,"A RAS control channel sending only clean ALOHA CSBKs (no Short LC) is recognised and discovery holds there for grants");
  var weak=Tier();for(int i=0;i<LcnSurvey.RasFailures*2;i++)weak.Observe(R(Csbk(false),tsc,now.AddMilliseconds(60*i)));check(weak.Running,"CRC failures without a Tier III Short LC are not reported as RAS");
  ras.Start(now.AddSeconds(5));check(ras.Running&&ras.Data.Access.Length==0&&ras.Events.Any(e=>e.Contains("Previously flagged")),"Restarting a RAS-flagged site re-checks it and logs the previous finding");
  // Capacity Plus rest self-identification.
  DmrObservation Status(int lsn,int cc=6){var p=new byte[12];p[0]=0xBE;p[1]=0x10;p[2]=(byte)(0xC0|lsn);int crc=TrunkSignaling.Crc16(p.AsSpan(0,10))^0xA5A5;p[10]=(byte)(crc>>8);p[11]=(byte)crc;return TrunkSignaling.Enrich(new(cc,3,1,null,null,false,false,"",""),p);}
  DmrObservation CapVoice(int rest)=>new(6,1,1,123,91,true,true,"","Full LC valid"){SystemType="Capacity Plus",RestChannel=rest,Detail="Capacity Plus full link control"};
  const long r1=452312500,r2=452412500,r3=463600000;
  var cap=new LcnSurvey();cap.Configure("DMR:Capacity Plus:CC 6 group (unverified):Site 1",r3,[r1,r2,r3]);cap.Start(now);cap.Applied(r3,now);
  check(Status(5).RestChannel==5&&LcnSurvey.Role(Status(5)).StartsWith("Rest"),"Synthetic Cap+ channel status carries its own rest LSN");
  void Run(LcnSurvey m,long hz,int lsn,DateTimeOffset from){for(int i=0;i<6;i++)m.Observe(R(Status(lsn),hz,from.AddSeconds(i*3.2)));}
  cap.Observe(R(Status(5),r3,now));cap.Observe(R(Status(5),r3,now.AddSeconds(1)));cap.Observe(R(Status(3),r3,now.AddSeconds(2)));
  check(!cap.Data.Evidence.Any(),"Short channel-status reports (a non-rest repeater naming the current rest) are not counted as a self-ID");
  Run(cap,r3,5,now.AddSeconds(3));
  check(cap.Rows().Single(r=>r.Lcn==3&&r.Hz==r3).Status=="Tentative"&&cap.Rows().Single(r=>r.Lcn==3).Calls==1,"A sustained run of LSN 5 (5+ reports over 15+ s) on 463.600 is one tentative self-ID for repeater 3, counted once per visit");
  cap.Stop();cap.Start(now.AddSeconds(30));cap.Applied(r3,now.AddSeconds(30));Run(cap,r3,5,now.AddSeconds(31));
  check(cap.Passed(3)&&cap.RepeaterHz(3)==r3,"A second separate rest self-ID sighting confirms the repeater without needing three calls");
  cap.Stop();cap.Data.ControlHz=r1;for(int i=0;i<2;i++){var at=now.AddSeconds(60+i*30);cap.Stop();cap.Start(at);cap.Applied(r1,at);Run(cap,r1,1,at.AddSeconds(1));}
  check(cap.Passed(1)&&cap.Phase=="Control"&&cap.AppliedHz==r1,"Rest LSN 1 maps repeater 1 and discovery holds on that rest channel");
  cap.Observe(R(CapVoice(5),r1,now.AddSeconds(130)));
  check(cap.Phase=="Returning"&&cap.DesiredHz==r3&&cap.Events.Last().Contains("LSN 5"),"When the rest moves to a mapped LSN, discovery jumps straight to that repeater instead of searching");
  cap.Applied(r3,now.AddSeconds(131));cap.Observe(R(CapVoice(7),r3,now.AddSeconds(132)));
  check(cap.Running&&cap.DesiredHz==r3&&cap.Events.Any(e=>e.Contains("LSN 7")&&e.Contains("not yet mapped")),"A move to an unmapped LSN is reported instead of guessed");
  cap.Observe(R(Status(1),r3,now.AddSeconds(140)));check(!cap.Data.Evidence.Any(e=>e.Lcn==1&&e.Hz==r3)&&cap.DesiredHz==r1&&cap.Phase=="Returning","A status naming an already-mapped repeater elsewhere means the rest is there: discovery jumps instead of counting it");
  cap.Stop();string root=Path.Combine(Path.GetTempPath(),"mrs-test5-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);string file=Path.Combine(root,"cap.json");cap.Save(file);var loaded=new LcnSurvey();loaded.Load(file);
  check(loaded.Passed(1)&&loaded.Passed(3)&&loaded.Data.Evidence.Any(e=>e.Group==0&&e.Call.StartsWith("rest2:")),"Rest self-ID evidence survives save and reload");
  var legacy=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;var ev=legacy["Evidence"]!.AsArray();var copy=System.Text.Json.Nodes.JsonNode.Parse(ev[0]!.ToJsonString())!;copy["Call"]="rest:3:1";copy["Hz"]=r2;copy["Lcn"]=2;ev.Add(copy);File.WriteAllText(file,legacy.ToJsonString());var cleaned=new LcnSurvey();cleaned.Load(file);
  check(!cleaned.Data.Evidence.Any(e=>e.Call.StartsWith("rest:"))&&cleaned.Passed(1),"Older single-status rest evidence is discarded on load; sustained evidence is kept");
  try{Directory.Delete(root,true);}catch{}
 }
 // Group-folder scope merge and DMR library filing by color-code group.
 internal static void RunFiling(Action<bool,string> check)
 {
  var now=DateTimeOffset.UtcNow;
  const string group="DMR:Capacity Plus:CC 7 group (unverified):Site 1",loose="DMR:Capacity Plus:Unassigned at 452.312500:Unresolved site";
  var merge=FrequencyLibrary.DmrMergeScope([loose,group,group]);check(merge.Problem==null&&merge.Target==group,"A group folder with mixed provisional scopes merges into its most complete scope");
  check(FrequencyLibrary.DmrMergeScope(["DMR:DMR Tier III:Network 5:Site 1","DMR:DMR Tier III:Network 3:Site 11"]).Problem!=null,"Different decoded networks or sites are never merged");
  check(FrequencyLibrary.DmrMergeScope(["DMR:Capacity Plus:CC 1 group (unverified):Unresolved site","DMR:Connect Plus:Network 9:Site 1"]).Problem!=null,"Different decoded DMR system types are never merged");
  string root=Path.Combine(Path.GetTempPath(),"mrs-test5-filing-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  var db=new FrequencyLibrary(Path.Combine(root,"frequencies.json"));var a=new FrequencyItem{Name="Repeater 1",FrequencyHz=452312500,Protocols="DMR",SiteScope=loose,Notes="mine"};var b=new FrequencyItem{Name="Repeater 3",FrequencyHz=463600000,Protocols="DMR",SiteScope=group};db.Upsert(a);db.Upsert(b);
  check(db.MergeDmrScopes([a.Id,b.Id],group)&&db.Items.Where(i=>!i.IsFolder).All(i=>i.SiteScope==group)&&db.Items.Single(i=>i.Id==a.Id) is {Name:"Repeater 1"} kept&&kept.Notes.StartsWith("mine")&&kept.Notes.Contains(loose),"Merging changes only the site scope and records the previous scope in notes");
  db.Undo();check(db.Items.Single(i=>i.Id==a.Id).SiteScope==loose,"One Undo restores the merged scopes");
  DmrObservation Status(int cc){var p=new byte[12];p[0]=0xBE;p[1]=0x10;p[2]=0xC5;int crc=TrunkSignaling.Crc16(p.AsSpan(0,10))^0xA5A5;p[10]=(byte)(crc>>8);p[11]=(byte)crc;return TrunkSignaling.Enrich(new(cc,3,1,null,null,false,false,"",""),p);}
  DmrReception R(DmrObservation f,long hz)=>new(f,new("synthetic","Synthetic test5",false,hz),now);
  var sighting=SiteChannelData.FromDmr(R(Status(6),463600000))!;
  check(sighting.Scope=="DMR:Capacity Plus:CC 6 group (unverified):Unresolved site"&&sighting.Folders.SequenceEqual(["DMR","Capacity Plus","CC 6 group (unverified)"]),"A Cap+ sighting without a decoded network files under a color-code group folder with no empty site placeholder");
  var rest=new DmrObservation(6,-2,1,null,null,false,true,"",""){SystemType="Motorola rest signaling",RestChannel=3,Detail="Cap+ compatible short LC"};var restSighting=SiteChannelData.FromDmr(R(rest,452412500))!;
  check(restSighting.Scope.StartsWith("DMR:Capacity Plus:CC 6 group")&&restSighting.Identifiers.Contains("Motorola rest signaling"),"Motorola rest signaling sightings file with Capacity Plus and keep the evidence text");
  var lib=new FrequencyLibrary(Path.Combine(root,"filing.json"));
  var old=new SiteChannelData("DMR",["DMR","Capacity Plus","Unassigned at 463.600000","Unresolved site"],"DMR:Capacity Plus:Unassigned at 463.600000:Unresolved site",463600000,"","Rest — last observed","Capacity Plus; Network ; Site ; CC 6",Evidence:"Provisional identity");lib.SaveSiteChannels([old]);
  check(lib.Items.Any(i=>i.IsFolder&&i.Name.StartsWith("Unassigned at")),"Fixture starts with an older per-frequency placeholder folder");
  lib.SaveSiteChannels([sighting,restSighting]);var channels=lib.Items.Where(i=>!i.IsFolder).ToArray();var groupFolder=lib.Items.Single(i=>i.IsFolder&&i.Name=="CC 6 group (unverified)");
  check(channels.Length==2&&channels.All(c=>c.ParentId==groupFolder.Id&&c.SiteScope.Contains("CC 6 group")),"A new decode refiles the older entry in place (no duplicate) and same-CC sightings share one group folder");
  check(!lib.Items.Any(i=>i.IsFolder&&(i.Name.StartsWith("Unassigned at")||i.Name=="Unresolved site")),"Placeholder folders left empty by refiling are removed");
  var other=SiteChannelData.FromDmr(R(Status(7),461950000))!;lib.SaveSiteChannels([other]);check(lib.Items.Single(i=>i.FrequencyHz==461950000).SiteScope.Contains("CC 7 group")&&lib.Items.Count(i=>i.IsFolder&&i.Name.EndsWith("group (unverified)"))==2,"A different color code gets its own group");
  try{Directory.Delete(root,true);}catch{}
 }
 // Spectrum click: measured carrier center with band-aware rounding.
 internal static void RunCenter(Action<bool,string> check)
 {
  check(TuneSnap.RoundBandAware(462012340)==462012500&&TuneSnap.RoundBandAware(851012340)==851012250&&TuneSnap.RoundBandAware(155160200)==155160000,"Band-aware rounding: 0.0005 MHz on VHF/UHF, 0.00025 MHz at 700/800 MHz; no channel grid is forced");
  const int n=8192;const double start=460800000,span=2400000,carrier=462012300;var rng=new Random(5);var bins=new float[n];double width=span/n;
  for(int i=0;i<n;i++){double hz=start+(i+.5)*width;bins[i]=(float)(-100+rng.NextDouble()*3+(Math.Abs(hz-carrier)<=4000?40:0));}
  var center=TuneSnap.SignalCenter(bins,start,span,462016000);
  check(center is double c&&Math.Abs(c-carrier)<=width&&TuneSnap.RoundBandAware(c)==462012500,"A click 3.7 kHz off a carrier tunes to its measured center, rounded to 0.0005 MHz");
  check(TuneSnap.SignalCenter(bins,start,span,461500000)==null,"With no carrier near the click, normal snapping is used");
  check(TuneSnap.SignalCenter(bins,14000000,span,14100000)==null&&TuneSnap.Apply(462016123,4,500,[],0)==462016000,"Below 30 MHz (SSB/FT8) the center measurement is skipped; mode 4 falls back to band-aware rounding of the click");
  check(new DisplaySettings{SnapMode=4}.Normalize().SnapMode==4,"Signal-center snap mode is kept in saved display settings");
 }
}
