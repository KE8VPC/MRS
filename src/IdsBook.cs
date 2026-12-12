using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace MRS;

// 0.55.2: talkgroups and radio IDs heard per system, with user aliases, tags, notes and confidence.
// Local only: ids.json is never included in packages, bundles or website sync (radio IDs can identify people).
public sealed class IdEntry
{
 public string System{get;set;}="";public string Kind{get;set;}="Talkgroup";public string Id{get;set;}="";
 public string Alias{get;set;}="";public string Tags{get;set;}="";public string Notes{get;set;}="";public string Confidence{get;set;}="";
 public DateTimeOffset? First{get;set;}public DateTimeOffset? Last{get;set;}public long Count{get;set;}
 public string Frequencies{get;set;}="";public string Related{get;set;}="";
 public string LastHeard=>Last?.ToLocalTime().ToString("yyyy-MM-dd HH:mm")??"";
 internal string Key=>IdsBook.Key(System,Kind,Id);
}
internal sealed class IdsBook
{
 internal const int MaxEntries=50000,MaxList=12;internal static readonly string[] Kinds=["Talkgroup","Radio"];
 internal static IdsBook Shared{get;}=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MRS","ids.json"));
 private readonly object gate=new();private readonly Dictionary<string,IdEntry> map=[];private readonly string file;private bool loaded;
 internal bool Dirty{get;private set;}internal string Error{get;private set;}="";internal int Version{get;private set;}
 internal IdsBook(string file){this.file=file;}
 internal static string Key(string system,string kind,string id)=>system.Trim().ToLowerInvariant()+"|"+kind.Trim().ToLowerInvariant()+"|"+id.Trim().ToLowerInvariant();
 internal IdEntry[] Entries(){Load();lock(gate)return map.Values.ToArray();}
 internal string[] Systems(){Load();lock(gate)return map.Values.Select(e=>e.System).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();}
 internal void Load()
 {
  lock(gate){if(loaded)return;loaded=true;
   try{if(File.Exists(file)){if(new FileInfo(file).Length>64_000_000)throw new IOException("ids.json is too large");foreach(var e in JsonSerializer.Deserialize<IdEntry[]>(File.ReadAllText(file))??[])if(Valid(e))map[e.Key]=e;}}
   catch(Exception ex){Error="IDs file left unchanged: "+ex.Message;}}
 }
 private static bool Valid(IdEntry e)=>e.System.Length is >0 and <=200&&Kinds.Contains(e.Kind)&&e.Id.Length is >0 and <=40&&e.Alias.Length<=200&&e.Tags.Length<=300&&e.Notes.Length<=2000&&e.Confidence.Length<=40;
 internal void Save()
 {
  lock(gate){if(!Dirty||Error.Length>0)return;try{Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file+".tmp",JsonSerializer.Serialize(map.Values.OrderBy(e=>e.System).ThenBy(e=>e.Kind).ThenBy(e=>e.Id.Length).ThenBy(e=>e.Id).ToArray(),new JsonSerializerOptions{WriteIndented=true}));File.Move(file+".tmp",file,true);Dirty=false;}catch(Exception ex){Error="IDs could not be saved: "+ex.Message;}}
 }
 private static string AddList(string list,string value){if(value.Length==0)return list;var items=list.Split(", ",StringSplitOptions.RemoveEmptyEntries).ToList();items.Remove(value);items.Insert(0,value);return string.Join(", ",items.Take(MaxList));}
 // Records one decoded appearance. Returns false when ignored (invalid or the book is full).
 internal bool Observe(string system,string kind,string id,long? hz,DateTimeOffset seen,string related="")
 {
  Load();if(system.Length is 0 or >200||!Kinds.Contains(kind)||id.Length is 0 or >40||id=="0")return false;
  lock(gate){string key=Key(system,kind,id);if(!map.TryGetValue(key,out var e)){if(map.Count>=MaxEntries)return false;e=new(){System=system,Kind=kind,Id=id,First=seen};map[key]=e;}
   if(e.Count<long.MaxValue)e.Count++;if(e.Last is not {} last||seen>last)e.Last=seen;if(hz is long f&&f>0)e.Frequencies=AddList(e.Frequencies,PlanCsv.MHz(f));e.Related=AddList(e.Related,related);Dirty=true;Version++;return true;}
 }
 internal IdEntry? Find(string system,string kind,string id){Load();lock(gate)return map.GetValueOrDefault(Key(system,kind,id));}
 internal string Alias(string system,string kind,string id)=>Find(system,kind,id)?.Alias??"";
 internal static string WithAlias(string id,string alias)=>alias.Length>0?$"{id} ({alias})":id;
 internal IdEntry Label(string system,string kind,string id,string? alias,string? tags=null,string? notes=null,string? confidence=null)
 {
  Load();if(system.Trim().Length is 0 or >200)throw new IOException("A system is required.");if(!Kinds.Contains(kind))throw new IOException("Kind must be Talkgroup or Radio.");if(id.Trim().Length is 0 or >40)throw new IOException("An ID is required.");
  lock(gate){string key=Key(system,kind,id);if(!map.TryGetValue(key,out var e)){if(map.Count>=MaxEntries)throw new IOException("The IDs list is full.");e=new(){System=system.Trim(),Kind=kind,Id=id.Trim()};map[key]=e;}
   if(alias!=null)e.Alias=alias.Trim()[..Math.Min(200,alias.Trim().Length)];if(tags!=null)e.Tags=tags.Trim()[..Math.Min(300,tags.Trim().Length)];if(notes!=null)e.Notes=notes.Trim()[..Math.Min(2000,notes.Trim().Length)];if(confidence!=null)e.Confidence=confidence.Trim()[..Math.Min(40,confidence.Trim().Length)];
   Dirty=true;Version++;return e;}
 }
 internal void Touched(){lock(gate){Dirty=true;Version++;}}
 internal int Remove(IEnumerable<IdEntry> entries){lock(gate){int n=0;foreach(var e in entries)if(map.Remove(e.Key))n++;if(n>0){Dirty=true;Version++;}return n;}}
 internal static readonly string[] CsvColumns=["system","kind","id","alias","tags","notes","confidence","first_seen","last_seen","count","frequencies","related"];
 internal void ExportCsv(string path,IEnumerable<IdEntry> entries)=>PlanCsv.Write(path,entries.Select(e=>new Dictionary<string,string>{{"system",e.System},{"kind",e.Kind},{"id",e.Id},{"alias",e.Alias},{"tags",e.Tags},{"notes",e.Notes},{"confidence",e.Confidence},{"first_seen",e.First?.ToString("O")??""},{"last_seen",e.Last?.ToString("O")??""},{"count",e.Count.ToString(CultureInfo.InvariantCulture)},{"frequencies",e.Frequencies},{"related",e.Related}}),CsvColumns);
 // CSV import merges: existing aliases/tags/notes are replaced only by non-empty values; counts are kept.
 internal int ImportCsv(string path)
 {
  var lines=File.ReadAllLines(path);if(lines.Length==0)return 0;var head=SplitCsv(lines[0]).Select(h=>h.Trim().ToLowerInvariant()).ToArray();int Col(string n)=>Array.IndexOf(head,n);
  if(Col("system")<0||Col("id")<0)throw new IOException("CSV needs at least system and id columns.");int n=0;
  foreach(var line in lines.Skip(1)){var c=SplitCsv(line);string V(string name){int i=Col(name);return i>=0&&i<c.Length?c[i]:"";}
   string kind=V("kind").Length>0?(V("kind").StartsWith("r",StringComparison.OrdinalIgnoreCase)?"Radio":"Talkgroup"):"Talkgroup";if(V("system").Length==0||V("id").Length==0)continue;
   Label(V("system"),kind,V("id"),Empty(V("alias")),Empty(V("tags")),Empty(V("notes")),Empty(V("confidence")));n++;}
  return n;
  static string? Empty(string v)=>v.Length==0?null:v;
 }
 internal static string[] SplitCsv(string line)
 {
  var cells=new List<string>();var cur=new System.Text.StringBuilder();bool quoted=false;
  for(int i=0;i<line.Length;i++){char ch=line[i];if(quoted){if(ch=='"'){if(i+1<line.Length&&line[i+1]=='"'){cur.Append('"');i++;}else quoted=false;}else cur.Append(ch);}else if(ch=='"')quoted=true;else if(ch==','){cells.Add(cur.ToString());cur.Clear();}else cur.Append(ch);}
  cells.Add(cur.ToString());return cells.ToArray();
 }
 // DSD+ 1.101 DSDPlus.groups / DSDPlus.radios: protocol, networkID, id, priority, override, hits, timestamp, "alias".
 internal static readonly Regex DsdLine=new(@"^\s*([A-Za-z0-9+]+)\s*,\s*([0-9A-Fa-f.\-]+)\s*,\s*([0-9]+)\s*,\s*[^,]*,\s*[^,]*,\s*([0-9]+)\s*,\s*([^,]*),\s*""(.*)""\s*$");
 internal int ImportDsdPlus(string path,string kind,string? targetSystem)
 {
  int n=0;foreach(var line in File.ReadLines(path)){if(line.TrimStart().StartsWith(';'))continue;var m=DsdLine.Match(line);if(!m.Success)continue;
   string system=targetSystem??$"{m.Groups[1].Value.ToUpperInvariant()} · DSD+ net {m.Groups[2].Value}";string id=m.Groups[3].Value;string alias=m.Groups[6].Value.Trim();
   Load();lock(gate){string key=Key(system,kind,id);bool exists=map.TryGetValue(key,out var e);if(!exists){if(map.Count>=MaxEntries)break;e=new(){System=system,Kind=kind,Id=id};map[key]=e;}
    if(alias.Length>0&&e!.Alias.Length==0)e.Alias=alias;if(long.TryParse(m.Groups[4].Value,out long hits)&&!exists)e!.Count=hits;
    if(DateTimeOffset.TryParseExact(Regex.Replace(m.Groups[5].Value.Trim(),@"\s+"," "),["yyyy/MM/dd H:mm","yyyy/MM/dd HH:mm"],CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out var at)){e!.First??=at;if(e.Last is not {} l||at>l)e.Last=at;}
    if(!e!.Notes.Contains("DSD+"))e.Notes=(e.Notes+" Imported from DSD+.").Trim();Dirty=true;Version++;n++;}}
  return n;
 }
 // System keys. Library site scopes are reused without the site part (talkgroups and radios are system-wide).
 internal static string FromScope(string scope){var parts=scope.Split(':');return string.Join(" · ",parts.Length>=4?parts.Take(parts.Length-1):parts);}
 internal static string DmrSystem(DmrObservation f,string? scope)
 {
  if(!string.IsNullOrEmpty(scope))return FromScope(scope);
  if(f.Area.HasValue)return $"LTR · Area {f.Area}";string variant=f.SystemType is "DMR (type unknown)" or "DMR"?"Unidentified system":f.SystemType=="Motorola rest signaling"?"Capacity Plus":f.SystemType;
  return f.Network is int n?$"DMR · {variant} · Network {n}":$"DMR · {variant} · CC {f.ColorCode}";
 }
 // Records talkgroups/radios from one validated DMR, Cap+, Con+, Tier III or LTR observation.
 internal int ObserveDmr(DmrObservation f,long? hz,DateTimeOffset seen,string? scope)
 {
  if(!f.LinkValid||f.SlotCorrections>1)return 0;string system=DmrSystem(f,scope);int n=0;
  if(f.Area.HasValue){if(f.LtrGroup is int g&&g is >0 and <255&&f.Home is int h)n+=Observe(system,"Talkgroup",$"{f.Area}-{h:00}-{g:000}",hz,seen)?1:0;return n;}
  if(f.Destination is uint dst&&dst>0){if(f.Group){n+=Observe(system,"Talkgroup",dst.ToString(CultureInfo.InvariantCulture),hz,seen)?1:0;if(f.Source is uint src&&src>0)n+=Observe(system,"Radio",src.ToString(CultureInfo.InvariantCulture),hz,seen,"TG "+dst)?1:0;}
   else{if(f.Source is uint src&&src>0)n+=Observe(system,"Radio",src.ToString(CultureInfo.InvariantCulture),hz,seen,"private to "+dst)?1:0;n+=Observe(system,"Radio",dst.ToString(CultureInfo.InvariantCulture),hz,seen,f.Source is uint s2&&s2>0?"private from "+s2:"")?1:0;}}
  return n;
 }
 internal static string P25System(P25Identity id)=>id is {Wacn:not null,SystemId:not null}?$"P25 · {id.Wacn:X5}-{id.SystemId:X3}":$"P25 · NAC {id.Nac:X3}";
 internal int ObserveP25(PacketObservation p)
 {
  if(!p.IsValidated||p.Replay||p.P25Identity is not {} id)return 0;string system=P25System(id);int n=0;
  foreach(var a in p.P25Assignments??[]){if(a.TalkgroupId>0)n+=Observe(system,"Talkgroup",a.TalkgroupId.ToString(CultureInfo.InvariantCulture),p.FrequencyHz,p.ObservedUtc)?1:0;if(a.SourceRadioId is int r&&r>0)n+=Observe(system,"Radio",r.ToString(CultureInfo.InvariantCulture),p.FrequencyHz,p.ObservedUtc,a.TalkgroupId>0?"TG "+a.TalkgroupId:"")?1:0;}
  return n;
 }
}
