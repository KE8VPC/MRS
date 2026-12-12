using System.IO;
namespace MRS;

// Audit finish (Dec 12, 2026): atomic saves (M1), session log retention (A2-2) and talkgroup names in the IDs list (M4).
internal static class AuditFinishTests
{
 internal static void Run(Action<bool,string> check)
 {
  check(RemoteControlServer.Shared.File==RemoteControlServer.DefaultFile&&RemoteControlServer.DefaultFile.EndsWith("remote-control.json"),"The shared remote control reads the saved remote-control.json (token and on/off)");
  string root=Path.Combine(Path.GetTempPath(),"mrs-auditfinish-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  try
  {
   string file=Path.Combine(root,"sub","settings.json");AtomicFile.WriteAllText(file,"one");AtomicFile.WriteAllText(file,"two");
   check(File.ReadAllText(file)=="two"&&!File.Exists(file+".tmp"),"Settings are saved through a temporary file and moved into place, leaving no partial file");
   var now=new DateTime(2026,12,12,12,0,0,DateTimeKind.Utc);
   foreach(var d in new[]{"20260801","20260920","20261201"})File.WriteAllText(Path.Combine(root,$"session-{d}.log"),"x");File.WriteAllText(Path.Combine(root,"session-notes.log"),"keep");
   int removed=MainWindow.PruneSessionLogs(root,now,90);
   check(removed==1&&!File.Exists(Path.Combine(root,"session-20260801.log"))&&File.Exists(Path.Combine(root,"session-20260920.log"))&&File.Exists(Path.Combine(root,"session-notes.log")),"Session logs older than 90 days are removed; newer logs and other files are kept");
   var p25=new TalkgroupRecord{System="P25:BEE00-348",Talkgroup=54830,Label="Mercer Co"};var p25b=new TalkgroupRecord{System="P25:x",Talkgroup=1,Wacn=0xBEE00,SystemId=0x348};
   check(MainWindow.IdsSystemFor(p25)=="P25 · BEE00-348"&&MainWindow.IdsSystemFor(p25b)=="P25 · BEE00-348","P25 talkgroup labels map to the same IDs-list system as live P25 traffic");
   var book=new IdsBook(Path.Combine(root,"ids.json"));book.Label(MainWindow.IdsSystemFor(p25)!,"Talkgroup","54830","Mercer Co");
   check(book.Alias("P25 · BEE00-348","Talkgroup","54830")=="Mercer Co","A talkgroup name saved from the Talkgroups tab is found in the IDs list");
  }
  finally{try{Directory.Delete(root,true);}catch{}}
 }
}
