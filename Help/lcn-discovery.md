# DMR LCN discovery

Keywords: single receiver two receivers camping receiver LCN discovery scan carrier channel map rest control three calls resume incomplete tentative conflict

## Start

Start a live quadrature SDR. In Frequencies, right-click a single saved DMR site folder and choose **Discover LCN map (single receiver)**. Commercial > LCN discovery opens. The folder must contain one site scope; it is not enough that several unrelated channels share a color code.

Check Control/rest MHz. A saved decoded control/rest role is preferred; otherwise choose the known control frequency from this site's saved candidates. Manual selection remains user-assigned unless decoded role evidence is received. Calls to pass defaults to 3. Candidate frequencies lets you exclude entries without deleting them. Exclusions and progress persist.

Choose Discover or Follow and learn, then Start / resume discovery. Each receiver has its own site research and tuning state. Use Independent receivers; voice-pool receivers and receivers already following another system cannot be taken over. Two independent receivers can investigate two systems. The older Channel research tab still supports passive cross-receiver correlation.

## Two receivers: camping receiver (recommended when you have a second SDR)

With one receiver, discovery leaves control for each test and usually arrives after the call's voice header has gone by, so many attempts end inconclusive. A second receiver avoids that:

1. Open a second receiver window with **Add receiver**, start live reception on it, and leave it as an Independent receiver (not busy following another system).
2. In the discovery receiver, choose it under **Camping receiver**, then press Start / resume discovery.
3. The discovery receiver stays on control/rest and records every assignment (channel number, slot, talkgroup, radio ID and time). The camping receiver waits on one unresolved candidate frequency. When a call starts there, it hears the voice header and matches it to the assignment seen just before; a matching call end also counts.
4. A match needs the same talkgroup, a compatible radio ID and slot, the assignment's color code, and only one channel number fitting at that moment. A call start must follow its assignment within 8 seconds; a call end may come up to 3 minutes later. Anything else is logged and not counted.
5. Camp seconds sets how long it waits on a quiet candidate before moving on (default 45); it stays while a call is active there. Candidates that have passed, and control/rest, are skipped. Frequencies on both sides of a wide split (for example 450 and 460 MHz) are fine, because only the camping receiver retunes.

While it is camping, the second receiver is reserved: P25/DMR trunk following will not assign calls to it, and it cannot start its own discovery or following. Tuning it by hand, stopping it or closing its window stops discovery with progress kept. Evidence, pass rules, conflicts and saved labels work exactly as below.

## What an attempt means

The receiver waits for a validated assignment, remembers carrier/slot/TG and radio ID when supplied, and tests one saved candidate. Hardware tuning must be acknowledged, followed by a settling interval and a fresh raw-I/Q decoder context. It then requires valid group full link control matching the assigned slot, talkgroup, color code and radio ID when both sides supply it. An active frequency by itself proves nothing.

Repeated packets and repeated grants for the same unresolved conversation count once. Separate calls require a matching observed terminator, a complete Cap+ idle transition, or changed TG/source identity on the assigned slot. Wall-clock gaps, restarting, and learning a previously missing source ID do not create another call. This deliberately favors accuracy; an unchanged call identity may stay at 1/3 if no trustworthy ending was received.

Wait for call end defaults on, with a 20-second limit after matching identification; increase End limit s up to 60 seconds when useful. Probe seconds limits an unidentified candidate. Silence, a missed short call or failed decoding is inconclusive. A valid different call is retained as contradictory evidence. Contradiction-only candidates do not block the search, but contradiction on a matching candidate or competing matches holds that mapping for review and removes Passed status.

Three distinct matching calls pass a unique unconflicted mapping by default. Calls to pass is adjustable. Passed means it met the selected evidence rule; it is not independently guaranteed correct. Inspect the selected row's evidence. Stop discovery before rejecting a candidate; rejected evidence remains available for review/export.

## Control and rest recovery

After an identification window, terminator or timeout, return to control/rest and reacquire valid signaling. If it is lost, try the saved candidate frequencies in bounded turns. Ordinary voice is not accepted as control; known foreign network/site, subtype or color code is rejected. Capacity Plus rest is a changing last-observed role, not a permanent control allocation. An advertised rest number in voice LC does not prove that the tuned voice frequency is rest. An unmapped rest number cannot be converted into a frequency by guessing.

During a probe, control messages are missed. Missed assignments and unknown inventory are shown explicitly. Absolute-frequency/MBC messages and new vendor protocols are not added by this feature. No frequency outside the site's selected candidate list is searched.

## RAS-protected sites, control holding and Capacity Plus rest (test5)

- **Control/traffic Short LC.** Tier III Short LC is labeled C_SYS_Parms (control channel) or P_SYS_Parms (traffic channel). A control Short LC keeps discovery on control even when CSBKs cannot be read. Next to the raw NET/SITE values, the details also show radio-style numbering (+1), which matches DSD+ and most radio programming.
- **RAS.** When strong control CSBKs all fail CRC while the Tier III Short LC decodes, the site uses Motorola Restricted Access System (RAS), which changes the CSBK check with the operator's key. Since 0.55.4 discovery keeps going in hint mode: a voice grant is read from the clean, error-corrected payload as an unverified hint, and is used only when the same grant repeats within 3 seconds. The receiver then probes the candidate frequency, and evidence is recorded only from validated voice link control heard there (same talkgroup and color code). The 3-call pass rule is unchanged. M.R.S. never uses or recovers the RAS key, and nothing is transmitted.
- **Rest self-ID.** On Capacity Plus, the rest repeater's channel status names its own LSN. Rest LSN N heard on frequency F counts as evidence that F is repeater ⌈N/2⌉. One visit gives Tentative. A second separate visit, or one visit plus a matched call, gives Passed. The camping receiver collects this too.
- **Rest moves.** When voice LC or rest signaling names a rest LSN whose repeater is already mapped, discovery jumps straight there. If that repeater is not mapped yet, the event list says so.
- **Group folders.** Discover LCN map on a folder whose entries were saved under different provisional site scopes offers to merge them into one scope. A note records the old scope, and Undo restores it. Folders with different decoded networks, sites or system types are refused.

## Saved organization

Update saved labels / status defaults on. Research updates existing exact-frequency entries in the selected site scope; it does not add frequency duplicates. Custom names, notes and positions remain. Candidate labels use LCN ?n, passed labels use LCN n, and decoded/manual control/rest roles remain distinguishable. If later evidence conflicts, survey-owned passed labels are downgraded. A different manually assigned definitive LCN is protected and requires review. Save map to frequencies explicitly applies the current state if automatic library updates are off. Each metadata batch is atomic and can be undone.

The site's folder shows **LCN map incomplete** when an observed carrier remains unresolved, or **All observed carriers mapped — total inventory unknown**. It never guesses the site's full inventory from a quiet listening session. Candidate frequencies with no assignment association remain in Candidate frequencies.

Use passed map for following creates a separate saved DMR profile from passed mappings, with network/site when known, and opens Trunk following. In Follow and learn, passed mappings may be followed during research; Try tentative explicitly permits a matching tentative call. Only matching voice is allowed into the listening path; conflicting identity returns to control. Audio depends on the bundled voice backend and still requires live acceptance.

## Resume and export

Progress, search order, call identities, evidence and settings are written to the receiver's local lcn-discovery directory, one hashed file per site. Opening the receiver again loads the previous site stopped; press Start / resume when ready. A source interruption stops activity and retains research. It never automatically opens hardware after restart. Stop / return to control returns to the last known control/rest if reception is still available. Manual tuning, source changes and closing cancel discovery.

Export evidence saves a full research JSON or a flat evidence CSV. Full local research may contain radio IDs and talkgroups; choose what you share. It is separate from the saved-frequency exchange, which contains applied mapping/status metadata. Malformed or oversized local research is left unchanged. A save or tune failure stops discovery rather than claiming success. Retain backups before manually editing files.

Current conservative boundary: probe color code must match the control assignment source. Sites using different color codes on different carriers can remain unresolved in this preview. This is not evidence that their channels are unrelated.

## Carrier key-up matching and suggestions (0.55.7)
- While discovery sits on the control channel, M.R.S. watches every candidate frequency inside the capture (about plus or minus 1.2 MHz at 2.4 MS/s) for a carrier rising at least 10 dB above its own noise floor. The status line shows "Watching: ..." with KEYED marks.
- On a RAS site, when a repeated grant arrives and exactly one candidate keyed up between 1.5 s before the grant and 1.5 s after it, that is recorded as carrier evidence for the LCN ("carrier key-up" in Evidence), and that frequency is tested first. Two carriers keying together give no evidence. A carrier that was already up before the grant does not count.
- Separate calls matched this way count toward the pass rule, like voice matches. On RAS sites, a quiet gap of more than 10 s starts a new call for the same LCN and slot.
- **Suggest frequency for selected LCN...** (or remote POST /lcn/suggest) makes the next assignment for that LCN test your frequency first. A suggestion is used once and never counts as evidence.
- **Test order:** the least-tested candidate goes first; that is round robin when the counts are equal. Among equals, frequencies that keyed up recently go first. A frequency already passed for another LCN is skipped, and one that was silent 3 or more times for an LCN goes to the back.
- **Channel-plan prediction (Tier III):** once two or more channels pass on one linear plan (base + channel number x step), the predicted frequency for another LCN is tested first. A prediction only steers; it is never evidence.
