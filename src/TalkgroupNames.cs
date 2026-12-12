using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;
namespace MRS;

// Audit M4 (user decision Dec 12, 2026): the private IDs list is the one place for talkgroup and radio names.
// The P25 and Commercial Talkgroups tabs and the P25 activity table show IDs-list names, and edits there are
// written to the IDs list. Existing talkgroup labels are copied in once (only where the IDs list has no name yet).
public partial class MainWindow
{
 private int talkgroupNamesVersion=-1;private bool talkgroupNamesMigrated;
 internal static string? IdsSystemFor(TalkgroupRecord r)
 {
  if(r.Wacn is int w&&r.SystemId is int s)return $"P25 · {w:X5}-{s:X3}";
  var m=Regex.Match(r.System,@"^P25:([0-9A-Fa-f]{5})-([0-9A-Fa-f]{3})$");if(m.Success)return $"P25 · {m.Groups[1].Value.ToUpperInvariant()}-{m.Groups[2].Value.ToUpperInvariant()}";
  if(r.System.StartsWith("P25:",StringComparison.OrdinalIgnoreCase))return r.Nac is int nac?$"P25 · NAC {nac:X3}":null;
  return r.System.Length==0?null:r.System.Contains(':')?IdsBook.FromScope(r.System):r.System;
 }
 private void InitializeTalkgroupNames()
 {
  if(idsTab==null)return;
  P25Activity.AliasLookup=(id,kind,value)=>id==null?"":ids.Alias(IdsBook.P25System(id),kind,value);
  P25Activity.AliasEdited=(id,kind,value,text)=>{if(id!=null&&value.Length>0&&value!="—"){ids.Label(IdsBook.P25System(id),kind,value,text);ids.Save();}};
  void Edited(DataGridCellEditEndingEventArgs e){if(e.EditAction!=DataGridEditAction.Commit||e.Row.Item is not TalkgroupRecord r)return;Dispatcher.BeginInvoke(()=>{try{if(IdsSystemFor(r) is {} sys){ids.Label(sys,"Talkgroup",r.Talkgroup.ToString(CultureInfo.InvariantCulture),r.Label);ids.Save();}}catch(Exception ex){Log("Talkgroup name not saved to the IDs list: "+ex.Message);}});}
  talkgroupGrid.CellEditEnding+=(_,e)=>Edited(e);dmrTalkgroupGrid.CellEditEnding+=(_,e)=>Edited(e);
  SyncTalkgroupNames();
 }
 // Called from the regular UI refresh. Copies old labels in once, then shows IDs-list names in the Talkgroups tabs.
 private void SyncTalkgroupNames()
 {
  if(idsTab==null||talkgroupsReadOnly)return;
  if(!talkgroupNamesMigrated){talkgroupNamesMigrated=true;int copied=0;
   foreach(var r in talkgroupRows.ToArray())if(r.Label.Length>0&&IdsSystemFor(r) is {} sys&&ids.Alias(sys,"Talkgroup",r.Talkgroup.ToString(CultureInfo.InvariantCulture)).Length==0)try{ids.Label(sys,"Talkgroup",r.Talkgroup.ToString(CultureInfo.InvariantCulture),r.Label);copied++;}catch{}
   if(copied>0){ids.Save();Log($"Copied {copied} talkgroup label(s) into the IDs list (now the one place for names).");}}
  if(ids.Version==talkgroupNamesVersion||talkgroupGrid.IsKeyboardFocusWithin||dmrTalkgroupGrid.IsKeyboardFocusWithin)return;talkgroupNamesVersion=ids.Version;bool changed=false;
  foreach(var r in talkgroupRows)if(IdsSystemFor(r) is {} sys){string alias=ids.Alias(sys,"Talkgroup",r.Talkgroup.ToString(CultureInfo.InvariantCulture));if(alias.Length>0&&alias!=r.Label&&alias.Length<=200){r.Label=alias;changed=true;}}
  if(changed){talkgroupDirty=true;talkgroupGrid.Items.Refresh();dmrTalkgroupGrid.Items.Refresh();}
 }
}
