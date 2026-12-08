using System.IO;
namespace MRS;

internal static class LcnCampTests
{
 internal static void Run(Action<bool,string> check)
 {
  var now=DateTimeOffset.UtcNow;const long control=451600000,first=451925000,second=461800000;
  DmrObservation Grant(uint tg=91,uint? radio=123,int lcn=3,int slot=2)=>new(6,3,1,radio,tg,true,true,"","CRC valid"){SystemType="DMR Tier III",Network=5,Site=1,GrantChannel=lcn,GrantSlot=slot,Detail="Tier III group voice grant"};
  DmrObservation Lc(uint tg=91,uint? radio=123,int type=1,int? slot=2,int cc=6)=>new(cc,type,slot,radio,tg,true,true,"","Full LC valid");
  DmrReception R(DmrObservation f,long hz,DateTimeOffset t,bool replay=false)=>new(f,new("synthetic","Synthetic camp",replay,hz),t);
  LcnSurvey New(){var m=new LcnSurvey();m.Configure("DMR:DMR Tier III:Network 5:Site 1",control,[control,first,second]);m.Start(now,true);m.Applied(control,now);return m;}
  void Call(LcnSurvey s,long hz,DateTimeOffset t){s.Observe(R(Grant(),control,t));s.ObserveCamp(R(Lc(),hz,t.AddSeconds(.4)));s.ObserveCamp(R(Lc(type:2),hz,t.AddSeconds(6)));}
  var m=New();m.Observe(R(Grant(),control,now));
  check(m.Camping&&m.Phase=="Control"&&m.DesiredHz==control&&m.Rows().Any(r=>r.Lcn==3&&r.Hz==0),"Two-receiver LCN discovery keeps the control receiver on control and records the assignment without probing");
  long camp=m.CampTarget(now);check(camp is first or second,"The camping receiver is sent to an unresolved non-control candidate");
  m.ObserveCamp(R(Lc(),camp,now.AddSeconds(.4)));check(m.Data.Evidence.Count==0,"Nothing counts before the camping receiver acknowledges its tune");
  m.CampApplied(camp,now.AddSeconds(.5));
  Call(m,camp,now.AddSeconds(1));var row=m.Rows().Single(r=>r.Lcn==3&&r.Hz==camp);
  check(row.Calls==1&&row.Status=="Tentative"&&m.Data.Roles[camp]=="Voice — observed","A call start matched to a recent assignment is evidence, and its own call end does not count twice");
  Call(m,camp,now.AddSeconds(20));Call(m,camp,now.AddSeconds(40));
  check(m.Passed(3)&&m.Rows().Single(r=>r.Lcn==3&&r.Status=="Passed").Hz==camp,"Three separate assignments heard starting on the camped frequency pass the mapping");
  long next=m.CampTarget(now.AddSeconds(47));check(next!=0&&next!=camp&&next!=control,"After a frequency passes, the camping receiver moves to the next unresolved candidate");
  var n=New();long hz=n.CampTarget(now);n.CampApplied(hz,now);
  n.ObserveCamp(R(Lc(),hz,now.AddSeconds(1)));check(n.Data.Evidence.Count==0&&n.CampUnmatched==1,"A call with no recent assignment is reported but not counted");
  n.Observe(R(Grant(),control,now.AddSeconds(2)));n.ObserveCamp(R(Lc(),hz,now.AddSeconds(22)));check(n.Data.Evidence.Count==0,"A call start long after the assignment is not matched to it");
  n.ObserveCamp(R(Lc(type:2),hz,now.AddSeconds(60)));check(n.Data.Evidence.Count==1,"A call end within the call window still matches its assignment");
  var o=New();hz=o.CampTarget(now);o.CampApplied(hz,now);o.Observe(R(Grant(),control,now.AddSeconds(1)));
  o.ObserveCamp(R(Lc(radio:999),hz,now.AddSeconds(1.4)));o.ObserveCamp(R(Lc(slot:1),hz,now.AddSeconds(1.5)));o.ObserveCamp(R(Lc(cc:7),hz,now.AddSeconds(1.6)));o.ObserveCamp(R(Lc() with{LinkValid=false},hz,now.AddSeconds(1.7)));o.ObserveCamp(R(Lc(),hz,now.AddSeconds(1.8),true));o.ObserveCamp(R(Lc(),hz==first?second:first,now.AddSeconds(1.9)));
  check(o.Data.Evidence.Count==0,"A different radio, slot or color code, failed validation, replay or another frequency never counts");
  var p=New();hz=p.CampTarget(now);p.CampApplied(hz,now);p.Observe(R(Grant(lcn:3),control,now.AddSeconds(1)));p.Observe(R(Grant(radio:null,lcn:4),control,now.AddSeconds(1.1)));p.ObserveCamp(R(Lc(radio:null),hz,now.AddSeconds(1.5)));
  check(p.Data.Evidence.Count==0,"A talkgroup assigned to two channel numbers at once is ambiguous and not counted");
  check(LcnSurvey.CampGroupMatches(91,true,347)&&!LcnSurvey.CampGroupMatches(91,false,347)&&LcnSurvey.CampGroupMatches(91,false,91),"Capacity Plus one-byte status talkgroups match a full talkgroup by its low byte");
  var q=New();hz=q.CampTarget(now);q.CampApplied(hz,now);check(q.CampTarget(now.AddSeconds(46))!=hz,"A quiet candidate is left after the camp time");
  var s=New();hz=s.CampTarget(now);s.CampApplied(hz,now);s.ObserveCamp(R(Lc(),hz,now.AddSeconds(44.5)));
  check(s.CampTarget(now.AddSeconds(46))==hz,"An active call on the camped candidate keeps the receiver there past the camp time");
  s.Stop();check(!s.Camping&&s.CampAppliedHz==0,"Stopping discovery releases camping state");
  var single=new LcnSurvey();single.Configure("DMR:DMR Tier III:Network 5:Site 1",control,[control,first,second]);single.Start(now);single.Applied(control,now);single.Observe(R(Grant(),control,now));
  check(!single.Camping&&single.Phase=="Tuning probe"&&single.CampTarget(now)==0,"Single-receiver discovery is unchanged and never asks for a camping receiver");
  string root=Path.Combine(Path.GetTempPath(),"mrs-camp-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);string file=Path.Combine(root,"research.json");
  m.Data.CampSeconds=90;m.Stop();m.Save(file);var loaded=new LcnSurvey();loaded.Load(file);
  var legacy=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsObject();legacy.Remove("CampSeconds");File.WriteAllText(file,legacy.ToJsonString());var old=new LcnSurvey();old.Load(file);
  check(loaded.Data.CampSeconds==90&&old.Data.CampSeconds==45&&old.Passed(3),"Camp time is saved, and research saved before this feature still loads with its evidence");
  Directory.Delete(root,true);
 }
}
