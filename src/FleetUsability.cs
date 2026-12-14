using System.Windows;
namespace MRS;
// 0.56.0 Round 1.3 (Claude): trunk setup usability shared by the P25 and DMR following tabs.
// - Button errors survive the 250 ms status refresh as a 20 s notice (Start following used to look like it did nothing).
// - Pauses record a reason; the control status names each voice receiver that is paused, stopped, on replay or at minimum volume.
// - "Resume voice pool" on a control receiver also resumes the paused voice receivers in its group.
// - Manual P25 voice / digital voice toggles stay off on a dedicated Trunk voice receiver (turning them on used to stop the assignment).
public partial class MainWindow
{
 private string fleetPauseReason="",trunkNotice="",dmrTrunkNotice="";private DateTimeOffset trunkNoticeAt,dmrTrunkNoticeAt;
 private void PauseFleet(string reason){fleetPaused=true;fleetPauseReason=reason;}
 private void ResumeFleet(){fleetPaused=false;fleetPauseReason="";}
 private void SetTrunkNotice(string text,bool dmr){if(dmr){dmrTrunkNotice=text;dmrTrunkNoticeAt=DateTimeOffset.UtcNow;}else{trunkNotice=text;trunkNoticeAt=DateTimeOffset.UtcNow;}}
 private static string NoticePrefix(string text,DateTimeOffset at)=>text.Length>0&&DateTimeOffset.UtcNow-at<TimeSpan.FromSeconds(20)?text+" | ":"";
 private IEnumerable<MainWindow> GroupVoiceWindows()=>FleetWindows().Where(w=>w!=this&&w.fleetProfile.Role=="Trunk voice"&&fleetProfile.Group.Length>0&&w.fleetProfile.Group==fleetProfile.Group);
 internal string ResumeVoicePool()
 {
  ResumeFleet();if(fleetProfile.Role!="Trunk control")return "Voice pool eligibility resumed";
  var resumed=GroupVoiceWindows().Where(w=>w.fleetPaused).ToArray();foreach(var w in resumed)w.ResumeFleet();
  string text=resumed.Length==0?"Voice pool: no paused voice receivers in this group":$"Resumed {resumed.Length} voice receiver(s): "+string.Join(", ",resumed.Select(w=>w.fleetProfile.Name));Log("Trunk: "+text);return text;
 }
 // Appended to the control receiver's voice status line; empty when every voice receiver is ready and audible.
 internal string FleetVoiceNotes()
 {
  if(fleetProfile.Role!="Trunk control")return "";var notes=new List<string>();
  foreach(var w in GroupVoiceWindows().OrderBy(w=>w.fleetProfile.Priority).ThenBy(w=>w.workspaceSlot))
  {
   if(w.fleetPaused)notes.Add($"{w.fleetProfile.Name} paused ({(w.fleetPauseReason.Length>0?w.fleetPauseReason:"reason not recorded")})");
   else if(!w.rfMode)notes.Add($"{w.fleetProfile.Name} SDR not started");
   else if(w.receiver.IsReplay)notes.Add($"{w.fleetProfile.Name} on replay");
   if(w.VolumeSlider.Value<.02)notes.Add($"{w.fleetProfile.Name} volume at minimum");
  }
  return notes.Count==0?"":" | "+string.Join("; ",notes);
 }
 private string OwnVoiceVolumeNote()=>fleetProfile?.Role=="Trunk voice"&&VolumeSlider.Value<.02?"Volume at minimum: assigned calls will be silent | ":"";
 // Returns true when the toggle was refused and reset.
 private bool RefuseManualVoiceToggle(string kind)
 {
  if(fleetProfile?.Role!="Trunk voice")return false;
  string text=$"{kind} stays off on a Trunk voice receiver. Assigned calls still decode and play here automatically; change the role to Independent for manual decoding.";
  SetTrunkNotice(text,false);SetTrunkNotice(text,true);Log("Trunk: "+text);return true;
 }
}
