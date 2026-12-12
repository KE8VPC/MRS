namespace MRS;

// Audit H2, phase 1 (Dec 12, 2026): one definition of what is controlling this window's receiver, used by every
// feature instead of its own hand-written list. Phase 2 (planned) turns this into a service with handover
// notifications and an on-screen owner indicator, building on ReceiverOwnership (which arbitrates SDR devices).
public partial class MainWindow
{
 // Work that owns the receiver and must be stopped deliberately before something else may tune it.
 internal string? ExclusiveTask()=>
  lcnSurvey.Running||surveyTuneBusy?"LCN discovery":
  surveyCampOwner!=null?"camping for "+surveyCampOwner.fleetProfile.Name:
  trunkRadio.Running?"P25 trunk following":
  dmrTrunkRadio.Running?"DMR trunk following":
  fleetOwner!=null||fleetVoiceBusy?"a P25 voice-pool call":
  dmrFleetOwner!=null||dmrFleetVoiceBusy?"a DMR voice-pool call":
  fleetLeases.Count>0||dmrFleetLeases.Count>0?"voice-pool control":
  weakTransmitWindow!=null||txIndicatorActive||weakTxHandoff?"digital transmit":
  null;
 // Work that steps the receiver around on its own but gives way when something else takes over.
 internal string? BackgroundTask()=>remoteSweep.Running?"remote sweep":activity.Running?"scanner":FolderRunning?"folder scan":null;
 internal string ReceiverController=>ExclusiveTask()??BackgroundTask()??(rfMode?"manual":"stopped");

 // Audit H2 phase 2: show the owner on screen and log every change of owner, so a takeover or a preempted
 // background task is visible instead of silent. Start rules are unchanged (each start path already refuses or
 // stops conflicting work); moving voice-pool eligibility onto these helpers is left for a later, tested batch.
 private string lastController="";
 private void TickReceiverController()
 {
  string now=ReceiverController;if(now==lastController)return;
  if(lastController.Length>0)Log($"Receiver control: {lastController} → {now}");lastController=now;
  ControllerLabel.Text="Receiver: "+now;
 }
}
