using System.IO;
using System.Text.RegularExpressions;
namespace MRS;

public sealed partial class FrequencyLibrary
{
 // A user-built group folder (for example one Cap+ system gathered from several sightings) may hold
 // entries saved under different provisional site scopes. Discovery needs one scope, so the user is
 // offered a merge. Decoded identities that disagree are never merged.
 internal static (string Target,string? Problem) DmrMergeScope(IEnumerable<string> scopes)
 {
  var list=scopes.Where(s=>s.Length>0).ToList();if(list.Count==0)return("","No decoded DMR site scope is saved in this folder yet.");
  var parsed=list.Distinct().Select(s=>(Scope:s,Id:DmrScope(s))).ToArray();
  if(parsed.Any(p=>!p.Scope.StartsWith("DMR:")||p.Scope.Split(':').Length!=4))return("","Only DMR entries with a saved site scope can be merged.");
  string[] Known(Func<(string Variant,string Network,string Site),string> pick)=>parsed.Select(p=>pick(p.Id)).Where(v=>v.Length>0).Distinct().ToArray();
  if(Known(i=>i.Variant).Length>1)return("","This folder mixes different decoded DMR system types ("+string.Join(", ",Known(i=>i.Variant))+"); keep them separate.");
  if(Known(i=>i.Network).Length>1||Known(i=>i.Site).Length>1)return("","This folder holds different decoded networks or sites; keep them separate.");
  // Prefer the most complete identity, then the scope most entries already use.
  int Score(string s){var id=DmrScope(s);return (id.Network.Length>0?4:0)+(id.Site.Length>0?2:0)+(id.Variant.Length>0?1:0);}
  string target=list.GroupBy(s=>s).OrderByDescending(g=>Score(g.Key)).ThenByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal).First().Key;
  return(target,null);
 }
 internal bool MergeDmrScopes(IEnumerable<Guid> ids,string target)
 {
  var set=ids.ToHashSet();var updates=items.Where(i=>!i.IsFolder&&set.Contains(i.Id)&&i.SiteScope!=target).Select(i=>i with{SiteScope=target,Notes=(i.Notes+"\nSite scope merged for LCN discovery; previous scope "+(i.SiteScope.Length>0?i.SiteScope:"(none)")).Trim()}).ToArray();
  return updates.Length>0&&UpdateSurveyEntries(updates);
 }
}

public sealed partial class FrequencyPanel
{
 // merge: null asks the user; true merges without asking (remote control with merge=yes); false refuses.
 internal void DiscoverFolder(Guid id,bool? merge=null)
 {
  var store=RequireLibrary();FrequencyItem[] Entries()=>store.ExportDiscoveries([id]).Channels.Where(c=>!c.IsFolder&&c.Protocols.Contains("DMR",StringComparison.OrdinalIgnoreCase)).ToArray();
  var entries=Entries();if(entries.Length==0)throw new IOException("Choose a DMR site or group folder that holds saved DMR entries.");
  var scopes=entries.Select(e=>e.SiteScope).Distinct().ToArray();
  if(scopes.Length==1&&scopes[0].Length>0){SingleReceiverResearchRequested?.Invoke(scopes[0],entries);return;}
  var (target,problem)=FrequencyLibrary.DmrMergeScope(scopes);if(problem!=null)throw new IOException(problem);
  string list=string.Join("\n",entries.GroupBy(e=>e.SiteScope.Length>0?e.SiteScope:"(no scope)").Select(g=>$"  {g.Count()} × {g.Key}"));
  if(merge==false)throw new IOException($"This folder holds entries under {scopes.Length} site scopes; merge them into {target} first (remote: merge=yes).");
  var answer=merge==true?System.Windows.MessageBoxResult.Yes:System.Windows.MessageBox.Show(System.Windows.Window.GetWindow(this),$"This folder holds {entries.Length} DMR entries saved under more than one site scope:\n{list}\n\nMerge them into one scope so LCN discovery can treat them as one system?\n  {target}\n\nOnly the saved site scope changes (a note records the old one). Names, frequencies and tags stay. Undo restores it.","Merge into one DMR site",System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Question);
  if(answer!=System.Windows.MessageBoxResult.Yes)return;
  if(store.MergeDmrScopes(entries.Select(e=>e.Id),target))Rebuild();Notify("Site scopes merged for discovery; Undo restores them.");
  SingleReceiverResearchRequested?.Invoke(target,Entries());
 }
}
