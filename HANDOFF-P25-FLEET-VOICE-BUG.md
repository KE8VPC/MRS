# HANDOFF — P25 fleet voice-receiver bug (for Codex)

Author: Claude, live-tested on installed build 0.55.8 against a real P25 system.
Date: 2026-12-14 (~03:10Z). Status: ROOT CAUSE CONFIRMED. No code changed yet — build on explicit go.
Repo: C:\Users\wapak\Documents\Codex\2026-09-12\pr\outputs\MRS  (branch feature/website-sync-0.50)
Full context also appended in PLAN-NEXT-ROUND.md (search "P25 FLEET VOICE BUG").

## Symptom (as the user hit it)
On a P25 trunked system, the control receiver follows grants and steers fine (TG/NAC/site/radio-ID all decode),
but the dedicated VOICE receiver never produces audio. "It seems that it is having issues on the assigned voice channel."

## Test system (ground truth)
- Site 22 P25, System/Net 348, NAC 0x345, control/rest 774.30625 MHz. **Phase I** (confirmed: owner's Unication pager decodes it).
- TG 7521 / 7524: primarily ENCRYPTED (owner confirmed). MRS correctly tags "Encrypted" and mutes — NOT a bug.
- TG 54757 = Allen County dispatch (CLEAR, brief transmissions). TG 51506 = OSP Post 6 (CLEAR, moderately active).
  Use 54757 / 51506 as clear test targets. Do NOT validate against 7521/7524.

## What is PROVEN GOOD (do not "fix" these)
1. P25 C4FM voice decoder works. Receiver A set to role "Independent" self-decoded an in-capture clear call:
   `decoded audio samples 181440`. The demodulator/decoder is fine.
2. Encryption detection works (7521 muted, matches reality).
3. Control following / grant steering / history / NAC / radio-ID all work.

## ROOT CAUSE (fleet hand-off only: control -> dedicated Trunk-voice receiver)
Reproduced live: voice receiver B (RTL, started, role "Trunk voice" -> control A) flips between
"Following P25 TG xxxx control A" and "manual"; control shows **"Voice receivers assigned: 0"**;
log thrashes `Assignment request -> Tuned -> Released/Call end` in <0.4 s loops; decoded audio = 0.

Code path (file: src/ReceiverFleet.cs):
- Target selection (TickFleet) requires an eligible idle voice window:
  `...Role=="Trunk voice" && Group match && fleetOwner==null && !fleetVoiceBusy && !fleetPaused && rfMode
   && receiver.SamplingMode==0 && receiver.CanTune(call.Hz) && receiver.AppliedBandwidth>=(P25?16000:12500)`
- `BeginFleetVoice(owner, call)`:
  `var channel=new ChannelSettings(call.Hz,"NFM",call.Protocol=="P25"?16000:12500);`
  guard `if(!receiver.CanTune(call.Hz)||channel.Width>receiver.AppliedBandwidth) throw ...coverage`;
  retune, then wait up to `250*20ms = 5 s` for `receiver.AppliedChannel.Frequency==call.Hz && channel.Fits(...)`;
  then `trunkRadio.StartExternal(call, owner.fleetProfile.Name)` and copy Hang/Maximum seconds.
- `TrunkRadio.StartExternal` (src/TrunkRadio.cs):
  `Start(new(source,source,call.Protocol,call.Hz,[])); ExternalVoice=true; Model.AssignExternal(call,source);`
- Release gate (src/ReceiverFleet.cs, the fleet tick that re-checks a leased voice receiver):
  `ended = !trunkRadio.Running || trunkRadio.Model.Active==null;
   if(!fleetVoiceBusy && ended) EndFleetVoice("Voice call ended", true);`

Two compounding failure modes:
1. **Short-call race:** brief dispatch calls (54757) end on the control BEFORE the voice receiver finishes its
   up-to-5 s retune, so the lease is torn down before any decode can happen.
2. **External worker decodes nothing:** on longer leases the receiver is on the right frequency but
   `trunkRadio.Model.Active` stays null / AudioFrames stays 0 — the StartExternal I/Q worker is not getting the
   retuned capture into the C4FM decoder the way the in-capture/Independent path does. Because `Model.Active==null`,
   the release gate fires "Voice call ended" immediately -> re-assign -> thrash -> steady-state "assigned: 0".

## FIX DIRECTIONS (proposed; confirm before building)
a. Make the external voice path actually decode. After StartExternal, ensure the voice receiver's I/Q worker feeds
   P25 C4FM at call.Hz and populates Model.Active/AudioFrames (the decoder is proven; the external feed/channel
   extraction is the gap). Compare the Independent in-capture feed vs the StartExternal feed and align them.
b. Add a short grace window (e.g. ~1-2 s, or until first decode attempt) before the release gate treats
   `Model.Active==null` as "Voice call ended", so a lease is not torn down the instant it is created and short
   calls are not dropped mid-retune.
c. Reduce retune latency / pre-stage the voice receiver (park it so it does not need the full 5 s), so brief
   dispatch calls are caught.
d. UI/telemetry: count "Voice receivers assigned: N" by STARTED+eligible receivers, and warn plainly when an
   assigned voice receiver's SDR is not started (today it silently reads 0 and thrashes the log). Surface per-voice
   retune/feed state.

## How to reproduce / verify a fix
1. Receivers manager: A = Trunk control (control 774.30625), B (RTL) = Trunk voice -> control A. Open B, Start/Apply its SDR.
2. Start following on A. Watch B: it should settle on a CLEAR grant (54757 or 51506) and show rising decoded audio
   samples, with the lease held for the duration of the call (no sub-second Released thrash) and "Voice receivers
   assigned: 1".
3. Regression: encrypted TGs (7521/7524) must still mute; control steering unaffected.

## Notes / env for the builder
- .NET 10 (net10.0-windows), WPF. Installed test build: C:\Users\wapak\OneDrive\Desktop\mrs\MRS.exe (0.55.8).
- Remote API http://127.0.0.1:8765, header X-MRS-Token from %LOCALAPPDATA%\MRS\remote-control.json.
- Fleet roles persisted in %LOCALAPPDATA%\MRS\receiver-workspaces.json.
- Keep main nav tabs fixed; short version names (0.55.x); build notes go in the Build Notes subfolder; wait for an
  explicit build instruction before coding.

=== 0.55.9 LIVE FIELD TEST (Dec 14 ~04:17Z) + owner dwell proposal ===
RESULT: 0.55.9 fleet voice now DECODES. Live on Site 22 P25 (control 774.30625, A=HackRF Trunk control, B=RTL Trunk voice):
  - New "ready: N" counter works ("Voice receivers assigned: 1 | ready: 1"); B is recognized, assigned, tunes to grants.
  - Caught "Decoded audio · Receiver B · TG 7525 · 770.03125" (detail "Matching decoded voice") on a ~4 s call — an event 0.55.8 NEVER produced. The late-entry (LDU2) fix is confirmed working on a sustained clear call.
  - Short calls (TG 5505/5521, sub-100 ms as B sees them) still cycle Assignment->Tuned->Call end(P25 terminator)->Released with 0 audio: B joins at/after the terminator, nothing to decode. Not confirmed whether 55xx are encrypted; owner confirmed clear TGs are 54757 (Allen Co dispatch) and 51506 (OSP Post 6).

UX GOTCHA found during setup (log for fix): "Start following" silently does nothing when the control freq is far outside the receiver's current capture AND "Allow hardware retunes outside capture" is unchecked. No error, status stays "Stopped". Had to tune A onto the control first (or check that box). Fix: when Start following can't retune to the control, surface a clear message (reuse note-1 shared-status path) instead of silently staying stopped.

OWNER PROPOSAL (Dec 13, 23:17 ET) — voice-receiver dwell based on its own RF:
  Problem: call end is currently CONTROL-driven only (P25 terminator on control, Hang s=3 grant-lapse, Max s=60). B never decides end from its own signal, so it releases when the control evidence lapses a beat early -> thrash on short/edge calls.
  Proposal: add a dwell that holds B on the voice channel until ITS OWN received signal drops below squelch. End the call on (B's own decoded P25 terminator) OR (RSS below squelch held for a short hang window) OR (Max s) -- rather than purely on control grant lapse.
  Caveats to implement: P25 C4FM has inter-message gaps -> require RSS-below-squelch to persist for a mini-hang (don't instant-drop); gate dwell on "RSS above squelch AND/OR still decoding valid C4FM sync" so it doesn't hold on co-channel/adjacent noise; on channel reuse (control grants same freq to a new TG/call) B must re-evaluate rather than blindly dwell; keep Max s cap. A terminator B decodes on its own capture is the cleanest end signal.

=== 0.55.9 FIELD TEST PART 2 (Dec 14 04:30Z) — remaining defect: false/stale P25 terminator on voice receiver ===
Owner: TG 5505 = LACP (Lima hospital transport EMS) is CLEAR; 54757 Allen Co dispatch CLEAR; 51506 OSP Post 6 CLEAR. So 5505 misses are real misses, not encryption.
Evidence (receiver log, TG 54757, 770.43125, clear):
  - Control A followed the call 04:30:17 -> 04:30:25 (ended by Hang/maximum timer) = call really on air ~8 s.
  - Inside that window voice receiver B was assigned ~10 times. Each: "Tuned ... capture in 1 ms" (already on 770.43125, SetChannel path, no hardware retune) -> "Call end: P25 terminator" ~0.1 s later -> "Released; Voice call ended; lease 0.1 s" -> immediately re-assigned. 0 decoded audio.
  - The one assignment that needed a real retune (54757 on 853.225, tuned in 247 ms) held 11.3 s with NO false terminator (released only because owner switched B's own P25 voice on).
Diagnosis: B's external TrunkRadio is ending the call on a terminator that is almost certainly STALE — buffered I/Q from the previous transmission on the same channel (no retune -> no RetuneBoundary flush of old samples, or the voice decoder keeps the previous TDU state), or a TDU not belonging to the current grant. Control still lists the call as available, so it re-dispatches -> 0.1 s loop.
Fix directions:
  1. On StartExternal, discard I/Q received before the assignment timestamp and reset P25 voice/TDU state even when no hardware retune happens (SetChannel path).
  2. Ignore a terminator until B has seen at least one valid voice frame (LDU/HDU) for the assigned call, or until a short minimum dwell has elapsed.
  3. Do not immediately re-dispatch the same CallKey to the same receiver after a terminator release unless the control shows a NEW grant (newer Seen/First) — prevents the loop.
  4. Owner's RSSI/squelch dwell (above) complements this.
Operator note: a Trunk voice receiver must NOT also have its own P25 voice mode enabled; doing so changes the receiver under the fleet ("Voice receiver stopped or changed") and drops it from "ready". Consider disabling/locking those controls while a window is in Trunk voice role, or showing a warning.

UX (Dec 14 04:48Z): "Voice pool paused" is per voice-receiver window (fleetPaused on B). Owner clicked Resume voice pool on the CONTROL window (A); it did not clear B's pause, so A kept showing "ready: 0" with no explanation. Fix: Resume on the control should resume all paused voice receivers in its group, and the control's status should say which voice receiver is paused and why (e.g. "Receiver B paused: voice receiver stopped or changed"). Also: a Trunk voice receiver's Vol slider was at minimum, so fleet audio would be silent — consider warning when an assigned voice receiver's volume/output is muted.

=== REPLAY FIXTURE CAPTURED + REVISED ROOT CAUSE (Dec 14 04:52-04:54Z) ===
I/Q file (PRIVATE, local only — do NOT commit or package):
  C:\Users\wapak\OneDrive\Desktop\mrs\iq\MRS-IQ-B-20261213-235215-p25-fleet-stale-terminator.mrsiq
  Receiver B (RTL, 960 kS/s), 120 s, 04:52:15 -> 04:54:15Z, 213,414,714 bytes. .mrsiq v3 frames carry per-frame tuned frequency, so B's retunes are in the file.
Key timestamps inside the file (from B's receiver log):
  04:53:32 TG 7528 770.43125 tuned in 365 ms -> 04:53:35 "P25 terminator" (lease 3.3 s) -> re-assigned (8 ms, 1 ms, 1 ms) -> each ends on "P25 terminator" in 0.2-0.4 s.
  04:53:40 TG 7528 853.225 tuned 429 ms -> 04:53:46 terminator (lease 7.0 s) -> re-assign 11 ms -> terminator 0.3 s -> re-assign 1 ms -> held to Hang 04:53:51.
  04:53:52 TG 7528 769.70625 tuned 362 ms -> 04:53:54 terminator (2.3 s) -> 4x re-assign 1 ms, each terminator 0.1-0.4 s.
  04:53:57 TG 5521 770.03125 tuned 503 ms -> 04:54:00 terminator (3.4 s) -> loop; 04:54:09 re-assign 1 ms -> **04:54:11 "Decoded audio: Matching decoded voice delivered to listening output"** (TG 5521 is clear and decodes) -> 04:54:13 terminator (3.6 s) -> loop.
REVISED DIAGNOSIS (supersedes "stale buffered terminator" guess):
  The terminators are very likely REAL TDUs marking the end of one push-to-talk, not the end of the conversation. The control still holds the grant through hang time, so it re-dispatches; B (already on channel, 1 ms) then catches the REPEATED TDUs a radio sends after unkey and ends again in 0.1-0.4 s, looping until the next PTT starts (then it decodes, e.g. 04:54:11). Effect: B misses the start of most follow-on transmissions and every first-PTT is cut at its first TDU.
FIX DIRECTION (replaces items 1-3 above as primary):
  - On a fleet voice receiver, a TDU ends the TRANSMISSION, not the LEASE. Keep the lease (stay tuned, keep decoder armed) while the control still lists the grant / within control hang time; end only on control grant drop, Hang/Max, or (owner proposal) B's own RSS below squelch for a hang window.
  - Do not tear down and re-create the lease on each TDU (removes the Assignment->Tuned->Call end->Released churn).
  - Optionally ignore TDUs for a short guard after (re)arming.
  Verify by replaying this file: expected result = one continuous lease per conversation, decoded audio on every clear PTT (5505 LACP, 54757, 51506, 5521, 7525 are clear; 7521/7524 encrypted must stay muted).

=== DMR FLEET CROSS-CHECK on 0.55.9 (Dec 14 04:58Z) — same PTT-vs-conversation issue applies ===
Setup: A (HackRF, Trunk control) following "CC 6 Cap+ (test)" (carriers 451.9875 / 452.3, both inside A's capture); B (RTL, Trunk voice). DMR fleet code (src/CommercialFleet.cs) did NOT receive the 0.55.9 P25 changes: no RefreshExternal grant refresh, no "ready: N" counter, no tune-ms logging; release gate still ended = !dmrTrunkRadio.Running || dmrTrunkRadio.Model.Active==null.
Result (B log 04:58:30-04:58:53Z, TG 3 slot 2 CC 6, two radios 9121 and 4040 talking back and forth):
  - DMR voice WORKS through the fleet: 5 "Decoded audio ... Matching decoded voice delivered to listening output" events in ~23 s (04:58:34, :37, :39, :42, :49).
  - SAME churn as P25: every PTT ends on "DMR terminator for selected TG/slot/color code" -> Released ("Voice call ended") -> control immediately re-assigns -> B catches the repeated terminators -> Call end in 0.1-0.6 s -> loop until the next PTT, which then decodes. ~10 log events per unkey; B is torn down/re-armed between every PTT, risking clipped first syllables.
  - End of conversation: "Receiver control: DMR trunk following -> manual" at 04:58:53.
Conclusion: the fix should be SHARED between P25 and DMR fleets — a per-PTT terminator (P25 TDU / DMR terminator-with-LC) ends the TRANSMISSION, not the LEASE. Keep the voice receiver leased and armed through control hang time (owner's dwell / RSS-squelch idea), end on control grant drop, Hang/Max, or voice receiver RSS below squelch for a hang window. Also port RefreshExternal, "ready: N" and tune-ms logging to CommercialFleet.cs.
Note: on CC6 the call carrier equals the monitored rest carrier and all carriers fit in A's capture, so CC6 does not need a fleet; the fleet matters for systems wider than A's ~9 MHz capture (e.g. CC7: 452.3125-463.6, which still needs a rest-rotation-aware design).
Data bug: trunk-following-dmr.json has an unnamed "Connect Plus" profile (ControlHz 451.6) carrying Labels {"5505":"lacp"} — a P25 TG label saved onto a DMR profile. Check that TG labels are stored per system/protocol.

Owner observation (Dec 14 00:01 ET): DMR audio on B was audible but BROKEN/choppy. Cause not confirmed. Candidates: (1) weak signal on B (RTL gain 30 dB, channel around -56 dB rel earlier); (2) per-PTT lease teardown clipping starts of transmissions; (3) TrunkRadio DMR audio queue cap (audio.Count<32 drops frames) under load. Suggested A/B test: CC6 fits in A's capture, so set A to Independent and decode the same conversation on the HackRF — clean on A + broken on B points to B/RTL or queue; broken on both points to signal.
