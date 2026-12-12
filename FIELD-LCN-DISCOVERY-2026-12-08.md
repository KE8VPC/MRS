# DMR LCN discovery field test - Net 5 / Site 1 - December 8, 2026

Claude's findings from the user's first two-dongle test of 0.54.0-preview2-test4. Read this before changing LCN discovery or the DMR CSBK checks.

## Setup used
- Receiver A: HackRF (tried 9.6 MS/s and 2.4 MS/s). Receiver B: generic RTL2832U at 240 kS/s. One antenna, shared.
- Site: DMR Tier III, Network 5, Site 1, color code 0. Control 451.600 MHz. Site folder candidates: 451.088, 451.263, 451.600, 451.700, 451.925, 462.100, 463.500.
- The discovery candidate list first held a stale November 9 list (451.600, 451.925, 461.800, 461.900, 462.300). The user fixed it with Candidate frequencies.

## What happened
- The camping receiver (B) worked as designed. It moved to the next candidate about every 46 s.
- The discovery receiver (A) never reached the Control phase. After each 5 s reacquire window it searched the other frequencies. That made A hop and left B with nothing to match.
- Changing the sample rate made no difference, and the Decode DMR checkbox has no effect: discovery runs its own decoder on raw I/Q.
- In the main DMR panel, A identified the site only from Short LC (`SLC_C_SYS_PARMS`, type 2 = control channel). In the decoder diagnostics (DSD output), every CSBK on both slots showed `CSBK (CRC ERR)`. The RTL (B) showed the same result.

## Offline analysis of the user's I/Q recording
Recording: 20 s, RTL, 451.600 MHz, 240 kS/s, 20 dB gain, PPM 2. Stays local; not in the repo.
- RF quality is good. 675 BS data syncs in 20 s, one per 30 ms on both slots; 584 of them have zero sync bit errors. The carrier is about +190 Hz off. The signal used only a small part of the ADC range at 20 dB, so use about 30 dB next time.
- Slot type: CC 0, data type 3 (CSBK). BPTC(196,96) deinterleave `info[(i*181)%196]` with the matrix starting at bit 1: 86% of Hamming(15,11) rows clean before correction.
- After row correction, 90% of bursts are one of two identical repeating payloads:
  - `99000900F6428700000050E7` (FID 0x00)
  - `99100900F64285000000468C` (FID 0x10 Motorola)
  - Both decode as C_ALOHA (CSBKO 0x19). SysIdent is the Small model with Net 5 and Site 1, matching the Short LC. The partition bits differ (11 vs 01).
- The 16-bit check field does not match DMR CRC-CCITT (poly 0x1021, inverted, mask 0xA5A5). It does not match with any fixed mask either. The two payloads give different residuals (0x661E and 0xCEE3 after the standard inversion). A difference test over all 16-bit polynomials, reflected and not, found no consistent CRC-16 other than one chance match. So this is not a standard CRC with a vendor mask, and not a fixed XOR scramble. FID 0x10 together with Tier III suggests Motorola Capacity Max; this is unconfirmed.
- The 20 s sample has no channel grants, only the two ALOHA messages.

## Consequences
- Standard decoders (MRS and DSD) discard every CSBK on this site, so LCN discovery can never see a grant here. It is not a dongle, gain, splitter or sample-rate problem.
- Proposed next step, not started: a 2-3 minute I/Q recording on 451.600 at a busy time, so grants are present. Then test what the check field depends on, using more message types.
- Alternative, not chosen yet: a mode that trusts BPTC row and column checks plus repetition instead of the CRC. This weakens the evidence rule and needs the user's decision.
- Separate test5 gap, still valid: with a camping receiver, the discovery receiver should stay on control instead of roaming after 12 s without control data.

## Update: DSD+ identifies the check as RAS
DSD+ 1.101 was run on discriminator audio made from the same recording. It labels nearly every CSBK `ECC/RAS` and decodes the Short LC as `SYS_Parms: SysCode=01.0000101.00001` (Small model, Net 5, Site 1). RAS is Motorola's Restricted Access System, which alters the CSBK check with a system key. That matches the analysis above: the payloads are clean, and the check field differs per message.

Decision (Dec 8, written by Claude; superseded Dec 12 by the user): do not try to recover or work around the RAS key. The earlier "record busy traffic and work out the check" step is withdrawn. MRS should detect this case and report it, for example "RAS-protected site; LCN discovery unavailable", rather than retrying forever. Relaxing the CRC rule for RAS sites would bypass the operator's access restriction and remove the integrity check, so it is not planned.

## Update: alternating control and history
- The user remembers this system using two control channels that traded off every other day. His 2019 DSD+ screenshot of the Con+ predecessor shows control on two different channels. Discovery must not assume one fixed control frequency.
- Short LC opcode 2 (C_SYS_Parms) marks a control channel and opcode 3 (P_SYS_Parms) a traffic channel. These are not RAS-protected. M.R.S. currently labels both alike (`DmrShortControl.Parse`); splitting them lets M.R.S. find the live control channel on RAS sites.
- The user's 2019 Connect Plus map (network 341, refinery; CC 1, control 452.875 / 463.4375) shares 451.600 and 451.700 with today's site. Whether they are the same system is NOT established: the neighboring INEOS plant may run its own or a shared system, and the two sites talk to each other at times. Verify before linking them (check whether Con+ 341 is still on its old frequencies; compare talkgroups/radio IDs if voice headers are readable; check FCC licensing). The 2019 LCN map is history only either way.
- Broader plan: `PLAN-DSD-PARITY-2026-12-08.md`.
- Dec 8, ~8:13 PM: the user checked the 2019 Con+ 341 control channels 452.875 and 463.4375; both were silent. The old Con+ system is likely off the air or moved. This does not by itself show that today's Tier III site replaced it.
- FCC ULS check (Dec 8): the only Ohio 451.600 licensee near Lima is KQD567, Lima Refining Company (Cenovus), an active Industrial/Business trunked license (granted Oct 2021, effective Jun 2022) at the refinery's control point. Its 13 repeater frequencies include every frequency seen on today's Net 5 / Site 1, plus 452.175, 452.500 and 464.275, and the 461.800 / 461.900 / 462.300 from the older candidate list. No INEOS license for 451.600 in Ohio. This makes the refinery the licensee of today's site; INEOS may still use it or talk on it, which the license cannot show. The 2019 Con+ 341 control frequencies 452.875 / 463.4375 are not on this license.
- Dec 9, ~6 PM: the user reports 451.600 still active the next day. One day does not rule out alternation (the schedule may be longer than every other day, or this system may not alternate).

## Dec 9 evening: Capacity Plus CC 7 site (non-RAS) and field-verified features
- Net 3 / Site 11 (CC 6) and Net 2 / Site 1 (CC 0) Tier III sites: every CSBK fails CRC, the same RAS pattern as Net 5 / Site 1. All three local Tier III sites are treated as RAS-protected.
- Capacity Plus CC 7 site: channel status decodes cleanly (not RAS). Two-receiver discovery ran with control/rest 463.5995 and Receiver B camping; the rest channel moved 463.5995 -> 452.412 -> 463.5995 and discovery's search followed it. The RTL dropped off USB once (bumped) and was restarted.
- Rest-channel self-identification mapped three repeaters without calls: 452.312 = rest LSN 1 (repeater 1), 452.412 = LSN 3 (repeater 2), 463.5995 = LSN 5 (repeater 3). Status lists LSN 5-8, so repeater 4 (LSN 7-8) exists, frequency unknown.
- First field-verified CW station ID decode during DMR monitoring (Receiver A, 0.54.0-preview2-test4): WPAX587, 20 WPM, 1000 Hz. It is a real active FCC call sign (Radio Hospital Inc, Lima, radio dealer reselling airtime) licensed for 463.325, 463.600 and 464.450, so the decode was correct and 463.5995 is the licensed 463.600 (about 500 Hz measured offset). Repeater 4 is likely 463.325 or 464.450; unverified.
- Second CW ID (partial "WRAW5?0?R", 451.987, CC 6) matched only WRAW500, Radio Hospital Inc (second FRN 0004166633), licensed 451.9875 and 452.300 (+4 VHF). CC 6 Cap+ is Radio Hospital, likely 2 UHF repeaters. That FRN also holds WPQD552 (452.3125, 452.4125 = CC 7 repeaters 1 and 2) and WQUT952 (10 frequencies incl. 451.650, which was already heard as DMR CC 7 and is now the top candidate for CC 7 repeater 4). Partial CW decodes plus license search work well as a research tool.
- Library (user's local data) updated with licensed frequencies, call-sign tags, and research entries; measured values kept as originals.

## Dec 10 evening: test5 field check on 451.600
- DSD+ shows SLC_C_SYS_PARMS Net ID 6 / Site 1.2 / SYS 10A1 / CC 0 with every CSBK CRC ERR. SYS 10A1 = small model, raw net 5, raw site 1, so it is the same site, still on 451.600 (no alternation seen yet).
- 0.54.0-preview2-test5 single-receiver discovery stopped with the RAS-protected message and no hopping; the LCN table stayed empty and progress was retained. The RAS check is field-verified.

## Dec 11 evening: 0.55.1 remote control and single-receiver Cap+ CC 7
- Remote control verified live: status, decode toggles, library search, tune 162.400 (WXJ93 back on air, ~73 dB over floor, on frequency), 3 s I/Q record, LCN start/stop. 401 without token. Every command in the Session log.
- Single-receiver discovery on CC 7: search found the rest on 452.4125 reporting LSN 3 (repeater 2). About a minute later the SAME frequency reported rest LSN 5, then LSN 3 again 26 s later. So Cap+ channel status on a repeater is NOT always a self-ID: a repeater that is not currently rest (hang time / beacon) also sends channel status naming the current rest. The safety net held (rows went to Conflict, nothing passed), but the test5 rule (one status = one self-ID visit) is too loose.
- Fix planned for 0.55.2: count a self-ID only after a sustained run of the same LSN (e.g. 5+ statuses over 15+ s) with no voice LC or other LSN on that frequency in the window; treat a status naming a different, already-mapped LSN as "rest is elsewhere" (jump), not as evidence; rest evidence alone never creates Conflict.

## Dec 12: RAS hint mode (user decision)
The user did not set the Dec 8 rule; it was Claude's call, mislabeled as the user's in the test5 handoff. User, Dec 12: "if we can, we should ... we can decode from control what lcn is being assigned". RAS sites now use repeated, clean-FEC grants as unverified hints; only validated voice LC on the probed carrier creates evidence. The RAS key is still never derived or used (that would be what lets a radio access the system), and nothing is transmitted.
