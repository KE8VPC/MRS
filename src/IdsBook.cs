using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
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
 // 0.58.0 (owner, Dec 15): when a radio was last heard on each talkgroup (or private call), and how often.
 public Dictionary<string,RelatedStat>? RelatedLog{get;set;}
 // 0.59.0: play the alert sound when this talkgroup or radio is heard (Call log).
 public bool Alert{get;set;}
 [JsonIgnore]public string LastTg{get;set;}="";[JsonIgnore]public string RelatedView{get;set;}="";
 internal string Key=>IdsBook.Key(System,Kind,Id);
}
public sealed class RelatedStat{public DateTimeOffset Last{get;set;}public long Count{get;set;}}
internal sealed class IdsBook
{
 internal const int MaxRelatedLog=24;
 internal const int MaxEntries=50000,MaxList=12;internal static readonly string[] Kinds=["Talkgroup","Radio"];
 internal static IdsBook Shared{get;}=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MRS","ids.json"));
 private readonly object gate=new();private readonly Dictionary<string,IdEntry> map=[];private readonly string file;private bool loaded;
 internal bool Dirty{get;private set;}internal string Error{get;private set;}="";internal string Warning{get;private set;}="";internal int Version{get;private set;}
 internal const int AliasMax=200,TagsMax=300,NotesMax=2000,ConfidenceMax=40;
 internal IdsBook(string file){this.file=file;}
 internal string FilePath=>file;
 internal static string Key(string system,string kind,string id)=>system.Trim().ToLowerInvariant()+"|"+kind.Trim().ToLowerInvariant()+"|"+id.Trim().ToLowerInvariant();
 internal IdEntry[] Entries(){Load();lock(gate)return map.Values.ToArray();}
 internal string[] Systems(){Load();lock(gate)return map.Values.Select(e=>e.System).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();}
 internal void Load()
 {
  lock(gate){if(loaded)return;loaded=true;
   try{if(File.Exists(file)){if(new FileInfo(file).Length>64_000_000)throw new IOException("ids.json is too large");
     // Audit batch 1 (Codex C1): rows are never silently dropped. Over-long names load as they are (shown with a
     // warning); only rows without a usable system/kind/id are set aside, in a quarantine file beside ids.json.
     var bad=new List<IdEntry>();int longRows=0;
     foreach(var e in JsonSerializer.Deserialize<IdEntry?[]>(File.ReadAllText(file))??[]){if(e==null)continue;e.Alias??="";e.Tags??="";e.Notes??="";e.Confidence??="";e.Frequencies??="";e.Related??="";
      if(!Identity(e)){bad.Add(e);continue;}if(!WithinLimits(e))longRows++;map[e.Key]=e;}
     if(bad.Count>0){string q=Path.Combine(Path.GetDirectoryName(file)!,$"ids.quarantine-{DateTime.Now:yyyyMMdd-HHmmss}.json");File.WriteAllText(q,JsonSerializer.Serialize(bad,new JsonSerializerOptions{WriteIndented=true}));Warning=$"{bad.Count} ID row(s) had no usable system/kind/ID and were set aside in {Path.GetFileName(q)}.";}
     if(longRows>0)Warning=(Warning+$" {longRows} ID row(s) have a name, tag, note or confidence longer than the limit; shorten them when convenient.").Trim();}}
   catch(Exception ex){Error="IDs file left unchanged: "+ex.Message+DamagedFiles.Note(DamagedFiles.Preserve(file));}}
 }
 private static bool Identity(IdEntry e)=>e.System!=null&&e.System.Length is >0 and <=200&&Kinds.Contains(e.Kind)&&e.Id!=null&&e.Id.Length is >0 and <=40;
 internal static bool WithinLimits(IdEntry e)=>e.Alias.Length<=AliasMax&&e.Tags.Length<=TagsMax&&e.Notes.Length<=NotesMax&&e.Confidence.Length<=ConfidenceMax;
 private static bool Valid(IdEntry e)=>Identity(e)&&WithinLimits(e);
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
   if(e.Count<long.MaxValue)e.Count++;if(e.Last is not {} last||seen>last)e.Last=seen;if(hz is long f&&f>0)e.Frequencies=AddList(e.Frequencies,PlanCsv.MHz(f));e.Related=AddList(e.Related,related);
   if(related.Length>0){e.RelatedLog??=[];if(!e.RelatedLog.TryGetValue(related,out var st)){if(e.RelatedLog.Count>=MaxRelatedLog){var oldest=e.RelatedLog.MinBy(p=>p.Value.Last).Key;e.RelatedLog.Remove(oldest);}st=new(){Last=seen};e.RelatedLog[related]=st;}if(seen>st.Last)st.Last=seen;if(st.Count<long.MaxValue)st.Count++;}
   Dirty=true;Version++;return true;}
 }
 internal IdEntry? Find(string system,string kind,string id){Load();lock(gate)return map.GetValueOrDefault(Key(system,kind,id));}
 internal string Alias(string system,string kind,string id)=>Find(system,kind,id)?.Alias??"";
 internal static string WithAlias(string id,string alias)=>alias.Length>0?$"{id} ({alias})":id;
 // 0.58.0: display text for a radio's talkgroups, with talkgroup aliases and last-heard times, newest first.
 internal static string When(DateTimeOffset t){var l=t.ToLocalTime();return l.Date==DateTime.Today?l.ToString("HH:mm",CultureInfo.InvariantCulture):l.ToString("MM-dd HH:mm",CultureInfo.InvariantCulture);}
 internal string RelatedName(string system,string related)
 {
  if(!related.StartsWith("TG ",StringComparison.Ordinal))return related;string tg=related[3..];string alias=Alias(system,"Talkgroup",tg);return alias.Length>0?$"{alias} ({tg})":related;
 }
 internal void Describe(IdEntry e)
 {
  if(e.RelatedLog is not {Count:>0} log){e.RelatedView=e.Related;e.LastTg="";return;}
  var items=log.OrderByDescending(p=>p.Value.Last).ToArray();
  e.RelatedView=string.Join(", ",items.Select(p=>$"{RelatedName(e.System,p.Key)} {When(p.Value.Last)}"));
  var tg=items.FirstOrDefault(p=>p.Key.StartsWith("TG ",StringComparison.Ordinal));e.LastTg=tg.Key==null?"":$"{RelatedName(e.System,tg.Key)} {When(tg.Value.Last)}";
 }
 internal sealed record TgRadio(string Radio,string Alias,DateTimeOffset Last,long Times){public string LastOnTg=>Last.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);}
 internal TgRadio[] RadiosOn(string system,string tg)
 {
  Load();string key="TG "+tg;lock(gate)return map.Values.Where(e=>e.Kind=="Radio"&&e.System.Equals(system,StringComparison.OrdinalIgnoreCase)&&e.RelatedLog!=null&&e.RelatedLog.ContainsKey(key))
   .Select(e=>new TgRadio(e.Id,e.Alias,e.RelatedLog![key].Last,e.RelatedLog[key].Count)).OrderByDescending(r=>r.Last).ToArray();
 }
 // Alias starting point for an unnamed radio: the alias of the talkgroup it uses most (e.g. "LACP ").
 internal string SuggestAlias(IdEntry radio)
 {
  if(radio.Kind!="Radio"||radio.RelatedLog==null)return "";
  foreach(var p in radio.RelatedLog.Where(p=>p.Key.StartsWith("TG ",StringComparison.Ordinal)).OrderByDescending(p=>p.Value.Count).ThenByDescending(p=>p.Value.Last)){string a=Alias(radio.System,"Talkgroup",p.Key[3..]);if(a.Length>0)return a+" ";}
  return "";
 }
 internal IdEntry Label(string system,string kind,string id,string? alias,string? tags=null,string? notes=null,string? confidence=null)
 {
  Load();if(system.Trim().Length is 0 or >200)throw new IOException("A system is required.");if(!Kinds.Contains(kind))throw new IOException("Kind must be Talkgroup or Radio.");if(id.Trim().Length is 0 or >40)throw new IOException("An ID is required.");
  static string Checked(string v,int max,string what)=>v.Trim().Length<=max?v.Trim():throw new IOException($"{what} is longer than {max} characters; nothing was changed.");
  string? a=alias==null?null:Checked(alias,AliasMax,"Alias"),t=tags==null?null:Checked(tags,TagsMax,"Tags"),n=notes==null?null:Checked(notes,NotesMax,"Notes"),c=confidence==null?null:Checked(confidence,ConfidenceMax,"Confidence");
  lock(gate){string key=Key(system,kind,id);if(!map.TryGetValue(key,out var e)){if(map.Count>=MaxEntries)throw new IOException("The IDs list is full.");e=new(){System=system.Trim(),Kind=kind,Id=id.Trim()};map[key]=e;}
   if(a!=null)e.Alias=a;if(t!=null)e.Tags=t;if(n!=null)e.Notes=n;if(c!=null)e.Confidence=c;
   Dirty=true;Version++;return e;}
 }
 internal void Touched(){lock(gate){Dirty=true;Version++;}}
 internal int Remove(IEnumerable<IdEntry> entries){lock(gate){int n=0;foreach(var e in entries)if(map.Remove(e.Key))n++;if(n>0){Dirty=true;Version++;}return n;}}
 internal static readonly string[] CsvColumns=["system","kind","id","alias","tags","notes","confidence","first_seen","last_seen","count","frequencies","related"];
 internal void ExportCsv(string path,IEnumerable<IdEntry> entries)=>PlanCsv.Write(path,entries.Select(e=>new Dictionary<string,string>{{"system",e.System},{"kind",e.Kind},{"id",e.Id},{"alias",e.Alias},{"tags",e.Tags},{"notes",e.Notes},{"confidence",e.Confidence},{"first_seen",e.First?.ToString("O")??""},{"last_seen",e.Last?.ToString("O")??""},{"count",e.Count.ToString(CultureInfo.InvariantCulture)},{"frequencies",e.Frequencies},{"related",e.Related}}),CsvColumns);
 // CSV is a names-and-tags exchange format (not a history backup; use Backup / Restore for that).
 // Codex review Dec 12 #2: the whole file is checked before anything changes; blank fields never erase;
 // by default an existing non-blank alias/tags/notes/confidence is kept and the difference is reported.
 internal sealed record ImportConflict(string System,string Kind,string Id,string Field,string Existing,string Incoming);
 internal sealed record ImportResult(int Rows,int Added,int Filled,ImportConflict[] Conflicts);
 internal ImportResult ImportCsv(string path,bool replaceConflicts=false)
 {
  var records=ReadCsvRecords(File.ReadAllText(path));if(records.Count==0)return new(0,0,0,[]);
  var head=records[0].Select(h=>h.Trim().ToLowerInvariant()).ToArray();int Col(string n)=>Array.IndexOf(head,n);
  if(Col("system")<0||Col("id")<0)throw new IOException("CSV needs at least system and id columns; nothing was imported.");
  var rows=new List<(string System,string Kind,string Id,string Alias,string Tags,string Notes,string Confidence)>();
  for(int r=1;r<records.Count;r++){var c=records[r];if(c.All(v=>v.Trim().Length==0))continue;string V(string name){int i=Col(name);return i>=0&&i<c.Length?c[i].Trim():"";}
   string kind=V("kind").StartsWith("r",StringComparison.OrdinalIgnoreCase)?"Radio":"Talkgroup";var row=(V("system"),kind,V("id"),V("alias"),V("tags"),V("notes"),V("confidence"));
   if(row.Item1.Length is 0 or >200||row.Item3.Length is 0 or >40||row.Item4.Length>200||row.Item5.Length>300||row.Item6.Length>2000||row.Item7.Length>40)throw new IOException($"CSV record {r+1} is missing a system/id or has a field that is too long; nothing was imported.");
   rows.Add(row);}
  Load();int added=0,filled=0;var conflicts=new List<ImportConflict>();
  lock(gate){
   // Audit C4: check room for every new ID before changing anything, so an import is all-or-nothing.
   int fresh=rows.Select(x=>Key(x.System,x.Kind,x.Id)).Distinct().Count(k=>!map.ContainsKey(k));
   if(map.Count+fresh>MaxEntries)throw new IOException($"This import would add {fresh} new IDs, but the list has room for only {MaxEntries-map.Count} more (limit {MaxEntries}); nothing was imported.");
   foreach(var x in rows){string key=Key(x.System,x.Kind,x.Id);if(!map.TryGetValue(key,out var e)){e=new(){System=x.System,Kind=x.Kind,Id=x.Id};map[key]=e;added++;}
    bool any=false;
    void Merge(string field,string incoming,Func<string> get,Action<string> set){if(incoming.Length==0)return;string old=get();if(old.Length==0){set(incoming);any=true;return;}if(old==incoming)return;if(replaceConflicts){set(incoming);any=true;}else conflicts.Add(new(e.System,e.Kind,e.Id,field,old,incoming));}
    Merge("alias",x.Alias,()=>e.Alias,v=>e.Alias=v);Merge("tags",x.Tags,()=>e.Tags,v=>e.Tags=v);Merge("notes",x.Notes,()=>e.Notes,v=>e.Notes=v);Merge("confidence",x.Confidence,()=>e.Confidence,v=>e.Confidence=v);
    if(any)filled++;}
   Dirty=true;Version++;}
  return new(rows.Count,added,filled,conflicts.ToArray());
 }
 // RFC 4180-style records: quoted fields may contain commas, doubled quotes and line breaks.
 internal static List<string[]> ReadCsvRecords(string text)
 {
  var records=new List<string[]>();var cells=new List<string>();var cur=new System.Text.StringBuilder();bool quoted=false,any=false;
  for(int i=0;i<text.Length;i++){char ch=text[i];
   if(quoted){if(ch=='"'){if(i+1<text.Length&&text[i+1]=='"'){cur.Append('"');i++;}else quoted=false;}else cur.Append(ch);continue;}
   if(ch=='"'){quoted=true;any=true;}else if(ch==','){cells.Add(cur.ToString());cur.Clear();any=true;}
   else if(ch=='\r'||ch=='\n'){if(ch=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;cells.Add(cur.ToString());cur.Clear();if(any||cells.Count>1||cells[0].Length>0)records.Add(cells.ToArray());cells.Clear();any=false;}
   else{cur.Append(ch);any=true;}}
  if(quoted)throw new IOException("CSV ends inside a quoted field; nothing was imported.");
  if(any||cur.Length>0){cells.Add(cur.ToString());records.Add(cells.ToArray());}
  return records;
 }
 internal static string[] SplitCsv(string line)=>ReadCsvRecords(line).FirstOrDefault()??[""];
 // Full backup / restore of everything (history, counts, related IDs), as JSON.
 internal void Backup(string path){Load();lock(gate)File.WriteAllText(path,JsonSerializer.Serialize(map.Values.ToArray(),new JsonSerializerOptions{WriteIndented=true}));}
 internal int Restore(string path)
 {
  var entries=JsonSerializer.Deserialize<IdEntry[]>(File.ReadAllText(path))??throw new IOException("Empty backup");
  if(entries.Length>MaxEntries||entries.Any(e=>e==null||!Valid(e)))throw new IOException("Backup is not a valid M.R.S. IDs backup; nothing was changed.");
  Load();lock(gate){map.Clear();foreach(var e in entries)map[e.Key]=e;Error="";Dirty=true;Version++;}return entries.Length;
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
