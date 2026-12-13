# Plan: DSD+ parity, then beyond - December 8, 2026

Planning only. Nothing here is claimed or built. Wait for the user's go-ahead before any build.

The user's goal: M.R.S. should do everything his old DSD+ 1.101 + FMP setup did, in one program, and do it better. DSD+ was a research reference only. Do not import or ship the user's DSD+ files; they are library data and stay local.

## What the old DSD+ setup did (from the user's video screenshot of the Lima refinery Con+ site)
- Two FMP receivers: one fed the control decoder (`-rc`), one fed the voice decoder (`-rv`), linked by TCP.
- Channel activity grid: channel, frequency, priority, target, target alias, source, source alias. The control channel was marked; two grids showed the site's two alternating control channels.
- Event log: group calls with talkgroup, radio ID, slot, duration. Radio and group databases grew automatically (thousands of records).
- Status line: protocol, network-site, color code, site name.
- Voice decoder logged each call (site, LCN, frequency, call type, talkgroup, radio ID) and retuned automatically.
- Other DSD+ features: lockouts, hold on call, priority override, per-call wav/mp3, LRRP positions, encrypted-voice mute, decoder fine-tuning runs (`-dr/-dh/-ds/-dd`) scored against a recording, NXDN voice, dPMR, X2-TDMA, ProVoice, D-Star.

## Where M.R.S. stands (keyword search of src on Dec 8; verify before planning work)
- Has: native SDR receivers, multi-receiver control/voice roles, P25 Phase 1 and DMR (Tier III, Connect Plus, Capacity Plus) decode and following, talkgroups and priorities, encryption handling, P25 neighbors, I/Q recording and replay.
- Partial: NXDN (control identities, no voice found); LCN discovery (needs the Dec 8 fixes); Short LC control vs traffic (C/P_SYS_Parms not distinguished).
- Not found: radio ID aliases database, lockouts and hold-on-call, per-call audio files, LRRP, DSD+ file import, dPMR, X2-TDMA, ProVoice, D-Star voice.

## Parity items (suggested order)
1. DMR fixes from the Dec 8 field test: RAS-protected site message; C vs P Short LC so the live control channel is known; alternating control channels; keep the discovery receiver on control while another receiver camps.
2. Site activity grid and event log, per site, with control marked.
3. Automatic radio and talkgroup databases with aliases.
4. Lockouts, hold on call, priority override.
5. Per-call recordings with site/LCN/frequency/talkgroup/radio in the name, playable from the event log.
6. LRRP positions on the existing map.
7. Optional DSD+ importer (.networks, .sites, .frequencies, .groups, .radios) for users migrating.
8. Rarer protocols last.

## Beyond parity (where M.R.S. should be better)
- One window, no FMP, TCP links or virtual audio cables.
- Whole-site capture: watch every site channel at once (activity map / parallel-channel mode), no scan delay.
- Maps that build themselves (LCN discovery on non-RAS sites) and are kept per site with evidence and dates, so they are never lost.
- Plain-language diagnostics: "RAS-protected site", "control moved to X today", "decode quality poor - check gain/offset".
- Live decode-quality scoring and automatic demodulator tuning, replacing DSD+'s manual tuning runs.
- Change detection: alert when a saved site's color code, system type, RAS state or control frequencies change. Example: the user's 2019 Con+ map (CC 1, control 452.875 + 463.4375) and today's Tier III RAS site (CC 0, control 451.600) share frequencies, and only a manual investigation could start to tell whether a system changed or a different system (possibly the neighboring INEOS plant) is in use. That link is still unverified.
- Searchable call history with per-call audio; site busy-hour statistics.
- Optional sync of aliases with the user's website/API (standalone core, optional integration).

## Site inventory and completeness (user idea, Dec 8)
- Track the set of distinct channel numbers the control channel assigns. If grants only ever reference a fixed set (for example 8 channel-slot pairs = 4 RF channels), and every number in that set is mapped to a frequency, mark the site "likely complete". Treat licensed or observed frequencies that never appear in grants as "probably another system".
- Guardrails: completeness is a confidence level, not a fact. Require a long observation window with no new channel numbers, including busy periods, because the highest channels are often used only under load. Never delete or hide the other frequencies; reopen the site automatically if a new channel number appears.
- Count correctly per protocol: grants carry RF channel plus slot, so 8 channel-slot pairs = 4 frequencies; the control/rest channel may or may not also carry voice depending on the system type.
- Seed candidates from FCC license data (licensee, station class, frequency IDs) and from observed activity; split them into systems by on-air identity (color code, Short LC network/site, analog vs DMR).
- RAS sites: grant numbers cannot be read, so completeness there comes from Short LC identity and activity only.

## FCC license data: offline-first (user requirement, Dec 8)
- Never pull FCC data automatically. Users may be in the field with no internet; every feature must work without it.
- A separate "FCC licenses" tab or tool: the user chooses when to look up licenses (by frequency, call sign, licensee or area). Results are saved locally per site with the lookup date and shown as "licensed, unverified on air".
- "Download for offline use": before going to the field, save a regional extract (for example one state or a radius) so lookups work offline later. Show its age.
- Source options to evaluate before building: the FCC's public bulk ULS downloads (large, weekly), the ULS web search, or an optional extract served by the user's own website/API. Do not depend on any one of them.
- License data only seeds candidates. On-air evidence decides what belongs to a site.

## Library cleanup: band-aware frequency rounding (user guidance, Dec 9)
- Measured (observed) frequencies drift by a few hundred Hz. A cleanup tool may round them, but only by band: VHF and UHF (including the 440-470 MHz business band) to the nearest 0.0005 MHz; 700/800 MHz to finer steps (0.00025 MHz). Licenses can be issued on these off-grid values, so never force a 6.25/12.5 kHz grid.
- Never round frequencies computed from a system's own channel plan (P25 band plans, LCN maps) or copied from a license.
- Keep the measured value as the original frequency, and show a preview before changing anything.
- Also plan: auto-group new Capacity Plus rest-channel sightings by color code into one "unverified" group instead of a new "Unassigned at ..." folder per sighting.
- Measure the exact carrier center while decoding: for DMR and P25, use the known sync symbols (the midpoint between the outer deviation levels) averaged over many bursts; for analog FM, the discriminator mean. Expect tens of Hz precision, limited by receiver PPM (1 ppm = 450 Hz at 450 MHz).
- Auto-calibrate PPM from a reference whose exact frequency is known: a decoded P25 control channel (frequency computed from its own band plan) or a licensed repeater. Store PPM per receiver serial and temperature-drift notes.
- When saving a channel, record measured center plus uncertainty and estimated occupied bandwidth (6.25 / 12.5 / 25 kHz); snap to the band step only when the measured center is within the uncertainty of a step.

## Library naming: show what is known (user requirement, Dec 9)
- Never file a channel as just "Unassigned at X / Unresolved site" or "Unidentified system" when anything is known. Name folders and entries from the best available data: protocol, system type, color code, network/site, role (control, rest, traffic), e.g. "Cap+ · CC 7 · Site 1 · Rest 452.3120" inside "Capacity Plus / CC 7 group (unverified)".
- Group new sightings with the same system type and color code into one "(unverified)" group instead of one folder per frequency.
- "Motorola rest signaling" sightings that also decode as Capacity Plus belong with Capacity Plus, not in a separate top-level folder.
- Do not create empty placeholder folders.
- Manual cleanup on Dec 9 (user's local library, backups kept) did this by hand for Capacity Plus, Unidentified system and Motorola rest signaling.
- Grouped sightings must share one site scope automatically, so a group folder can go straight into LCN discovery. Today each "Unassigned at X" sighting gets its own scope and discovery refuses a folder with mixed scopes; the user's CC 7 Cap+ group needed a manual scope edit on Dec 9. Also: when discovery is started on a folder with mixed scopes, offer to merge them instead of refusing.
- Show Tier III network/site both as raw wire values and in radio-programming style (+1), since DSD-family decoders show the +1 form (raw Net 3 / Site 11 = "Net ID 4, Site 1.12").

## Capacity Plus: map from rest-channel self-identification (field result, Dec 9)
- On the user's CC 7 Cap+ site, the channel identification table recorded each frequency's own rest LSN while it was the rest channel: 452.312 = rest LSN 1, 452.412 = rest LSN 3, 463.5995 = rest LSN 5. LSNs are slots (2 per repeater), so this maps repeaters 1, 2, 3 without any voice call. The status block lists LSN 5-8 too, so a 4th repeater (LSN 7-8) exists with an unknown frequency.
- LCN discovery should use this: when the rest channel's status on frequency F says rest LSN N, record F = repeater ceil(N/2) as evidence (strong, but confirm with a second sighting or a call to guard against adjacent-channel bleed). As the rest rotates, every repeater maps itself.
- When the rest moves to a repeater whose frequency is unknown, report "rest moved to LSN 7 (frequency not in candidates)" instead of searching the known list forever.

## Monitor a mapped system (user request, Dec 9)
- Today: "Use passed map for following" feeds DMR trunk following, whose rules are typed text boxes (Allow / Ignore / Hold talkgroup lists) per saved system profile, with labels. Works, but not discoverable or convenient.
- Wanted: a "Monitor system" view opened from a completed (or partly mapped) site. It lists every talkgroup seen on that system with label, call count and last heard, each with an enable/disable checkbox, priority, and hold; plus enable all / disable all and "new talkgroups default on/off". Same view shows the live channel activity grid and event log. Changes apply live and save with the system.
- Back it with the existing TrunkFollowing Allowed/Ignored/Hold/Labels so behaviour stays the same; the checkboxes just write those sets.

## NXDN Type-D (IDAS-style) channel discovery (field find, Dec 10)
- User captured NXDN96 on 464.600 (weak, ~5 dB SNR): RAN 33, RTCH/RDCH with SCCH frames and Type-D messages "Busy Repeater - Area 1; Go to Repeater 18; Home Repeater 8; Channel Update CH 18 TGT 1886". The voice decoder reported "Channel not found in import file": it needs a repeater-number-to-frequency map.
- Same idea as DMR LCN discovery: the home repeater announces its own number (464.600 = repeater 8) and go-to messages name other repeaters; a camping receiver can match the moved call. Add NXDN Type-D to the discovery engine and site inventory, and feed the map to the voice decoder.
- FCC: the only active Ohio trunked license for 464.600 found was WNVD658, Sound Systems Inc. (Bellevue, Sandusky County), one of 8 single-frequency trunked licenses held by that dealer; consistent with a distributed multi-site network but unverified (about 120 km away, matching the weak signal).

## ID fingerprint matching for unknown signals (user idea, Dec 12)
- When an unknown or weak signal decodes validated IDs, score it against saved systems using the IDs list: color code (weak evidence alone), number of distinct matching radio IDs weighted by rarity, talkgroups, timing (same TG active at the same moment = linked/multi-site; alternating = roaming), and DMR BS vs MS sync (radio-sourced bursts).
- Classify the suggestion: repeater input (mobile bursts carrying a system's radios, often +/-5 MHz on UHF), another site of the same system, a roaming radio, or talkaround (mobile bursts with no repeater).
- Only CRC/FEC-valid bursts count; garbled IDs never match. Suggestions only, e.g. "Likely input of CC 6 Radio Hospital (radios 4040, 4076; mobile bursts) - confirm?"; filed into the library only when the user confirms. Never auto-merged.
- Queued for the next batch (user approved Dec 12), after the IDs list (0.55.2).

## Leased systems: businesses by talkgroup (user insight, Dec 12)
- Radio Hospital resells airtime, so one system can carry several businesses, usually one or more talkgroups each.
- IDs list: add a Customer / fleet field for talkgroups; radios inherit a suggested customer from the talkgroups they use (shown as a suggestion until confirmed); radio ID blocks (e.g. 40xx vs 90xx on CC 6 TG 3) shown as a hint, never a conclusion.
- Monitor system view: group talkgroup checkboxes by customer, so a whole business can be followed or muted at once.
- Fingerprint matching: weight radio IDs over talkgroups, and match per customer, since a leased system's talkgroups are shared infrastructure.

## Shared talkgroup names are never definitive (user decision, Dec 12)
- Names shared through bundles or website sync are suggestions, not facts. Corrections may come later from community input.
- Upload: same-system talkgroup names for the selected sites may be included (Codex A4-3 correction), but they are marked with their confidence/source ("local guess", "known") and never as authoritative.
- Download/import: incoming names never overwrite local names. They appear as suggestions (with source, date and, later, how many contributors agree) that the user can accept, and a later correction replaces an earlier suggestion.
- Radio IDs and private notes are never shared (IDs list stays local).
- Not in audit batch 1; schedule with the label-source consolidation (audit M4).

## CTCSS / DCS results must persist for unattended monitoring (user request, Dec 12)
The CTCSS/DCS readout clears when the transmission stops, so after unattended monitoring there is no way to see what tone or code was decoded. Planned: keep a per-frequency history (tone/code, first/last heard, count, last confidence), show the last decoded value beside the live readout until cleared, add it to the session log and frequency entry notes or a column, and expose it through remote /status. Not yet scheduled.

## Per-call recording for DMR and P25 (user question, Dec 12)
Today only automatic VOX/RF-triggered recording exists (MP3, I/Q or both), which cuts clips on activity, not on calls. Planned: when trunk following or digital voice is active, start and end a clip on the call boundaries from the grant and terminator. Name each file and tag it with time, system/site, frequency, slot, talkgroup and radio ID, using IDs-list names when known. Every call is recorded, clear or encrypted (user decision, Dec 12), and marked Clear, Encrypted or Unknown in its tags, the log and the file name. Encrypted calls cannot be played as speech, so they are kept as I/Q and/or the raw voice frames with that mark. M.R.S. does not decrypt them. File names never include private notes. Optional allow/ignore talkgroup filters, plus a call log CSV beside the files. Not yet scheduled.
