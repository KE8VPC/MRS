using System.IO;
namespace MRS;

internal static class IdsBookTests
{
 internal static void Run(Action<bool,string> check)
 {
  string root=Path.Combine(Path.GetTempPath(),"mrs-ids-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);string file=Path.Combine(root,"ids.json");
  var book=new IdsBook(file);var now=DateTimeOffset.UtcNow;const string scope="DMR:DMR Tier III:Network 5:Site 1";
  var voice=new DmrObservation(0,1,2,12345,91,true,true,"","Full LC valid"){SystemType="DMR Tier III"};
  check(IdsBook.FromScope(scope)=="DMR · DMR Tier III · Network 5"&&IdsBook.DmrSystem(voice,null)=="DMR · DMR Tier III · CC 0","Systems are named from the saved scope without the site, or from the decoded type and color code");
  check(book.ObserveDmr(voice,451600000,now,scope)==2&&book.ObserveDmr(voice with{LinkValid=false},451600000,now,scope)==0&&book.ObserveDmr(voice with{SlotCorrections=2},451600000,now,scope)==0,"A validated group voice LC records its talkgroup and radio; failed or heavily corrected decodes record nothing");
  book.ObserveDmr(voice,463500000,now.AddSeconds(5),scope);var tg=book.Find("DMR · DMR Tier III · Network 5","Talkgroup","91")!;var radio=book.Find("DMR · DMR Tier III · Network 5","Radio","12345")!;
  check(tg.Count==2&&tg.Frequencies.StartsWith("463.5")&&radio.Related=="TG 91","Counts, recent frequencies and a radio's talkgroups are kept");
  var priv=voice with{Group=false,Destination=777};book.ObserveDmr(priv,451600000,now,scope);check(book.Find("DMR · DMR Tier III · Network 5","Radio","777")?.Related=="private from 12345","Private calls record both radios");
  var ltr=new DmrObservation(-1,-1,null,null,null,false,true,"",""){SystemType="LTR Standard",Area=0,Home=5,LtrGroup=123};book.ObserveDmr(ltr,452999000,now,null);check(book.Find("LTR · Area 0","Talkgroup","0-05-123")!=null,"LTR groups are recorded as area-home-group");
  book.Label("DMR · DMR Tier III · Network 5","Talkgroup","91","Maintenance","refinery; ops",null,"Guess");
  check(book.Alias("DMR · DMR Tier III · Network 5","Talkgroup","91")=="Maintenance"&&IdsBook.WithAlias("91","Maintenance")=="91 (Maintenance)","Aliases, tags and confidence can be set and are shown with the ID");
  book.Save();var reload=new IdsBook(file);check(reload.Find("DMR · DMR Tier III · Network 5","Talkgroup","91") is {Alias:"Maintenance",Tags:"refinery; ops",Confidence:"Guess",Count:2},"The IDs list survives save and reload");
  string csv=Path.Combine(root,"ids.csv");reload.ExportCsv(csv,reload.Entries());var fresh=new IdsBook(Path.Combine(root,"other.json"));check(fresh.ImportCsv(csv)==reload.Entries().Length&&fresh.Alias("DMR · DMR Tier III · Network 5","Talkgroup","91")=="Maintenance","CSV export and import round-trip aliases");
  string dsd=Path.Combine(root,"DSDPlus.groups");File.WriteAllLines(dsd,["; DSD+ 1.101; group records","P25,       0,    5505,     50,  Normal,    4920,  2020/11/02  5:48,  \"Fire dispatch\"","P25,       0,    5508,     50,  Normal,     830,  2020/11/02  4:36,  \"\""]);
  check(fresh.ImportDsdPlus(dsd,"Talkgroup",null)==2&&fresh.Find("P25 · DSD+ net 0","Talkgroup","5505") is {Alias:"Fire dispatch",Count:4920}&&fresh.Find("P25 · DSD+ net 0","Talkgroup","5508")?.Last?.Year==2020,"DSD+ group files import aliases, hit counts and dates");
  check(fresh.ImportDsdPlus(dsd,"Talkgroup","P25 · BEE00-348")==2&&fresh.Find("P25 · BEE00-348","Talkgroup","5505")?.Alias=="Fire dispatch","DSD+ records can be imported into a chosen system");
  bool refused=false;try{book.Label("","Talkgroup","1","x");}catch(IOException){refused=true;}check(refused&&book.Remove([tg])==1&&book.Find("DMR · DMR Tier III · Network 5","Talkgroup","91")==null,"Labels need a system; selected IDs can be removed");
  File.WriteAllText(file,"{broken");var broken=new IdsBook(file);broken.Label("X","Radio","1","a");broken.Save();check(File.ReadAllText(file)=="{broken"&&broken.Error.Length>0,"A damaged ids.json is left unchanged instead of being overwritten");
  // Sweep carrier detection.
  var bins=Enumerable.Repeat(-100f,8192).ToArray();double start=461800000,span=2400000;for(int i=0;i<8192;i++){double hz=start+(i+.5)*span/8192;if(Math.Abs(hz-462500000)<=4000)bins[i]=-70;if(Math.Abs(hz-(start+span/2))<2000)bins[i]=-60;}
  var found=RemoteSweepMath.Carriers(bins,start,span,2000000);check(found.Length==1&&Math.Abs(found[0].Hz-462500000)<600&&found[0].SnrDb>25,"Sweep finds a carrier's center and ignores the capture-center (DC) spike");
  try{Directory.Delete(root,true);}catch{}
 }
}
