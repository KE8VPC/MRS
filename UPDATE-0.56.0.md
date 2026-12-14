# M.R.S. 0.56.0: Round 1 (trunk voice hold, trunk usability, HOT decoder, EOT correction)

This is a portable evaluation release built by Claude from the active outputs/MRS source tree. It covers Round 1 of PLAN-NEXT-ROUND.md (items 1.1 to 1.6). It makes no website or API change and does not include the RF Atlas rename.

## Changes

### Trunk following
- **P25 voice receivers (1.1).** A P25 or DMR terminator now ends only that transmission on a dedicated voice receiver. The receiver stays on the assigned channel for the next push-to-talk until one of two things happens: the control receiver stops granting the call, or the hang/maximum timer expires.
  - Before this fix, every unkey ended the lease. The control then re-dispatched the same call in a loop, which caused broken audio and repeated "Assigned" rows.
  - Single-receiver following still ends the call on the terminator, as before.
- **DMR fleet parity (1.2).** DMR voice receivers now match the 0.55.9 P25 behaviour:
  - Matching control grants keep the lease alive.
  - The "Tuned" history row shows the tune time in ms.
  - The status line shows "ready: N" voice receivers.
- **Trunk setup usability (1.3).**
  - Errors from the trunk buttons now stay on the status line for 20 s. One example is "Control/rest is outside capture" when you press Start following; before, the 250 ms refresh overwrote it, so the button seemed to do nothing.
  - Every pause records its reason. The control receiver's status line names each voice receiver in its group that is paused (with the reason), has no SDR running, is on replay, or has its volume at minimum. The Receivers manager shows the pause reason too.
  - "Resume voice pool" on a control receiver also resumes the paused voice receivers in its group.
  - On a Trunk voice receiver, the P25 voice toggle and the digital voice selector now stay off and show an explanation. Turning them on used to stop the assignment. Assigned calls still decode and play on that receiver.
- **TG label repair (1.6).** P25 TG 5505 "lacp" had been copied onto the unnamed Connect Plus (DMR) profile from the old shared trunk file. A one-time repair removes labels that are still exactly that pre-split copy.
  - The DMR file is backed up first as `trunk-following-dmr.json.before-0.56.0`.
  - Each removed label is written to the log.
  - Re-enter LACP for TG 5505 on the P25 Site 22 profile.

### Railroad
- **HOT decoder (1.4).** HOT (452.9375) now has its own framing, worked out from the overnight captures:
  - The frame is a 24-bit sync followed by one 64-bit message sent three times; the decoder takes a majority vote of the three copies.
  - A frame is accepted when two copies agree on at least 60 of the 64 bits. It is labelled "check unverified" because bits 31–63 are not solved yet.
  - The decoder shows the addressed EOT unit (bits 5–21, confirmed on three trains). The header and command bits are shown raw.
  - HOT and EOT are linked by unit ID across all receiver windows. A HOT row shows "no EOT N reply heard yet" or the time EOT N was last heard. An EOT row heard within 10 s of its HOT is marked as a "HOT/EOT exchange".
- **EOT improvements (1.5).**
  - **Error correction.** EOT frames are now error-corrected (BCH, up to 3 bits).
    - Frames with 0–1 bit errors are always accepted.
    - Frames with 2–3 bit errors are accepted only if two clock phases agree, or if the unit was heard (EOT or HOT) in the last 30 minutes. This keeps noise from producing false frames.
    - Corrected rows show "BCH corrected (n bits)".
    - This recovers real reports that MRS dropped before, including the train C tail report for unit 54564.
  - **Full field set.** EOT rows now show the full field set. Battery charge is shown as a raw value: it read 0 on every unit heard, while the main-battery condition bits read 3, so the old percentage was misleading.
  - **Movements log.** The Railroad tab has a new "Movements" expander with one row per EOT unit per pass. It shows the first and last time heard, duration, EOT/HOT frame counts, corrected count, psig range and motion. A HOT whose EOT never answers is labelled as such, not shown as a separate train.
  - **Counters.** The Railroad status line shows counters for valid, corrected, HOT and failed-check frames.
  - **Narrower filter.** "Tune HOT/EOT" now uses a 10 kHz filter, which keeps the 457.925/457.950 neighbours out.

## Evaluate

1. **P25 voice receiver hold (1.1/1.3).** Run the P25 fleet: A on the control channel, B as the voice receiver.
   - During a conversation with several transmissions, B should stay on the talkgroup between unkeys and keep playing audio. The history should show one "Assigned" row, "Transmission end" rows, then a single release.
   - Try Start following with the control channel outside capture: the reason should stay visible.
   - Pause B, then press Resume on A.
2. **DMR fleet.** Repeat on the Cap+ system and check the ready count and tune time.
3. **Railroad.**
   - Decode HOT on one receiver and EOT on another, or replay last night's clips.
   - Check the HOT unit IDs and the EOT "corrected" rows.
   - Open the Movements expander and confirm each train appears as one row.
4. **TG label repair.** Check the log for the TG label repair line, then add LACP to TG 5505 on the P25 profile.

## Still queued
- **Round 2:** channel-grid snapping and migration, CTCSS/DCS memory, the 0.55.8 leftovers, WEFAX scheduled recording, sensors UI, and capture offset for RTL-SDR.
- **HOT research:** the HOT check bits and command meanings are still open.
- **Show unvalidated:** failed EOT frames appear only as a count. They are not listed under Show unvalidated, because most of them are noise.

## Boundaries
- The automated checks use generated signals and real bit patterns from the owner's captures. They do not prove live RF, sustained hardware throughput or fleet performance in the field; an owner live test is next.
- No transmitter was operated. This is receive only, with no IMSI or identity tracking.
- This private ZIP is unsigned. Extract it into a new folder and keep 0.55.9 for rollback.
