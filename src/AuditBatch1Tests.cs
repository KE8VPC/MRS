using System.IO;
namespace MRS;

// Audit batch 1 (Dec 12, 2026): Codex C1, C2, C3, C5.
internal static class AuditBatch1Tests
{
 internal static void Run(Action<bool,string> check)
 {
  string root=Path.Combine(Path.GetTempPath(),"mrs-audit1-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  // C3: JSON null token / bad port must not crash; unreadable file is kept, remote control stays off.
  string rc=Path.Combine(root,"remote-control.json");File.WriteAllText(rc,"{\"Enabled\":false,\"Port\":8765,\"Token\":null}");
  var a=new RemoteControlServer{File=rc};bool threw=false;try{a.Load();}catch{threw=true;}
  check(!threw&&a.Current.Token.Length==48&&a.Current.Token.All(Uri.IsHexDigit)&&!a.Current.Enabled,"A remote-control file with a null token no longer crashes startup; a fresh token is made and remote control stays off");
  File.WriteAllText(rc,"{\"Enabled\":true,\"Port\":99,\"Token\":\"zz\"}");var b=new RemoteControlServer{File=rc};b.Load();check(b.Current.Port==8765&&b.Current.Token.Length==48,"Bad ports and malformed tokens are replaced with safe values");
  File.WriteAllText(rc,"{broken");var c=new RemoteControlServer{File=rc};c.Load();
  check(!c.Current.Enabled&&c.Status.Contains("could not be read")&&Directory.GetFiles(root,"remote-control.damaged-*.json").Length==1&&File.ReadAllText(Directory.GetFiles(root,"remote-control.damaged-*.json")[0])=="{broken","An unreadable remote-control file is kept as a .damaged copy before defaults are written, and remote control is off");
  // C2: the shared preserve helper.
  string s=Path.Combine(root,"settings.json");File.WriteAllText(s,"{half");string kept=DamagedFiles.Preserve(s);check(kept.Contains(".damaged-")&&File.ReadAllText(kept)=="{half"&&DamagedFiles.Note(kept).Contains(Path.GetFileName(kept))&&DamagedFiles.Preserve(Path.Combine(root,"missing.json"))=="","A damaged settings file is copied aside (and reported) before it can be replaced by defaults");
  // C1: an over-long edit made directly in the table must not make the row vanish on reload.
  string ids=Path.Combine(root,"ids.json");var book=new IdsBook(ids);var e=book.Label("DMR · Test","Talkgroup","5","Ops");e.Alias=new string('x',250);e.Notes=new string('n',2500);book.Touched();book.Save();
  var again=new IdsBook(ids);var back=again.Find("DMR · Test","Talkgroup","5");
  check(back!=null&&back.Alias.Length==250&&back.Notes.Length==2500&&again.Warning.Contains("longer than the limit"),"A row with over-long text reloads intact with a warning instead of silently disappearing");
  bool refused=false;try{again.Label("DMR · Test","Talkgroup","6",new string('y',201));}catch(IOException){refused=true;}
  check(refused&&again.Find("DMR · Test","Talkgroup","6")==null,"Labeling past the limit is refused and creates nothing");
  File.WriteAllText(ids,"[{\"System\":\"\",\"Kind\":\"Talkgroup\",\"Id\":\"7\"},{\"System\":\"DMR · Test\",\"Kind\":\"Radio\",\"Id\":\"8\"}]");var q=new IdsBook(ids);
  check(q.Entries().Length==1&&q.Warning.Contains("set aside")&&Directory.GetFiles(root,"ids.quarantine-*.json").Length==1,"Rows without a usable system/ID are set aside in a quarantine file, never silently dropped");
  File.WriteAllText(ids,"{not json");var dmg=new IdsBook(ids);dmg.Entries();check(dmg.Error.Contains(".damaged-")&&File.ReadAllText(ids)=="{not json","A damaged ids.json is left unchanged and a copy is kept");
  try{Directory.Delete(root,true);}catch{}
 }
}
