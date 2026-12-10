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
  check(!ras.Running&&ras.Message==LcnSurvey.RasMessage&&ras.Data.Access.Contains("RAS"),"Strong control CSBKs that all fail CRC beside a valid Tier III Short LC stop discovery with a RAS message instead of hopping");
  var open=Tier();open.Observe(R(Short(2,5,1),tsc,now));open.Observe(R(Csbk(true),tsc,now));for(int i=0;i<LcnSurvey.RasFailures*2;i++)open.Observe(R(Csbk(false),tsc,now.AddMilliseconds(60*i)));
  check(open.Running&&open.Data.Access.Length==0,"One CRC-valid control CSBK rules out RAS; weak-signal CRC failures alone never flag a site");
  var weak=Tier();for(int i=0;i<LcnSurvey.RasFailures*2;i++)weak.Observe(R(Csbk(false),tsc,now.AddMilliseconds(60*i)));check(weak.Running,"CRC failures without a Tier III Short LC are not reported as RAS");
  ras.Start(now.AddSeconds(5));check(ras.Running&&ras.Data.Access.Length==0&&ras.Events.Any(e=>e.Contains("Previously flagged")),"Restarting a RAS-flagged site re-checks it and logs the previous finding");
  // Capacity Plus rest self-identification.
  DmrObservation Status(int lsn,int cc=6){var p=new byte[12];p[0]=0xBE;p[1]=0x10;p[2]=(byte)(0xC0|lsn);int crc=TrunkSignaling.Crc16(p.AsSpan(0,10))^0xA5A5;p[10]=(byte)(crc>>8);p[11]=(byte)crc;return TrunkSignaling.Enrich(new(cc,3,1,null,null,false,false,"",""),p);}
  DmrObservation CapVoice(int rest)=>new(6,1,1,123,91,true,true,"","Full LC valid"){SystemType="Capacity Plus",RestChannel=rest,Detail="Capacity Plus full link control"};
  const long r1=452312500,r2=452412500,r3=463600000;
  var cap=new LcnSurvey();cap.Configure("DMR:Capacity Plus:CC 6 group (unverified):Site 1",r3,[r1,r2,r3]);cap.Start(now);cap.Applied(r3,now);
  check(Status(5).RestChannel==5&&LcnSurvey.Role(Status(5)).StartsWith("Rest"),"Synthetic Cap+ channel status carries its own rest LSN");
  cap.Observe(R(Status(5),r3,now));cap.Observe(R(Status(5),r3,now.AddSeconds(1)));
  check(cap.Rows().Single(r=>r.Lcn==3&&r.Hz==r3).Status=="Tentative"&&cap.Rows().Single(r=>r.Lcn==3).Calls==1,"One rest self-ID episode (LSN 5 on 463.600) is tentative evidence for repeater 3, counted once per visit");
  cap.Stop();cap.Start(now.AddSeconds(20));cap.Applied(r3,now.AddSeconds(20));cap.Observe(R(Status(5),r3,now.AddSeconds(21)));
  check(cap.Passed(3)&&cap.RepeaterHz(3)==r3,"A second separate rest self-ID sighting confirms the repeater without needing three calls");
  cap.Stop();cap.Data.ControlHz=r1;for(int i=0;i<2;i++){var at=now.AddSeconds(40+i*20);cap.Stop();cap.Start(at);cap.Applied(r1,at);cap.Observe(R(Status(1),r1,at.AddSeconds(1)));}
  check(cap.Passed(1)&&cap.Phase=="Control"&&cap.AppliedHz==r1,"Rest LSN 1 maps repeater 1 and discovery holds on that rest channel");
  cap.Observe(R(CapVoice(5),r1,now.AddSeconds(90)));
  check(cap.Phase=="Returning"&&cap.DesiredHz==r3&&cap.Events.Last().Contains("LSN 5"),"When the rest moves to a mapped LSN, discovery jumps straight to that repeater instead of searching");
  cap.Applied(r3,now.AddSeconds(91));cap.Observe(R(CapVoice(7),r3,now.AddSeconds(92)));
  check(cap.Running&&cap.DesiredHz==r3&&cap.Events.Any(e=>e.Contains("LSN 7")&&e.Contains("not yet mapped")),"A move to an unmapped LSN is reported instead of guessed");
  cap.Observe(R(Status(1),r3,now.AddSeconds(93)));check(!cap.Data.Evidence.Any(e=>e.Lcn==1&&e.Hz==r3),"A rest LSN that contradicts an already-mapped repeater is not counted");
  cap.Stop();string root=Path.Combine(Path.GetTempPath(),"mrs-test5-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);string file=Path.Combine(root,"cap.json");cap.Save(file);var loaded=new LcnSurvey();loaded.Load(file);
  check(loaded.Passed(1)&&loaded.Passed(3)&&loaded.Data.Evidence.Any(e=>e.Group==0&&e.Call.StartsWith("rest:")),"Rest self-ID evidence survives save and reload");
  try{Directory.Delete(root,true);}catch{}
 }
}
