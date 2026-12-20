# CONSOLIDATED BUILD PLAN (Claude, Dec 14 2026 ~14:10Z) — read this first

Claude and Codex: this section replaces the scattered notes below as the build list. Everything under "Detailed notes (history)" is reference only. Base: 0.55.9 (b9f3d16). Nothing below is implemented. Building waits for the owner's explicit go (owner said Dec 14 09:04 ET: consolidate, then plan on building Round 1 next). Rules unchanged: claim in ACTIVE-BASE "In progress", one item per commit, CRLF, no push/publish, keep private I/Q/MP3/GPX/library data out of commits and packages, main nav tabs never move, short version names (next = 0.56.0 or 0.55.10 — owner to pick), build notes in "Build Notes".

## Already done in 0.55.9 — do NOT redo
P25 late-entry LDU2 authorization + external lease grant refresh + atomic StartExternal + "ready: N" (P25 only) + tune-ms logging (P25 only); Gridstream 271/272/273 in the meter profile; MeshCore USA / LongFast slot 20 / MediumFast slot 45 presets; third-row Bandplans tab; sensor raw/diagnostic dark theme + larger table; Receiver panel R1/R3/R4/R5/R7 + audio-sql caption; Display focused-wheel numbers, auto spectrum/waterfall row, tab-only tooltip, bandplan list moved. (Verify R2 "reconnect checkbox compact" and D1 "Reference · prefix" against UPDATE-0.55.9.md; if not done they join Round 2.)

## ROUND 1 — field-test fixes (trunk voice + railroad). Proposed order = commit order.
**DONE in 0.56.0 (Claude, Dec 14):** items 1.1-1.6 implemented and packaged; owner live test pending. Commits, design points and open follow-ups: HANDOFF-0.56.0-ROUND1.md. Left from 1.5: failed EOT frames are counted, not listed under Show unvalidated (mostly noise).

### 1.1 Trunk voice: a per-PTT terminator ends the TRANSMISSION, not the LEASE (P25 + DMR)  [highest value]
Evidence: HANDOFF-P25-FLEET-VOICE-BUG.md (sections "REPLAY FIXTURE" and "DMR FLEET CROSS-CHECK"). On 0.55.9 the voice receiver decodes (P25 TG 7525/5521, DMR CC6 TG 3 x5), but every unkey sends repeated TDUs / DMR terminators; the voice receiver ends the call on the first one, the control (grant still active through hang) re-dispatches, the receiver catches the repeated terminators and drops again in 0.1-0.4 s, looping until the next PTT. Clear calls are missed or clipped (P25 5505 LACP, 54757, 51506 are clear; 7521/7524 encrypted must stay muted).
Code: TrunkRadio.cs:42 `if(VoiceStatus=="Call ended")Model.End(now,"P25 terminator")`; DMR terminator path set up at TrunkRadio.cs:39 ("DMR terminator for selected TG/slot/color code"); fleet release gates ReceiverFleet.cs TickFleet (`ended = !trunkRadio.Running || Model.Active==null`) and CommercialFleet.cs (~L28, same gate).
Change (ExternalVoice / Trunk voice role only; single-receiver following keeps today's behaviour unless the owner asks):
- Terminator -> log "Transmission end", reset the per-transmission decoder state (fresh P25Voice / DMR voice gate for the next PTT) but keep Model.Active and the lease.
- Lease ends on: control no longer lists the grant for longer than Hang s (Seen fed by RefreshExternal), or Max s, or (owner's dwell proposal) the voice receiver's own RF gate below squelch for a short hang window. Guard against holding on co-channel noise: RF-level hold only counts while a valid sync/voice frame was seen in the last N seconds.
- After a lease ends, do not re-dispatch the same CallKey to the same receiver unless the control shows a newer grant (newer First/Seen).
Acceptance: (a) offline replay of B's capture C:\Users\wapak\OneDrive\Desktop\mrs\iq\MRS-IQ-B-20261213-235215-p25-fleet-stale-terminator.mrsiq (PRIVATE, local only) -> one continuous lease per conversation, no sub-second Assignment/Tuned/Released churn, decoded audio on each clear PTT; (b) unit tests with synthetic PTT/TDU/PTT sequences for P25 and DMR; (c) live on Site 22 (control 774.30625) with 54757/5505/51506 and on CC6 Cap+ (451.9875) TG 3; encrypted 7521/7524 still muted.

### 1.2 DMR fleet parity with the 0.55.9 P25 fixes
Port to CommercialFleet.cs / DMR path: RefreshExternal grant refresh (hang fed by control evidence), "Voice receivers assigned: N | ready: N" counter, tune time in ms on "Tuned" rows.

### 1.3 Trunk setup usability (P25 + DMR)
- Start following silently stays "Stopped" when the control frequency is outside the current capture and "Allow hardware retunes outside capture" is off. Retune to the control on start, or show the reason in the shared status (note-1 path). Never fail silently.
- "Voice pool paused" is per voice receiver. Resume voice pool on the CONTROL window must resume all paused voice receivers in its group, and the control status must name which receiver is paused and why ("Receiver B paused: voice receiver stopped or changed").
- A window in Trunk voice role: disable (or warn on) its own P25 voice / DMR digital voice toggles — enabling them knocks it out of the pool.
- Warn when an assigned voice receiver's volume is at minimum or its audio output is muted.

### 1.4 HOT decoder (new frame definition)
Evidence and layout: RESEARCH-HOT-2026-12-13.md, "OVERNIGHT RESULTS" + "CORRECTION". HOT = 452.9375 MHz, EOT = 457.9375 MHz. Same 1200-baud FFSK physical layer and tone decision as EOT.
- Frame: ~450-bit 0101 preamble, 24-bit sync 100011110001000100101001, 64-bit message sent 3x; majority-vote the 3 copies.
- Fields: bits 0-4 header (11000 in all seen), bits 5-21 ADDRESSED EOT UNIT ID (17 bits, LSB first; confirmed on 3 trains), bits 22-30 command (101010101 usually; 101010100 seen once), bits 31-63 unknown (probably a check; not EOT BCH(63,45)).
- Validation until the check is solved: >=2 of 3 copies agree on >=60/64 bits; label "unverified check".
- Display: "HOT -> EOT unit N", raw header/command bits. Group rail activity by EOT unit (= train). A HOT whose unit never answers while another HOT in the same pass is answered = "HOT addressing absent EOT N", not a separate train (owner: one train can have 2-3 HOT-equipped locomotives and one EOT).
- Tests: embed the six message bit strings from the research file as fixtures (bit-level; no private I/Q in the repo).

### 1.5 EOT improvements
- BCH(63,45) error correction (syndrome decoding, expect up to ~2 bits); mark "corrected (n bits)"; uncorrectable only under Show unvalidated. Fixtures: the failed-frame raw hex values in RESEARCH-HOT (units 64197, 4642, 54564 — known true frames from neighbouring repeats), including two real tail-end reports MRS drops today.
- Verify the battery field: decoded 0% on all three units (RailFrame.Summary uses Field(31,7)); check against PyEOT/traintap field tables (ideas only, no code copy) and SoftEOT's Main Batt as a small status value.
- Full field set (ID, PSI, motion, marker, main batt, marker batt, cmd, chain, msg type, discr hex, valve, conf).
- "Movements" train log (one row per EOT unit per pass: ID, min/max PSI, motion, frames, duration, first/last heard; paired HOT units), counters (EOT/HOT/DPU frames, valid/invalid/corrected), tighter channel filter so 457.925 / 457.950 neighbours don't leak into 457.9375.

### 1.6 Small data bug
trunk-following-dmr.json: an unnamed Connect Plus profile (ControlHz 451.6) carries Labels {"5505":"lacp"} — a P25 TG label saved onto a DMR profile. Store TG labels per system/protocol; repair on load.

Round 1 acceptance: full self-test + trunk-audio/fleet/DMR-follow/UI smokes; replay checks above; then an owner live test (Claude can drive it remotely) before calling field defects fixed.

## ROUND 2: DONE in 0.57.0 (Claude, Dec 14), together with the 0.56.0 field-test fixes. Details: HANDOFF-0.57.0.md. Next: owner live test, then the modular architecture plan idea.
## ROUND 2 — approved Dec 13, still pending
2.1 Channel-grid snapping + one-time migration of the library AND lcn-discovery files together, with backup (details below, "Channel-grid frequency snapping").
2.2 CTCSS/DCS memory: last tone/code held until cleared or changed; per-frequency history (first/last heard, count); session log; remote /status.
2.3 0.55.8 leftovers: DMR talkgroup site merge (#33), IDs columns (#50), FT8 top strip (#59), TG labels (#44), Fox Hunt map initial view, trunk explanation paragraphs into Help.
2.4 WEFAX scheduled "tune + record next chart" (see WEFAX section below).
2.5 Sensors/meters UI: per-burst frequency in the burst inspector (currently always the tuned frequency); "FSK-like burst (not on/off keyed)" note; "bursts seen, no supported meter protocol" hint after N bursts with 0 decodes; require >=9.6 MS/s for meters on HackRF.
2.6 Capture offset for RTL-SDR (HackRF-only today; engine already supports it) — see section at the end.
2.7 Any Receiver/Display items not completed in 0.55.9 (R2, D1 — verify).

## LATER (not scheduled; owner pulls forward)
Update bundled rtl_433 (25.12 bundled; verify decoder IDs after update); alert sounds for watched radio ID / TG / decoder events; left-panel "Receivers" helper-card tab; Trunk following tab redesign; DMR Cap+ fleet design for systems wider than one capture (CC7: rest rotates across 452.3125-463.6); per-carrier cell coverage mapping (downlink only, no identities); editions from one codebase; RF Atlas rename (NAME-DECISION-RF-ATLAS.md).

Interference tools (owner idea Dec 14, NOTE ONLY - not scheduled):
- Software notch: right-click a signal on the spectrum -> notch it out of the I/Q before channelization (40-60 dB on a narrow carrier). Helps only when the strong signal leaks through DSP, not when the SDR input is overloaded/clipping (that needs gain reduction or a hardware filter/attenuator).
- Transient (impulse) blanker for DMR/P25/NXDN channels: detect short broadband key-up/key-down splatter from a strong nearby transmitter and blank those milliseconds so FEC sees a gap instead of garbage. Field example Dec 14: Lima Cab ~461.225 key-up/down bursts (~+/-15 kHz, local to that transmitter, not receiver overload) reaching the DMR CC 3 channel at 461.250.

Modular architecture (owner idea Dec 14, PLAN IDEA - schedule AFTER Round 2 bug fixes; not now):
- Master program keeps receivers, I/Q capture/replay, spectrum/waterfall, audio, recording, main tabs, remote control, settings. Features become module DLLs in a Modules folder behind one stable versioned contract (samples/frequency in; decoded rows, status line and tab UI out).
- Benefits: module-only build + module tests in seconds to ~1 min; module-only updates; agents (Claude/Codex/others) work in separate module folders with far fewer collisions. Same mechanism gives "editions" (master + chosen modules).
- Costs/rules: contract and host changes stay single-owner and coordinated; version check refuses mismatched modules; load modules only from the app folder; sign modules once code signing (note 16) exists; full-app checks still run before every release.
- Order: design contract -> Railroad as first module (decoder already standalone; still changing) -> other decoders -> P25/DMR trunking last (tied into the receiver fleet). Convert one module at a time while other work stays elsewhere.
- Can start now without code: agents working at the same time each use their own git branch or worktree; one coordinated merge + full checks.
- Why not now: open bugs are small and local; a refactor while fixing them adds risk and blocks parallel work during conversion.

## Field data still wanted (no code needed)
Utility meters: hopping bursts on 910.7/911.0/911.3/911.9/912.0/912.5 MHz are too weak at the current antenna (0 decodes from MRS and from bundled rtl_433 with all meter decoders; 40 dB RTL gain only raised noise). Needs a 900 MHz-appropriate antenna before protocol ID. More daytime HOT/EOT clips would help solve the HOT check bits and the EOT battery field.

---
# Detailed notes (history / reference)

# Next build round: queued work

Started December 13, 2026 (Claude). Planning only; nothing here is implemented. Code and packaging wait for the owner's explicit build instruction.

## Approved for the next round

### Channel-grid frequency snapping (approved Dec 13)

Problem: discovery and automatic site-channel saving store the measured carrier (HackRF frequency error plus transmitter offset), sometimes also rounded by the 500 Hz / 1 kHz click snap. On Dec 13, 20 library entries in 400-520 MHz were off the channel grid by 246-1,500 Hz. Examples: Net 2 LCN 951 saved 463.900292 (real 463.900); Net 5 LCN 6 451.088 (451.0875); LCN 20 451.263 (451.2625); CC 10 rest 452.751 (452.750); CC 1 rests 461.049/461.151/461.376 (461.050/461.150/461.375); LTR homes about 1 kHz off. Effects: duplicates not recognized as the same channel, website/API mismatches, noisier channel-plan math.

Plan:
1. When saving a channel, snap to the band's real raster if the reading is within about 1.5 kHz of a raster point: 6.25 kHz in 450-470 and 470-512 MHz, 2.5 kHz in 150-174 MHz, and the correct raster for other land-mobile bands (verify 220, 700, 800, 900 MHz plans during implementation).
2. Fallback (owner's rule): when the band raster is unknown or the reading is not close to a raster point, round to the nearest 500 Hz (100 Hz digit 0 or 5) and flag the entry for review instead of forcing it.
3. Keep the measured value in LastObservedFrequencyHz and show the measured offset. A consistent offset indicates the HackRF PPM correction to set.
4. One-time migration, after a library backup: correct existing entries and the LCN discovery files (`%LOCALAPPDATA%\MRS\lcn-discovery\*.json` reference exact Hz in Frequencies, Evidence, Roles and Required) together, so passed evidence stays linked. Tests for snapping, the fallback, and migration of a library plus a discovery file.

Note: 452.738 ("DMR · CC 0 · 452.7380") is about 452.7375, the 12.5 kHz Tier III plan prediction for Network 2 LCN 58.

## Waiting on the owner

- Receiver and Display tab rework: owner is still reviewing 0.55.8 and will send notes. No changes until the notes are complete.
- CTCSS/DCS history and persistence (per frequency: tone/code, first/last heard, count; last value shown until cleared; session log; remote /status). Offered Dec 13; not yet approved.

## Deferred from 0.55.8 (see UPDATE-0.55.8.md)

Start/Stop enable state and wording (#27/#39/#40), DMR talkgroup site merge (#33) and ID columns (#50), FT8 top strip (#59), moving trunk paragraphs to Help, TG/label labels (#44), Fox Hunt map initial view.

## Later round

- Rename to RF Atlas: see NAME-DECISION-RF-ATLAS.md. After the fix work.

## Not planned

- LCN "auto map" (unattended discovery that advances through networks): owner's idea, shelved Dec 13; may return later.

## Library data change made Dec 13 (outside a build)

At the owner's request, three predicted candidates were added to the frequency library (backup `frequencies.json.before-predicted-lcn-20261213-142330.bak`): Net 2 Site 1 452.7375 (LCN 58) and 464.225 (LCN 977); Net 5 Site 1 461.900 (LCN 871). Each is named "Predicted LCN n", role Candidate, evidence "Provisional identity; predicted, not observed". Basis: a 12.5 kHz Tier III channel plan that fits Net 5 LCNs 6, 20, 55, 73 and anchors Net 2 on LCN 951 = 463.900.


## Scope decisions (owner, Dec 13 14:46)

Next build includes: channel-grid snapping (above); CTCSS/DCS persistence (last tone/code held until cleared or changed, per-frequency history with first/last heard and count, session log, remote status); from 0.55.8 leftovers: DMR talkgroup site merge (#33) and IDs columns (#50), FT8 top strip (#59), TG labels (#44), Fox Hunt map initial view, trunk paragraphs to Help. Not in it: Start/Stop wording (#27/#39/#40), RF Atlas rename (later build), auto map. Owner may revise after seeing results.

Receiver tab (approved):
- R1 Remove the panel's duplicate Start/Apply and Stop (header has Start/Stop); move Save beside the device picker.
- R2 "Reconnect same receiver on loss" as a compact checkbox on the device row; explanation in a tooltip.
- R3 Move live diagnostics lines (Input RMS / rail samples, Hardware span) into a tooltip on the LNA/VGA row.
- R4 Rate dropdown shows only the rate ("2.4 MS/s"); detail in a tooltip (currently truncated).
- R5 Move Audio AGC to the Audio tab.
- R6 Keep one "Recalibrate noise floor" (Receiver tab, with RF squelch); Scan tab's button points to it. Label the header Sql slider as audio squelch.
- R7 Collapse offset/gain, PPM and decoder checks by default.

Display tab (approved):
- D1 Drop the repeated "Reference ·" prefix under the Reference group heading.
- D2 Bandplan list: no inner scrollbar (wheel gets stuck); full list inside a "Plans" section collapsed by default.
- D3 Number boxes (Gain, History, Refresh, Averaging) react to the wheel only when focused, like the sliders.
- D4 The "Display only…" tooltip only on the tab header, not the whole panel.
- D5 Bandplan folder path inside "Files and tools"; keep the "34 plans · 1,742 entries" line.
- D6 "Auto spectrum" and "Auto waterfall" on one row.

Field note: LCN discovery for Net 2 Site 1 lists 452.7375 and 461.8625 as out of capture (2.4 MS/s around 463.94 MHz); they are only checked by a probe retune after a grant, which can miss short calls. A second receiver as the discovery camping receiver may cover them.


## Later: multi-receiver screen management (needs brainstorm first, Dec 13)

Trigger: setting up a camping receiver (Receiver B, RTL-SDR) for Net 5 discovery left four windows stacked on the laptop screen (Receiver A, its Spectrum window, a full-size Receiver B window, the Receivers manager). Owner: screen space matters on one screen, and even two screens are hard to organize. Starting ideas, not decisions: a compact strip for helper receivers (camping/voice) inside the main window; all receivers in one window with a selector; saved layouts per screen setup; dialogs closing when done. Brainstorm with the owner before any design.

Brainstorm round 1 (owner answers, Dec 13 ~15:00):
- Screens: primarily laptop only; laptop + TV (spectrum on TV) when researching/developing. Design for one laptop screen first.
- Receiver count: variable per user, not fixed. Owner has a HackRF, 4 USB dongles, and several UHF/VHF radios (data-interface radios).
- Helper receivers (slaved voice follower / voice-only trunk follower): basics only — tuned frequency/status, tuner settings and reception controls. No modes, protocols, frequency manager etc.
- Most wanted on screen together: spectrum/waterfall, decoded messages/call log, receiver controls. (Discovery/trunk status not selected.)
Working concept (Claude, for discussion): independent receivers keep a full view; helper roles collapse to compact cards (frequency, role/state, signal level, gain/PPM, volume/mute/squelch) in a dock in the main window that scales to N receivers, with "expand" for the full view on demand; one spectrum area that can switch receivers or pop out to the TV; saved Laptop and Laptop + TV layouts.

Brainstorm round 2 (owner answers, Dec 13 ~15:10):
- Helper cards: the left panel is already full, so only as a new left-panel tab (e.g. "Receivers"). A right column would cramp the screen; a floating mini window would get in the way. A bottom strip is possible but the owner wants to see a demo first. Constraint: main nav tabs must stay fixed, so a new tab needs a spot that does not move existing tabs.
- Independent receivers: chosen per receiver in the receiver setup screen (tab in the main window vs separate window). Use case: a stand-alone analog monitor, e.g. NOAA weather, fire/EMS paging, a local GMRS or amateur net.
- Decoded messages / call log: combined across receivers by default, with a filter per receiver.
- Data-interface UHF/VHF radios: shown as the same cards as SDRs.
Next: demo/mockup of the left "Receivers" tab vs a bottom strip before deciding.

Mockup decision (owner, Dec 13 15:13): Option 1 — helper receiver cards in a new left-panel "Receivers" tab (third row of the tab grid; existing six tabs do not move), because it doesn't take vertical space from the spectrum/call log. Bottom strip rejected. Mockup: https://claude.ai/artifact/1kmi9mPett2BsTP15eSTGh. Card contents per mockup: name/device, role badge, frequency, current state, signal bar, gain, volume, squelch, mute, open-full-view button. Combined call log with per-receiver filter chips. Still a later build; not scheduled.
Owner (15:14): the two spare slots in the third tab row stay reserved for future tabs (splitting off an existing tab, or new options) without moving existing tabs.
Owner (15:15): move Bandplans out of the Display tab into its own left-panel tab in the third row (one of the spare slots). Timing to be confirmed (next build alongside the Display rework, or with the Receivers tab).
Owner (15:15): Bandplans tab goes in the NEXT build. Left-panel grid gains a third row: Bandplans in the first slot; the other two stay empty/reserved (Receivers tab takes one later). Existing six tabs keep their positions. The Display tab keeps spectrum detail, view, gain/contrast, speed/smoothing, themes and presets; the Bandplans tab gets show strip / channel markers / expanded details / strip below / uplinks / calculated grid / collect P25 site plans, the plan list (no inner scrollbar, grouped, no "Reference ·" prefix), and Files and tools with the folder path. Update shortcuts that open the bandplan manager (ShowBandManager etc.) and the smokes/tests that look for it under Display.


## Later: Trunk following tab rework (design accepted Dec 13 15:31)

Owner likes the mockup (https://claude.ai/artifact/3e8E53jvMmPSd91AUN82t3) and may adjust after real-world use. Not in the next build unless the owner pulls it forward.
- Left: "Known systems" list from library + discovery (DMR sites and P25 systems) with status badges Ready / Partial n/m / No map, filter chips (All, Ready, Partial, DMR, P25) and a ▶ per row (greyed when no map).
- Selected system: type, control/rest, color code, map badge, one ▶ Follow / ■ Stop following button (also double-click a row; right-click a site folder in Frequencies → "Follow this system"). MRS creates/updates the profile from the discovered map; no typing.
- Plain status bar: following state, rest/control, current call with talkgroup name and "Talking: radio ID · name"; Skip / Hold TG / Ignore TG only during a call. Receivers line with "Change receivers…".
- Carrier map read-only with Edit; Advanced / filters collapsed to a one-line summary (allow/ignore, hang, max, retune permission, require confirmed map).
- Partial maps can be followed with a warning and a "Discover missing LCNs" hand-off; calls on unmapped LCNs logged as "Missed — LCN n not confirmed" with talkgroup/radio when the grant names them.
- Call history: Time, Event, Talkgroup (ID · label), Radio (ID · label; unknown in grey, right-click to name, saved to the shared TG/radio label stores), LCN/slot, Detail. No empty Stop rows; no P25-only columns on DMR.
- Fix noted from the current tab: LCN discovery start/stop writes empty "Stop" rows into trunk history.


## Added to next build (owner, Dec 13 16:44) — from sensor / mesh field tests

Field results Dec 13: sensors decode correctly (433.92 TPMS "Citroen" protocol; 315 MHz Schrader EG53MA4 TPMS 6/6 with backend check passing); truck fob bursts detected but listed as envelope-only (FSK, rolling code — expected). Meshtastic LongFast on 906.875 heard nothing in ~60 min (likely no local nodes on that slot/preset).
- Analysis > Sensors: Pulse / burst inspector table only shows ~2 rows while space below sits empty — give the table the space.
- "Raw result / pulse timings" box renders white on the dark theme — theme it.
- Burst notes: when the envelope is steady but the carrier frequency moves, say "FSK-like burst (not on/off keyed)" instead of "too few transitions to identify a protocol".
- Meshtastic/MeshCore: add a MeshCore USA preset (910.525 MHz, 62.5 kHz, SF7, CR 4/5; current built-in MeshCore start values SF8/CR4/8 don't match it) and Meshtastic MediumFast slot 45 (913.125 MHz, SF9, 250 kHz) as presets; slot markers already exist on the spectrum.


## Field tests Dec 13 evening + research item

- Railroad EOT confirmed live: unit 4606, 88–90 psig, motion 1, marker 1, BCH accepted, decoded simultaneously by HackRF and RTL (owner lives ~0.5 mi from a busy line). HOT still unconfirmed (sparse by nature).
- Utility meters (ERT SCM/SCM+/IDM) at 912.6 MHz: 93 bursts, 0 readings in ~16 min — likely AMI mesh meters locally, not ERT. Plan items: when Utility meters is chosen on HackRF, offer/require ≥9.6 MS/s (2.4 MS/s gives "span does not fit capture"); after a while with many bursts but no readings, say "bursts seen, but no supported meter protocol (ERT) — may be AMI mesh meters".
- Research only (no build commitment): DPU / distributed power (Locotrol) seen on Receiver B's spectrum near HOT/EOT (~452.925 / 457.925 MHz). Check decode feasibility: is there an openly documented wire format? Characterize local bursts (frequency, interval, duration) first.
- DPU first capture (dpu.mrsiq, RTL 960 kS/s, 18 s, Dec 13 22:15Z): one ~300 ms burst on 452.9255 MHz (DP channel 452.925 + ~500 Hz RTL offset), ~8 dB SNR in 12.5 kHz — too weak to resolve FSK tones, bit rate or framing. Same file: unrelated strong bursts on 453.013 (~180 ms) and 452.676 MHz (~230 ms). Next capture: HackRF ~455.4 MHz at 9.6 MS/s covering HOT/EOT/both DP channels, 30–60 s at closest approach, watch clipping. Owner set automatic I/Q recording on DPU and HOT to catch the next train.

## Future idea (owner, Dec 13 17:43): alert sound when a waited-for signal arrives

When waiting on a trigger (automatic/triggered I/Q or audio recording, a decoder such as HOT/EOT, a watched frequency), play a notification sound when the signal is detected. Owner idea; not scheduled. Starting points for design: choose events (recording started, first valid decode, specific protocol/unit/talkgroup), pick sound per event, cooldown so a busy channel doesn't repeat every second, optional Windows notification, mute / quiet hours, works from any receiver (shown with the receiver name).
Owner addition (17:44): alert sounds should also cover P25 and DMR — e.g. a specific radio ID or talkgroup ID heard (watch list), not only railroad/recording triggers.

## Later architectural item (owner, Dec 13 18:13): editions from one codebase — NOT primary focus

Priority: get everything working in the full suite (current product) first. This comes after the fix rounds, alongside or after the RF Atlas rename.
- Idea: release smaller single-purpose apps (e.g. Rail for railfans, Air, Trunk/P25-DMR) plus the full RF Atlas Suite, so users who only want one area don't get the rest.
- Approach (agreed direction): one codebase, not separate projects. Shared core (receivers, spectrum/waterfall, recording/replay, frequency library, bandplans, alerts, remote API) plus feature modules (Rail, Trunking, Aviation, Amateur/TX, Sensors/ISM, Paging, Mesh, Broadcast…). Editions are packages built from the same source with chosen modules.
- Cheap first step when the time comes: first-run "What do you want to monitor?" profile that hides unused tabs/decoders in the suite.
- Planning notes: gradual extraction of features from MainWindow into modules; per-edition start/self-test checks; verify licenses of bundled decoders (some GPL, e.g. LoRa helper) per edition.

## HOT decoding (owner wants it, Dec 13 19:15) — next build work item + research

Evidence: automatic I/Q clips on Receiver A (HackRF, 9.6 MS/s, center 453.1875) at 452.9375 MHz, Dec 14 00:10–00:16Z, files `C:\Users\wapak\OneDrive\Desktop\mrs\MRS-AUTO-A-20261214-*.mrsiq` (9 clips; keep them). Bursts up to +28/+29 dB in channel, 0.5–1 s. FM-demodulated audio shows 1500 Hz with 900/2100 Hz sidebands = 1200 baud FFSK on 1200/1800 Hz, same physical layer as EOT. MRS decoded zero HOT frames during them (EOT decodes fine).
Likely cause: RailDecoder.cs treats HOT exactly like EOT (same sync 10101011100010010, 45 data + 18 BCH check bits, same polynomial/XOR mask). Head-to-rear (HOT) messages are probably a different frame layout, so frames never validate. A quick offline bit-slicer on the clips found the EOT frame sync only at scattered positions without a clean preamble — framing not recovered yet.
Plan:
1. Offline research tool (Python, not shipped) on the saved clips: robust FFSK demod with clock recovery; find the actual preamble/sync and message length; test candidate error checks (BCH variants, CRC).
2. Sources: US patent 5,377,938 "Railroad telemetry and control systems" (Pulse Electronics) and related patents for the head-to-rear message structure; SoftEOT/SoftDPU behavior; FRA WiDTL report.
3. In MRS: separate HOT frame definition from EOT; add an "unvalidated HOT burst" row (raw bits) when sync is found but the check fails, so on-air HOT is visible while the format is being confirmed; regression test from these clips.
4. Recording tip for owner: raise automatic I/Q pre-trigger on Receiver A from 0.01 s to ~0.5–1 s so preambles aren't cut; enable "Show unvalidated" on the Railroad tab.

## Railroad additions (owner approved Dec 13 19:31) — with HOT decoder work

References: traintap (https://github.com/trickv/traintap, GPL-3.0, based on PyEOT — ideas only, no code copied) and a SoftEOT screenshot shared by the owner (SoftEOT group: https://groups.io/g/SoftEOT, members-only). See RESEARCH-HOT-2026-12-13.md.
1. EOT bit-error correction: when the BCH check fails, try correcting a few bit errors (syndrome decoding) and mark frames as "corrected (n bits)"; keep uncorrectable ones out unless Show unvalidated.
2. Full EOT field set: decode and label all fields SoftEOT shows — ID, PSI, Motion, Marker, Main Batt, Marker Batt, Cmd, Chain, Msg Type, Discr (hex), Valve, Conf. The current "battery charge field %" is likely a misread: SoftEOT shows Main Batt as a small status value (e.g. 3). Verify bit positions against PyEOT/traintap field tables and the Dec 13 unit 4606 frames.
3. Train log on the Railroad tab ("Movements"): one row per EOT unit per pass — ID, min/max PSI, motion, frame count, duration, first/last heard; persists in the session log/export.
4. Counters like SoftEOT's status bar: EOT / HOT / DPU frame counts, valid vs invalid, error rate.
5. Channel filtering: tighter channel filter so DPU 457.925 and the 457.950 neighbor don't leak into EOT 457.9375 (idea from traintap DSP notes).

## rtl_433 (owner approved Dec 13 19:40)

1. NEXT BUILD — Gridstream in the Utility meters profile: SensorPipeline `MeterProtocols` is `[149,154,160,223,228,282,290]` (ERT SCM, SCM+, IDM, Badger ORION, Neptune R900, Orion endpoints). The bundled rtl_433 (406f9a3) already has Landis & Gyr Gridstream [271] 9.6k, [272] 19.2k, [273] 38.4k (902–928 MHz FHSS, 100/300 kHz channels, FSK) — add them. Field context: Dec 13 the 905–925 MHz waterfall showed broad hopping bursts and the ERT-only profile decoded nothing; Gridstream is a plausible match. Some Gridstream frames are AES-encrypted (subtype D2/CI 0x52); headers still identify meters. Update Help/meters text and the self-test protocol list; verify capture span/rate for 38.4k.
2. LOWER PRIORITY — update bundled rtl_433 from 406f9a3 (Oct 2026) to current master (~100 commits as of Dec 13): FSK detection rework (decide by decoding, parallel detectors, key-up blip fixes — relevant to FSK TPMS and fobs), LoRa PHY + LoRaWAN parsing/decryption, ~14 new decoders (e.g. Baylan UM-1, Paradox Magellan, Chamberlain DIP, GangQi, Hollarm), ~20 new remote confs, EezTire TPMS false-positive fix, LandisGyr-GS length fix. Requires re-applying M.R.S. changes, rebuilding rtl_433.exe, updating SHA256.json, LICENSE/Sources/SOURCE-AND-BUILD notes (GPL-2.0-or-later), re-checking decoder IDs used by MRS (IDs can shift) and rerunning sensor fixture tests.

## WEFAX: arm auto-tune AND record the next chart (owner request Dec 13 19:42)

Problem: Weather > WEFAX "Arm auto-tune" refuses while automatic I/Q (or automatic MP3/VOX) is armed. Cause: WeatherControls.CheckWeatherTune treats `automaticIq.Armed || automaticAudio.Armed` (plus manual recording, scans, following etc.) as "receiver busy" so a scheduled retune can't change frequency under an armed recorder.
Plan: add a scheduled "Arm auto-tune + record" option for WEFAX: at the session time MRS tunes, then starts a timed recording of the chart (choice: I/Q and/or audio WAV, length from the schedule's chart duration or a set number of minutes, with lead-in), live WEFAX decode if enabled, then stops and names the file with station/chart/time. Keep the safety rule for other cases: never retune under someone else's armed recorder; the WEFAX job owns its own recording from tune to finish. Show the armed job and next start in the status line; cancel cleanly if the receiver changes. Tests: scheduled tune + record timeline, refusal when another task owns the receiver, missed-session handling (>30 s late), file naming.

## Other SDR projects reviewed (Dec 13, from github.com/topics/rtl-sdr)

- dsd-neo (https://github.com/arancormonk/dsd-neo, GPL-3.0): actively maintained fork of DSD-FME (which MRS already uses as the external digital-voice decoder). Adds P25 Phase 2, dPMR, M17, network audio, auto-PPM; native Windows build. APPROVED (owner Dec 13): evaluate as a drop-in replacement for the bundled DSD-FME. Runs as a separate external program (GPL stays at arm's length, like rtl_433). Check: its CLI flags vs what MRS passes to DSD-FME; audio/IO path; version/licenses/SHA in About + Decoders notes; keep DSD-FME fallback until parity confirmed on real signals.
- UAT 978 MHz (aviation): owner says MRS already has UAT foundations. APPROVED (owner Dec 13): expand existing UAT support (FIS-B weather text/graphics, TIS-B traffic) building on what's there; fold into the existing ADS-B/aviation map. Scope the current UAT code before planning specifics.
- GopherTrunk (Apache-2.0): reference — permissive license, so design/approach can be studied. Notable: one-dongle "wideband" channelizer + per-grant voice taps (control + voice from one SDR) — relevant to LCN discovery out-of-capture problem and the Receivers/Trunk-following redesign. Not adopting now; keep as design reference.
- Lower priority references: RTLSDR-Airband (multi-channel AM/NFM from one capture — idea for standalone monitors), OpenWebRX (browser multi-user SDR — idea for future remote listening via MRS remote API).
- Not pursuing: IMSI-catcher and similar (capture of third parties' cellular identifiers — privacy/legal). EU-only (DAB, wireless M-Bus). Transmit/attack-focused tools.

## Feature (owner approved Dec 13 20:25): per-carrier cell coverage mapping — SDR-only

Replaces/expands the weak "Cellular survey" tab (currently just energy-above-floor). Receive-only on the cellular DOWNLINK (self-announcing broadcast beacons). No device/identity capture of any kind — explicitly NOT an IMSI/TMSI/phone-tracking feature, and NOT phone/modem diagnostic drive-testing (that would be a cellphone project, out of scope). All data comes from the tower announcing itself to everyone.

What it does:
- Cell detection per band: LTE PSS/SSS -> Physical Cell ID (PCI) + RSRP/RSRQ; 5G NR SSB -> PCI + SS-RSRP. Decode MIB/SIB1 for carrier PLMN (MCC/MNC -> AT&T/Verizon/T-Mobile/FirstNet/etc.), Cell ID, TAC, bandwidth.
- Optional SIB4/SIB5 neighbor-list decode = broadcast handoff-candidate graph (no identity).
- GPS tagging via existing Fox Hunt GPS trails: log {carrier, PCI, RSRP, lat/lon, time} while driving.
- Maps on the existing offline map: per-carrier RSRP heatmap (coverage), dominant-carrier map, cell-boundary/overlap (handoff) zones, detected sites with rough location estimated from RSRP peaks along the route.

Why SDR beats a phone here: HackRF hears ALL carriers at once; a phone only sees its own SIM's network. EM use: post-disaster drive a route -> per-carrier coverage + dead-zone map independent of handset.

Scope/effort:
- Main dev work = cell-detection DSP (PSS/SSS/SSB sync detection, MIB/SIB decode). Reference receive-only downlink decoders: LTE-Cell-Scanner (JiaoXianjun), srsRAN cell search (check licenses; separate-tool or clean-room as needed).
- Reuse existing: Fox Hunt GPS trails, offline map, I/Q capture.
- HackRF reaches all bands (600 MHz–3.98 GHz); RTL-SDR (<~1.7 GHz) only low bands (600/700/850), HackRF needed for PCS/AWS/CBRS/C-band.
- LTE cells up to 20 MHz; sweep the band a carrier-span at a time (HackRF 20 MS/s).
- Later build, not the next one.


## BUG: P25 fleet voice receiver decodes no audio (field, Dec 14 ~02:45Z)

Live test on a P25 Phase I system (confirmed Phase I: owner's Unication pager decodes its voice). WACN BEE00 / System 348 / NAC 0x345 / RFSS 1 / Site 22 (likely Ohio MARCS), control 774.30625 MHz. Fleet: Receiver A (HackRF) = Trunk control, Receiver B (RTL-SDR) = Trunk voice.
- Works: control decode, grant tracking, talkgroup IDs (22525, 5511, 54757), NAC, and fleet voice-receiver steering — B is assigned and retunes to each voice channel (769.706, 770.031, 853.225, 851.1875 …).
- Fails: decoded audio samples stay 0. Every lease logs "Tuned … awaiting matching decoded voice" then ends on "Hang/maximum timer" or "P25 terminator". Two modes: (a) 0.3–0.4 s leases ending on terminator = B arrives after the (short) call; (b) 2.5–3.2 s leases on the correct voice freq with zero audio decoded.
- So on a busy system with short calls, per-grant RTL retune (BeginFleetVoice: receiver.Retune then wait up to 5 s for AppliedChannel) is too slow for mode (a); mode (b) suggests the external voice path (trunkRadio.StartExternal) isn't locking C4FM on B, or RTL SNR at 700/800 MHz is too low, or a voice-channel frequency/bandwidth mismatch.
- Diagnostic to run: single-receiver P25 following on HackRF alone at 20 MS/s centered ~772 MHz (covers control 774.306 + 700-band voice 769–771 in one capture, no retune, no RTL). If voice decodes -> fleet retune/RTL is the cause; if not -> P25 voice decoder/reception. Result: (to fill in).
- Fix directions to weigh: faster/earlier voice retune or pre-arm; relax the "require matching full voice LC before audio" gate for late entry (currently muted by design) at least to mid-call LDU sync; verify P25 voice decode runs on a fleet voice receiver (StartExternal path) independent of the manual P25 I voice toggle; check band-plan voice frequency calc vs the pager.

Single-receiver diagnostic result (Dec 14 ~02:50Z): HackRF alone, Independent role, P25 following on 774.30625.
- 20 MS/s: followed an in-capture voice call itself (logged "Follow 770.431 TG 7521") but hit "Trunk I/Q overrun; stopped" (PC can't sustain 20 MS/s P25 control+voice) and clipped badly (rail samples 17–66% at LNA 40) — inconclusive on decode.
- 9.6 MS/s: no overrun, "Monitoring control inside capture", but the common 700-band voice channels (769.7, 770.03) sit at/below the lower capture edge when centered on the control (774.306, capture ctr 774.556 → ~770.05–779.05), and all 800-band voice is out of capture, so few/no calls land in-capture to self-decode. Inconclusive.
- Conclusion so far: fleet voice path never produces audio (B tunes but never locks/validates voice before hang/terminator); single-receiver self-decode not cleanly exercised due to capture geometry + CPU. Need offline analysis.
- Recommended definitive step (for the build, not live): record I/Q of one voice channel during an active call (park the RTL on e.g. 851.1875 or 770.031 at 960 kS/s and /iq record ~20–30 s) AND/or a HackRF control+voice capture, then analyze offline whether clean P25 C4FM voice is present and why the decoder doesn't produce audio. Compare against the owner's Unication (which decodes this Phase I voice). Also test: does lowering the "awaiting matching full voice LC" gate / faster voice retune help; does a fleet voice receiver actually run the C4FM decoder (StartExternal) vs just capturing NFM.

=== P25 FLEET VOICE BUG — ROOT CAUSE CONFIRMED (Dec 14 ~03:10Z, live + code read) ===
What is NOT broken (proven live on Site 22 P25, confirmed Phase I via owner's Unication):
  - P25 voice DECODER works: Receiver A as Independent decoded 181440 audio samples on an in-capture clear call.
  - Encryption detection works: TG 7521 (owner confirms primarily encrypted) is correctly flagged "Encrypted" and muted. TG 54757 Allen County dispatch and TG 51506 OSP Post 6 are clear/active = good clear test targets.
What IS broken — the FLEET voice-receiver path (control A dispatches grant to voice receiver B):
  - Observed: B (RTL, started, role Trunk voice -> control A) oscillates between "Following P25 TG xxxx control A" and "manual"; A's status shows "Voice receivers assigned: 0" and the log thrashes Assignment request -> Tuned -> Released/Call end in <0.4 s loops; decoded audio samples stay 0.
  - Code path: ReceiverFleet.BeginFleetVoice sets ChannelSettings(call.Hz,"NFM",P25?16000:12500), retunes the voice receiver, waits up to 250x20ms=5 s for AppliedChannel, then TrunkRadio.StartExternal(call,profile). StartExternal = Start(new(source,source,call.Protocol,call.Hz,[])) + ExternalVoice=true + Model.AssignExternal(call,source).
  - Release gate (ReceiverFleet.cs ~L39): ended = !trunkRadio.Running || trunkRadio.Model.Active==null; if(!fleetVoiceBusy && ended) EndFleetVoice("Voice call ended"). So the moment the external voice worker has Model.Active==null (no decoded voice yet), the lease ends and the control re-assigns -> thrash.
  Two compounding failure modes:
  1. Short dispatch calls (54757 is brief) end on the control BEFORE B finishes its up-to-5 s retune, so the lease is released before B can decode — B never gets a chance on short calls.
  2. On longer leases (2.5-3.2 s) B is on frequency but the external voice worker produces 0 AudioFrames — i.e. StartExternal's I/Q worker isn't decoding P25 C4FM from the retuned capture the way the in-capture/Independent path does.
FIX DIRECTIONS (build, not yet):
  a. Ensure the external voice worker (StartExternal path) actually feeds the P25 C4FM decoder from the voice receiver's retuned capture so AudioFrames increments. The decoder itself is proven good (Independent = 181440 samples); the gap is in the external feed/channel extraction, NOT the decoder.
  b. Add a short grace window before "Voice call ended" so a lease isn't torn down while Model.Active is momentarily null right after assignment, and so short calls aren't dropped mid-retune.
  c. Cut voice-receiver retune latency (pre-stage/park the voice receiver, or shorten the 5 s wait) so brief dispatch calls are caught.
  d. UI: show "Voice receivers assigned: N" counting STARTED+eligible receivers, and warn plainly when an assigned voice receiver's SDR is not started (today it silently reads 0 and thrashes). Also surface the retune/feed state per voice receiver.
Known-good clear test targets on this system for the fix: TG 54757 (Allen County dispatch), TG 51506 (OSP Post 6). Avoid 7521/7524 (encrypted).

=== HOT decoder: field data now available (Dec 14) ===
Overnight capture near CSX Toledo Sub decoded 6 HOT units; HOT unit-address field confirmed (bits 5-21, LSB first, matches EOT unit on 3 trains). HOT sync/framing, layout, validation approach, EOT error-correction fixtures and the battery-field check are in RESEARCH-HOT-2026-12-13.md ("OVERNIGHT RESULTS"). The HOT decoder item is now implementable (unit + raw type/command); the 33-bit HOT check remains open.

=== Daytime field tests started Dec 14 12:40Z (07:40 ET) ===
- Receiver A (HackRF): same HOT/EOT auto I/Q capture as overnight (452.9375 trigger, capture center 455.4375, 9.6 MS/s, pre 0.5 s / tail 2 s / max clip 6 s, limit 4096 MB). Goal: more distinct HOT messages (solve 33-bit check, command field) and EOT battery-field check. Analyze with %TEMP%\rail_an\rail_an.py + summ.py + levels.py (update the time cut in rail_an.py).
- Receiver B (RTL): Analysis > Sensors/meters/bursts > Utility meters profile, preset 911.6 MHz, 2.4 MS/s (covers ~910.4-912.8 incl. the 912.6 spot where the earlier ERT test logged 93 bursts / 0 reads). Goal: field-verify 0.55.9 Gridstream decoders (rtl_433 IDs 271/272/273). Result = Utility meters table + Current run message/burst counts; export via "Export observations..." when done. If still 0 reads with many bursts, capture short I/Q clips of the bursts for offline identification.
- 13:07Z meter check: 86 bursts / 0 messages after 25 min at RTL gain 29.7 dB. 45 s I/Q (Desktop\mrs\iq\MRS-IQ-B-20261214-080520-meters-911p6.mrsiq) analyzed with %TEMP%\rail_an\meters.py/meters2.py: 17 bursts in 43 s on a channel grid ~910.70/911.00/911.30/911.90/912.00/912.50 MHz (hopping AMI network, consistent with Gridstream but protocol not yet confirmed), 1-5 ms per detected segment, often in pairs 6-9 ms apart on the same channel; peaks only 10-21 dB above noise in 586 Hz bins -> near 0 dB SNR across a full meter channel. No ADC clipping. Likely cause of 0 decodes = weak signal, not decoder. Raised RTL gain to 40.2 dB at 13:07Z and left analysis running. Burst inspector shows only the tuned frequency for every burst (no per-burst frequency) — worth adding, since hopping meters land anywhere in the capture.
- 13:15Z rtl_433 offline check (bundled rtl_433 25.12, on 43 s I/Q at 40 dB gain, converted to .cu8 with %TEMP%\rail_an\to_cu8.py, run via run433.ps1): 0 decodes from all meter decoders (149,160,161,223,228,255,260,271,272,273,277,282,290,338,373,379,385), with and without -Y autolevel -Y minsnr=4. Analyzer (-A) detected only 2 packages at ~9 dB SNR, "Guessing modulation: No clue". MRS's live rtl_433 command line already enables -R 149 154 160 223 228 271 272 273 282 290, so decoder selection is not the problem. 40 dB RTL gain raised noise (MRS burst count 86 -> 8959) rather than signal; reverted to 29.7 dB. Conclusion: meter bursts too weak at this antenna/location; next step is a 900 MHz-appropriate antenna (or the HackRF with a better antenna) before any protocol identification. Protocol still unconfirmed (could also be a network rtl_433 does not support).

=== Owner request (Dec 14): capture offset for RTL-SDR ===
Today the capture offset is HackRF-only: the CaptureOffsetEnabled/CaptureOffsetKhz controls sit in the "HackRF offset / gain" panel and DecoderSetupControls.cs applies ReadCaptureOffset() only when SelectedHackRf. The receiver engine already takes a captureOffset on Start for any backend, so this is mainly UI + validation: show the offset field for RTL-SDR, clamp |offset| to well inside the selected RTL rate (e.g. <= 40% of rate; RTL usable ~0.9 x rate), default a small offset (e.g. +250 kHz at 2.4 MS/s, smaller at 960 kS/s) to keep the RTL DC spike off the listening channel, and persist per device in savedCaptureOffsets like HackRF. Small item.
=== Owner idea (Dec 15): share more decoder results on ke8vpc.net (PLAN IDEA - not scheduled) ===
Started Dec 15 with railroad: MRS Railroad tab > Movements > "Share selected to ke8vpc.net" posts kind + unit id + last-observed time to api.php ?r=rail; members-only page account/rail.php shows them with the member's profile grid (ke8vpc.net repo commit d600ff1; MRS RailShare.cs). Owner choices for rail: HOT/EOT ids and last-observed time only, members only, Share button (not automatic), grid square only.
Next candidates the owner named: aviation (aircraft/ACARS/VDL2 seen), WFM broadcast station strength, available HDTV (ATSC) stations, cell survey data (once working; downlink only, no identities), Meshtastic/MeshCore stats, and other decoders.
Suggested shape: instead of one table per decoder, one generic "shared observations" route (?r=observe) with a kind (rail-eot, rail-hot, adsb, fm-station, atsc-station, cell-carrier, mesh-node, ...), a stable key per kind, last observed, a small kind-specific field set validated server-side, the member's grid, and per-kind visibility; one members page with a kind filter (or one page per kind). Rail would move onto it. Decide per kind what is shared (privacy: no receiver details, no exact coordinates, no phone/subscriber identities, no mesh private messages or node owner details beyond what the node broadcasts publicly) and whether it is public or members-only. Same rules as rail: Share button first, automatic later only if the owner asks.
=== Owner notes (Dec 15, 17:01): Railroad tab revision - BUILT in 0.58.0 except: HackRF one-capture HOT+EOT decode, per-pass spur tag, DPU decoder (see HANDOFF-0.58.0.md) ===
Field context: while monitoring HOT only, every Movements row is HOT-only (0 EOT frames), so the "EOT unit" header, Frames text and Note column read wrong; psig/Moving stay empty.
1. Movements table redo: columns Unit # / Type (HOT, EOT, HOT+EOT) / Count (times heard) / First / Last (local + UTC) / psig / Moving / Notes. psig and Moving stay, filled only when EOT is monitored.
2. Remove the generated default notes; Notes becomes an editable user column (manifest info, observations). Proposed: notes belong to the UNIT (follow it to every pass) and are saved to disk.
3. "Frequent fliers": sortable columns plus a persisted unit history across sessions (today the log is in memory, 200 rows) so units that keep coming back on the local delivery (LDL) on the two town spurs stand out. Proposed columns for the history view: passes, days seen, first/last seen; sort by passes. Optional later: tag a pass with which spur.
4. Auto tracking HOT <-> EOT (single receiver): on a HOT, switch to EOT 457.9375 to catch the reply, stay while EOT frames arrive, return to HOT after the EOT fades (silence timer). Note: on HackRF a 9.6-10 MS/s capture centred near 455.4375 covers both 452.9375 and 457.9375, so both could be decoded at once without switching; switching is the RTL-SDR path.
5. Also from the screenshot (Claude): status line "sync hits failing check 5475 (noise included)" reads alarming - reword/move to tooltip; message list Protocol/Validation columns truncate ("Railroad H("); HOT summaries wrap 3-4 lines.
6. Remove the 'Decoder status and help' expander from the Railroad tab (owner: not helpful).. DPU (owner asked where it went, Dec 15): MRS never had a DPU decoder; DPU is research only (one weak capture, dpu.mrsiq, 452.925, ~8 dB SNR; no open wire format confirmed). Next step if wanted: more/stronger DPU captures on 452.925 / 457.925, then a format study like HOT.
8. DPU back in scope (owner, Dec 15), WAITING for a usable sample. Dec 15 offline check of dpu.mrsiq through the HOT/EOT analyzer: inconclusive - strongest moment ~4 dB over noise, no 1200/1800 Hz tone pair, no 0101 preamble, EOT-sync hits all failed the BCH check and occurred equally on the empty HOT channel (chance). Owner will capture a stronger sample (auto I/Q trigger on 452.925 / 457.925; HackRF wide capture covers all four channels).. Auto-tune rotation (owner, Dec 15; extends item 4): monitor HOT; when a HOT decodes -> optional DPU step (user option: include or skip; dwell setting) -> EOT for X minutes (setting) -> back to HOT. Each step's channel and dwell configurable; any new HOT during EOT dwell extends/restarts the cycle. DPU step only once a DPU decoder (or at least burst logging) exists.
=== Owner notes (Dec 15, 17:15): radio ID <-> talkgroup tracking - BUILT in 0.58.0 (items 1-5; see HANDOFF-0.58.0.md) ===
Context: owner wants to see which radio IDs were last on which talkgroup, so an agency's "unit 10" is never confused with another agency's "unit 10". Today IdsBook keeps, per Radio row, a Related list ("TG 5505, TG 5521", newest first, from validated P25 grants and DMR calls) without times or TG aliases, and there is no TG -> radios view. Radio IDs are unique per system; confusion only comes from aliases, so aliases should carry the agency/TG.
1. Last TG column on Radio rows: TG alias + id + last-heard time.
2. Related shows aliases and times: "LACP (5505) 16:42".
3. Talkgroup -> radios view: select a TG row to list radios heard on it (last heard, count).
4. Live call log, Unitrunker style (owner reference): a scrolling window, one line per call as it is decoded: time / TGID (alias) / RID (alias) / frequency / slot / encrypted, newest on top, saved to a daily CSV. P25 first (grants + voice LDU source), DMR/Cap+ next.
5. Alias helper: when naming a radio, suggest the agency from its most-used TG alias.
=== Owner notes (Dec 16): Railroad units table follow-ups - items 1, 3, 4 BUILT in 0.59.0; item 2 (pass duration, pass-gap setting) still optional ===
1. Moving column marker (owner decision Dec 16, replaces the asterisk idea): moving the whole pass = normal cell. If the EOT reported 'not moving' at any point during the pass = amber cell plus a small amber dot (non-color cue), value still the latest status; tooltip 'Stopped at least once during this pass'. No arrows (could read as a direction change). No stop duration. Resets each new pass. Note: EOTs also report while stopped, so a parked train can show 'no' (cell stays amber).
2. Optional (Claude suggestions, owner to confirm): pass-duration column; pass gap (10 min) as a setting for the LDL that sits in town.
3. Remove the Count column from the units table (owner, Dec 16: frame count not needed). Keep the value in rail-units.json (pass logic uses it); show it only in the row tooltip.
4. psig column markers (owner idea Dec 16; thresholds from 49 CFR 232, CONFIRMED by owner Dec 16; tune after a few weeks of local data): track per pass the highest and lowest EOT psig. Normal = plain. AMBER = brake application: pressure fell 5+ psi below the pass's highest (FRA's EOT definition of 'being reduced' is a 5 psi change; normal service braking is about 6-26 psi off ~90). RED = possible problem or emergency: below 50 psi, or a fall to near 0 (emergency application, broken hose or separation - can also be a deliberate emergency stop). Show the latest value plus the low, e.g. '86 (low 71)'. Tooltip explains. Not a safety tool: EOT accuracy is +/-3 psi, MRS hears only some frames, and a train still charging (e.g. just made up in a yard) can read low. Refs: 49 CFR 232.103/.105 (road service brake pipe 90), 232.205 (rear within 15 psi of operating pressure, not less than 75, before departure), 232.209 (EOT 'reduced/restored' = 5 psi), 232.403 (EOT accuracy +/-3 psig).
=== Owner decision (Dec 16): DMR 'Stop / return' click issue (Dec 14 live test) - PARKED as a possible fluke. Do not work on it unless it happens again; then capture the log and a screenshot first. ===

=== 0.59.0 (Dec 16): built alert sounds (IDs + rail units), rtl_433 update (9abb1f4), APRS-IS passcode saving; website sync verified live (pull + dry-run push); FM/RDS + HDTV only automated checks so far (live check pending). See HANDOFF-0.59.0.md. ===
=== Owner notes (Dec 16, 18:15): APRS view columns - BUILT in 0.60.0 ===
1. Widen From (and To) so SSIDs are never clipped (KE8VPC-15 showed as KE8VPC at 55 px); full text in tooltip.
2. Hide the Label column in the AX.25/APRS view (empty there); keep it in P25, paging and aviation.

=== Owner request (Dec 16, 18:17): transmit when HackRF or an external radio is selected (PLANNED - design; waiting for the owner's build go) ===
Owner choices: APRS beacons + messages, two-way iGate, FT8 / WSPR / JS8. External radio: not set up yet; will use BOTH a sound-card interface with PTT (Digirig / SignaLink / USB-audio rig, serial RTS/DTR or CAT PTT) and VOX. Enabling: arm per session (TX controls show for TX-capable devices but stay locked until 'Enable transmit' is ticked each launch; licensed callsign required).
Existing TX to build on: HackRF test tone (0.26), one manual APRS packet dialog (0.27, APZMRS), FT8/WSPR HackRF TX (WeakTransmitWindow), JS8 bridge.
Design:
- TX device model: 'HackRF' (built-in TX) or 'External radio' profile = audio output device + PTT (VOX / serial RTS / serial DTR / CAT) + TX audio level + PTT lead/tail delays + TX timeout.
- APRS tab: Send panel always visible when a TX device is selected; manual beacon (position/status), timed beacon (min 10 min fixed interval; optional later smart beaconing), APRS messages with ack/retry (standard 1, 2, 4... back-off, max 5), path default WIDE1-1,WIDE2-1 (editable).
- Two-way iGate: gate APRS-IS -> RF only messages addressed to stations heard directly on RF in the last 30 min (standard iGate rule), with rate limit and a TX log; needs an APRS-IS server filter; RF -> IS stays as today. Same-HackRF RX/TX is half duplex (TX interrupts reception) - prefer the external radio for TX, HackRF/RTL for RX.
- FT8 / WSPR / JS8: add the external-radio audio+PTT path alongside the existing HackRF path.
- Safety: listen-before-talk (busy channel check via the receiver), hard TX timeout, STOP TX always visible, TX log, nothing auto-transmits at launch. HackRF note: very low power and harmonics need an external band-pass / low-pass filter for clean on-air use (Part 97 spurious emission limits).
Owner clarification (Dec 16, 18:20): HackRF TX is for proof-of-concept testing only; real use is the external radio via Digirig (sound card + serial PTT) or VOX. Build order: external-radio path first-class (profiles, PTT, levels, timers); HackRF TX stays a labelled test path (low power, filter required), not the default for beacons / two-way iGate.
=== Owner question (Dec 16, 18:22): offline maps for Aviation and every module that maps - APPROVED design Dec 16 18:30 (per-user Protomaps areas, see revised design below); NOT built yet, waiting for the build go ===
Today: (a) embedded Natural Earth world basemap, always offline but coarse; (b) optional local GeoJSON road/place detail (e.g. public Census roads for Auglaize County) for Aviation and Fox Hunt, fully offline; (c) OpenStreetMap street tiles cached only as viewed (%LOCALAPPDATA%\MRS\MapTiles, 2048 tiles, 7-day expiry). Gap: when the internet drops, expired cached tiles are re-requested and fail, and unticking 'Online street map' ignores the cache entirely.
Constraint: tile.openstreetmap.org forbids pre-downloading / 'save area for offline' (OSMF Tile Usage Policy); MRS must keep fetching only what is viewed. Offline must come from data downloads that allow it.
Proposal:
1. Stale-cache fallback: if a tile fetch fails (or online maps are off), show the cached tile even if expired, marked 'cached'. No new downloads.
2. 'Offline area' builder: pick counties/state once; MRS downloads public data that permits offline use and builds the local detail layer it already renders: US Census TIGER/Line roads, rail lines, water, places (public domain) and/or an OpenStreetMap regional extract (Geofabrik, ODbL with attribution) incl. railways, airports/runways, towers. Stored under the data folder; never packaged.
3. Optional: import MBTiles raster/vector packs from a provider that explicitly allows offline use, or self-rendered.
4. Shared map component so Aviation, Fox Hunt, Railroad (if mapped), APRS, cell survey and future maps all use the same offline layers and settings.Owner direction (Dec 16, 18:29): offline maps must work for any user anywhere, not only the owner's area. Revised design (replaces the '20,000-tile cache' idea):
- Nothing map-specific is bundled except the existing world basemap. Each user picks their own area(s) in an 'Offline map areas' manager: by state/county list (US), by drawing a box on the map, or 'around my location / GPS fix'. Multiple areas (home, travel, Fox Hunt site); each shows size, date, zoom range; update / delete buttons.
- Source: Protomaps daily OpenStreetMap build (worldwide, ODbL, credit shown). MRS cuts the chosen area itself with HTTP range requests (PMTiles is an open spec; or ship the BSD-3 pmtiles tool) - the same 'extract a region' use Protomaps documents; never the OSM tile servers. Resolve the current build automatically (daily builds rotate weekly).
- Size preview before downloading (dry run), max-zoom choice (e.g. roads 13, street names 15) with the estimate updating; nothing downloads until the user confirms.
- US Census TIGER/Line roads stay as an optional US-only add-on (already supported).
- Stored per user under %LOCALAPPDATA%\MRS\OfflineMaps; never packaged, never synced. Tile cache stays small (2,048) with the stale-cache fallback.
- One shared map component for Aviation, Fox Hunt, Railroad, APRS, cell survey; each module uses whichever offline area covers the view, falling back to the world basemap.

=== Owner request (Dec 16): POCSAG / FLEX standard frequencies with select-and-tune - BUILT in 0.60.0 (with the 1ef1e24 dark-theme fix) ===
Preset bar (combo + Tune + Edit presets) on Commercial > POCSAG / FLEX, from bandplans/reference/paging/channels.csv (117 channels, NFM, file order = most likely active first): 152.0075 hospital/on-site; RadioReference nationwide carriers (American Messaging 929.9375 / 931.0625, SkyTel 931.9375, USA Mobility/Spok 929.5875 / 929.6125 / 929.6625 / 931.2125); 47 CFR 22.531 VHF 152.24 / 152.84 / 158.10 / 158.70; 47 CFR 90.494 shared 929 channels (5); 47 CFR 90.493 exclusive 929 channels; all 40 Part 22 931 MHz channels; Part 22 35/43 MHz low band (mostly inactive). Checks: PagingPresetTests (2 checks), self-test 2543 PASS / 0 FAIL, --ui-smoke exit 0.

=== Owner request (Dec 16, 18:48): one Squelch slider replacing 'Above noise floor' + 'RF threshold' - BUILT in 0.60.0 ===
- Single slider 'Squelch' = dB above the measured noise floor; always tracking (Auto squelch checkbox removed). Left = open / weak signals, right = tight / strong only. Stops: 0 Open, 3-6 Weak signals, 8-10 Normal, 15+ Strong only.
- Status line: 'Floor X - opens at Y - channel Z - OPEN/CLOSED'. Keep Recalibrate noise floor and Show floor / threshold on spectrum.
- Floor measured from quiet spectrum beside the channel (not the channel itself) so a constant carrier does not raise the floor and close the squelch on it.
- 'Hold level' checkbox freezes the current threshold as a fixed level (old manual behaviour for odd cases).
- I/Q recording playback: measure the floor from the recording too (today auto squelch says 'live SDR required').
- External radio via audio interface (no RF spectrum): slider shows 'Using radio's squelch'.
- Migration: existing manual threshold converts to a gap above the current floor (e.g. -35 with floor -41.7 -> ~7 dB); existing auto margin carries over as-is.
- Update the self-tests (ReceiverRefinementTests auto squelch checks, MainWindow receiver smoke) and the help text.

=== Owner request (Dec 16, 18:57): Cellular survey - find wideband carriers + visual display - BUILT in 0.60.0 (median slices, sweep, graph, history, table, CSV) ===
Found live (Dec 16, HackRF 20 MS/s at 881.5): a clear ~10 MHz LTE/NR downlink 880.0-890.0 MHz and a narrower cluster 890.5-891.5 on the spectrum, but the survey list showed only 0.5 kHz spikes (spurs at 880.000, 887.500 etc.) because it thresholds single bins; a wideband carrier spreads its power over thousands of bins.
Detection fix:
- Average bins into ~100 kHz slices before comparing with the floor; floor from the quietest slices (not single bins).
- Merge neighbouring slices into one range (bridge gaps < ~200 kHz); drop ranges narrower than ~25 kHz in cell bands (spurs), optionally list them separately as 'narrow / spur'.
- Report each range with width and level: '880.0-890.0 MHz - 10.0 MHz wide - -47 dB (+16 over floor)'.
- Band sweep: if the selected band is wider than the capture (e.g. PCS 65 MHz, 850 25 MHz), step the HackRF across the band automatically (listen-only) and stitch the result; show coverage.
Visual redesign (replace the text list):
- Band bar graph across the full reference band: averaged level per slice, floor line, threshold line, detected carriers as shaded blocks labelled with width; un-captured parts greyed.
- Waterfall-style history strip under it (occupancy over time) so intermittent carriers show.
- Small table below: Start / End / Width / Level / Over floor / First seen / Last seen; click a row to centre the spectrum on it.
- Optional CSV export of the table. Downlink only, energy only - no cell or phone identity (IMSI declined).

=== Owner report (Dec 16, 19:01): Broadcast tab 'Tune selected' on 530 kHz does nothing - option 2 BUILT in 0.60.0 (HackRF floor 0.1 MHz) ===
Cause: HackRF capability is 1-6000 MHz (ReceiverCapabilities.CanTune), so 530-990 kHz AM channels are refused with no clear sign on the Broadcast tab.
Owner choice: option 2 - let the HackRF tune below its rated 1 MHz with a warning.
- Lower the HackRF tuning floor below 1 MHz (check the lowest frequency the bundled libhackrf / firmware accepts, e.g. 0.1 MHz) and mark anything under 1 MHz 'outside HackRF rated range - reduced sensitivity' in the status line, frequency box tooltip and Session log; same note on the Broadcast tab channel list.
- If a channel is still below what the device accepts (or another receiver's limit), Tune shows a clear message instead of doing nothing.
- Keep capture-offset / DC-spike handling working at these low frequencies (capture centre must not go below the device minimum).
- Self-test: CanTune / warning wording for HackRF at 530 kHz and 1000 kHz; RTL-SDR and other receiver limits unchanged.

=== Owner decisions (Dec 16, 19:06): share local broadcast stations on ke8vpc.net - BUILT in 0.60.0 (MRS); website ke8vpc.net commit 0ff9fa3 committed locally, NOT pushed (push only when the owner says) ===
Visibility: members only (like Rail activity). Types: FM, HDTV / ATSC, AM. Quality: strong / fair / weak rating only (from SNR above floor), no raw dB. Rail: stays separate (do NOT move rail onto a shared observations route).
MRS side:
- Broadcast tab 'Heard stations' list, one row per station, filled as the user tunes: FM = frequency + RDS PI-derived US callsign / PS name / PTY / stereo when decoded; ATSC = RF channel + virtual channel + station name from PSIP; AM = frequency + callsign only if the user types it. Rating strong / fair / weak, first / last heard. Saved locally (%LOCALAPPDATA%\MRS), never packaged.
- 'Share selected to ke8vpc.net' button (manual only; nothing automatic). Sends kind, station key, callsign/name fields, rating, last heard, member grid square. No receiver serials, no exact coordinates, no raw dB.
Website side (ke8vpc.net repo; follow CLAUDE.md: no gpims/hub, no deletes, no trackers):
- api.php route for broadcast stations (own route and table, e.g. ?r=broadcast / broadcast_sightings), server-side validation per kind, write scope token like rail; member can delete own entries.
- Members-only page 'Broadcast stations' (nav entry): table by station with grid squares and best rating per grid, kind filter (FM / AM / TV), last heard.
- docs/api.md update; schema bump.
=== 0.60.0 (Dec 16, night): built APRS From/To + Label, POCSAG/FLEX presets, Railroad/Call log dark theme, one Squelch slider, cellular survey graph, HackRF below 1 MHz, Broadcast Heard stations + sharing. Website broadcast page NOT pushed. Still waiting: TX (external radio first), offline map areas, DPU (needs a stronger sample), rail pass-duration option. See HANDOFF-0.60.0.md. ===

=== Owner request (Dec 17, 14:04): Broadcast band scan for FM, AM and HDTV feeding Heard stations - BUILT in 0.61.0 ===
One 'Scan band' button on Broadcast > Heard stations with FM / AM / TV choices, progress, Stop, 'read names' option, 'include unconfirmed' option; returns to the starting frequency; results go into Heard stations only (sharing stays manual via Share).
- FM (HackRF 2 steps at 20 MS/s; RTL-SDR ~9 steps): measure all 100 channels (200 kHz) above the floor; then dwell 5-8 s per candidate (setting) for RDS PI/PS + stereo pilot. Confirmed = RDS or pilot, or well above the floor and not beside a much stronger station; others 'unconfirmed (energy only)'. Guard against images / intermod (HackRF) and HD Radio digital sidebands (+-130-200 kHz) being listed as stations.
- AM (HackRF only; one capture covers 530-1700 kHz): 10 kHz channels above the floor; no names (callsign typed by the user); reduced-sensitivity note below 1 MHz.
- TV (HackRF only; RF 2-36 = 54-88, 174-216, 470-608 MHz, ~15 steps): ATSC 1.0 confirmed by the pilot (309.44 kHz above the lower channel edge, TvBandPlan pilot); full 6 MHz energy without pilot = 'likely ATSC 3.0' (not decodable). Optional name read: run the TV decoder 15-30 s per confirmed channel for service names (needs the TV runtime).
- RTL-SDR: FM only (no 6 MHz TV capture, AM needs direct sampling).
- Reuse: cellular survey stepping / median slices, Heard stations Observe, LiveTune; ratings strong / fair / weak.

=== Owner report (Dec 17, 14:08): Heard stations FM details wrong when the display was set to RDS - FIXED in source (ships with the next build) ===
Heard stations now always use US RBDS for programme type and callsign, independent of the RDS / RBDS display choice; the raw PTY code and stereo flag are saved so existing entries are corrected on load (and on the next hearing). Station names (PS) were never affected.
=== 0.61.0 (Dec 17): built Receiver overload warning, Broadcast band scan (FM / AM / HDTV), RBDS fix for heard stations; website Broadcast stations page pushed live with this release (owner instruction). Band scan not yet run live on hardware (owner testing). ===

=== Owner request (Dec 18, 20:51): Select all for shareable rows + verify re-share never duplicates - BUILT in 0.62.0 (Sharing tab still planned) ===
1. Every grid whose rows can be shared to ke8vpc.net gets a 'Select all' button (and Ctrl+A works): Railroad Movements / units (HOT, EOT), Broadcast Heard stations, and any future shareable list. Share then sends the whole list in batches of 200 (website per-request limit) with one combined summary.
2. Re-share must never duplicate. Current server logic already keeps ONE row per member + kind + unit (rail) and per member + kind + tuning (broadcast): resend = 'unchanged', newer = 'updated'. Gaps to close: (a) no UNIQUE index, so two overlapping requests could both INSERT - add unique indexes (user_id, kind, unit) / (user_id, kind, tuning) in a schema bump after removing any existing duplicates (keep newest last_seen), and use insert-or-update; (b) duplicates inside one request are handled sequentially (second = updated / unchanged) - keep and test; (c) MRS side: dedupe selected rows before sending (same kind + unit / tuning once, newest time).
3. Tests: website - share the same items twice and in one request twice, row count unchanged; MRS - Select all + Share sends each item once; summary shows created / updated / unchanged counts.
Note: different members sharing the same unit or station are separate rows by design (the pages group them).

=== Owner decisions (Dec 18, 20:55): Sharing tab - website data manager (APPROVED - PLANNED; no build now) ===
Placement: left sidebar tab 'Sharing' in the empty slot beside Bandplans (row 3, column 2); existing sidebar tabs keep their positions.
Content:
- One section per shareable type: Railroad HOT/EOT, Broadcast stations, Frequency records (Website sync MOVES here from Frequency manager; keep a link/pointer at the old place for one release), future types.
- Local list per type with status Not shared / Shared / Changed since shared; filter by status; Select all / Select none / Select changed; Share selected in batches of 200 with client-side dedupe and one combined created / updated / unchanged summary.
- Website view: 'Mine' (my shared items, Remove from website) and 'Members' (read-only view of other members' shared items: rail units, broadcast stations by grid). Retrieved data never changes local data.
- Status line: connection / token state (shared with Website sync), last share and last retrieve times.
- Railroad and Heard stations keep their Share buttons as shortcuts using the same code (and the Select all item above).
Website additions (ke8vpc.net; push only when the owner says): GET ?r=rail and GET ?r=broadcast (scope=mine|members, paged, token auth, members only, grid squares only), DELETE own rows by id/key; UNIQUE indexes + insert-or-update so re-share never duplicates (see the Dec 18 20:51 item); docs/api.md.
Privacy unchanged: no receiver details, no exact positions, no raw levels; members-only.

=== Owner note (Dec 19, 07:25): location identifier on railroad observations, e.g. 'CSX MP 118.1' or other systems (IDEA - design to settle; not scheduled) ===
Draft (Claude):
- Rail location profiles: railroad (reporting mark, e.g. CSX, NS, RJCW), subdivision / line (free text), milepost (decimal) and an optional label ('home station', 'Fox Hunt site'). Pick the active profile on the Railroad tab; each pass records the profile at that time, so history keeps the right place. Several profiles for home / mobile.
- Other systems: free-text location field for railroads that use station numbers or valuation stations instead of mileposts.
- Optional helper: suggest the nearest grade crossing (railroad, subdivision, milepost) from the public FRA Grade Crossing Inventory around a GPS fix or typed position, downloaded per user area like the offline-map plan; never bundled.
- Units table / Call log gain a Location column; CSV export includes it.
- Sharing to ke8vpc.net: OPEN QUESTION for the owner - a milepost near the receiving station is more precise than the grid square shared today, so default would keep it local unless the owner chooses to share railroad + subdivision only, or the full milepost.

=== Owner note (Dec 19, 08:11): railroad location wording + defect detector audio (IDEA - later; not scheduled) ===
- Wording: show locations as 'observed near <railroad> MP <x>' (owner): a receiver hears trains and detectors miles away, so the location is approximate, never 'at'.
- Later: defect (hot-box / dragging-equipment) detector audio. Owner hears 2 detectors about 20 miles apart. Detectors speak on the railroad road channel after each train: railroad, milepost, track, 'no defects' or the defect, axle count, often speed and temperature. Idea: record each announcement (VOX recorder already exists), transcribe it (optional speech-to-text, local), parse milepost / axles / speed / defects, and attach it to the HOT / EOT pass heard around the same time -> gives the train a real 'passed detector MP x' location, direction (order of the two detectors) and length (axles). Keep audio and transcripts local; sharing rules as the rail location item. Needs: the detectors' frequency (owner), sample recordings, and a transcription engine choice.
- Owner (Dec 19, 08:46): some detectors also announce themselves when the first car arrives: a beep, then 'CSX milepost xxx.xx'. Use it: arrival announcement = train reaching the detector (start time), the full report after the train = end time; arrival-to-report gives the passing duration (with axle count -> rough speed / length check). Detect the beep as a trigger (tone detector, like Tone Sentry / paging tones) so the short arrival message is never missed by VOX.
- Owner (Dec 19, 08:47): the beep is very short, basically a roger beep at the start of the transmission, and easy to miss. Revised trigger: do NOT depend on the beep. Trigger on the carrier (RF gate opening on the detector channel) and keep a rolling audio pre-roll (about 1-2 s) so recording starts before the gate opens and the beep and first words are always kept. Classify by the transcript (arrival = short 'CSX milepost x' message; report = long message with axles / defects); the beep is only an optional extra cue. Live-SDR auto I/Q trigger with pre-roll can also capture it for later decoding.

=== Owner note (Dec 19, 16:10): alert sounds must not depend on Windows system sounds - BUILT in 0.62.0 ===
Today Alerts.cs plays Windows SystemSounds, which are silent when the owner keeps system sounds off. Change:
- MRS plays its own alert tones (generated in code: chime, two-tone, beep, urgent; no Windows sound scheme) through the MRS audio output device (same NAudio output as receiver audio, mixed over it), with its own Alert volume slider and Test button in Call log > Alert sound. Choices: Chime / Two-tone / Beep / Urgent / Off (visual only).
- Internal visual notification as well: an in-app alert banner (talkgroup / radio / rail unit, time, click to jump to the row), shown for ~10 s and listed in an Alerts history; optional taskbar flash when MRS is not in front.
- Keep rate limits (AlertDue) and per-item Alert ticks; migrate existing AlertSettings (old Windows sound names map to the nearest internal tone).
- Tests: tone generation, volume scaling, Off = no audio but banner shown, settings migration.
=== 0.62.0 (Dec 19): built internal alert tones + banner, Select all, batched no-duplicate sharing; website schema 21 (unique per member and item) pushed with this release. Still planned: Sharing tab, TX, offline maps, rail location / detector audio ideas, DPU. ===
- Owner (Dec 19, 18:58): 0.62.0 internal alert tones VERIFIED live.

=== Owner request (Dec 19, 19:07): AAR railroad channel select + Tune on the Railroad tab - BUILT in 0.63.0 (generated list in RailChannels.cs, not a CSV) ===
- Preset bar on Railroad (same control as POCSAG / FLEX: list + Tune + Edit presets) from a new bandplans/reference/railroad/channels.csv: AAR channels 07-97 (161.565 MHz = AAR 97, 15 kHz steps down to 160.215 = AAR 07; verify each against the AAR / FCC Part 90 railroad table during the build and cite the source per row), plus the telemetry channels already used (HOT 452.9375, EOT 457.9375, DPU 452.925 / 457.925) and NFM 12.5 kHz default (railroads are narrowband).
- Labels show 'AAR nn - 160.xxx MHz' and the role where known (road / dispatcher / yard / detector are railroad-specific: the owner tags his local road and detector channels with Edit presets; tags kept local).
- Owner layout (Dec 19, 19:10): KEEP the 'Tune HOT' / 'Tune EOT' buttons, made smaller by dropping the frequency from the text (frequency moves to the tooltip); the AAR channel drop-down + Tune sits to the right of them on the same row. HOT <-> EOT auto rotation unchanged. The list then holds AAR 07-97 and DPU (HOT / EOT stay on their buttons).
- Ties in with the defect-detector idea: the detector channel picked here becomes the channel for detector recording.

=== Owner request (Dec 20, 06:59): railroad auto-tracking timing - items 1-2 BUILT in 0.63.0 (item 3 dropped) ===
1. EOT -> HOT return after 5 min without EOT (was 10), as a setting (1-15 min) on the Railroad tab. Evidence (night of Dec 19-20): trains' EOT reports ran 6-12 min; 54778's last EOT 05:59, then EOT-only 54011 at 06:13 - a 5 min return would have been back on HOT by 06:04 and likely caught 54011's HOT.
2. HOT dwell: after the first valid HOT frame stay on HOT a few seconds (setting 0-10 s, default 5) to catch repeats or a second train's HOT, then switch. Not 'wait for 3 HOT frames': history shows ~1.2 HOT frames per pass (30 frames / 25 passes; only 2 passes had 3+), so a frame count would often never switch.
3. DROPPED by owner (Dec 20, 07:02): no mismatch flag - a missing HOT or EOT is usually the receiver not listening on that channel at the time, not something about the train, so flagging it would mislead. The existing Type column (HOT / EOT / HOT+EOT) stays as the plain record.
(Long term still: HackRF single-capture HOT+EOT so neither channel is missed.)
=== 0.63.0 (Dec 20): built rail HOT wait 5 s / EOT return 5 min and the AAR channel list. Still planned: Sharing tab, TX, offline maps, rail location + detector audio ideas, DPU. ===
