# 0.56.0 handoff: Round 1 (Claude, Dec 14 2026)

Codex: this note covers what 0.56.0 changed, where the changes are, and what is still open. Every item is a separate commit on top of c876eca. Each commit message lists the checks that were run.

| Item | Commit | Files |
|---|---|---|
| 1.1 Voice-receiver hold between transmissions | 0d0a4c4 | TrunkRadio.cs (EndTransmission), TrunkAudioTests.cs, TrunkAudioSmoke.cs |
| 1.2 DMR fleet parity | 26c361b | CommercialFleet.cs, ReceiverFleet.cs (FleetReadyCount), TrunkControls.cs, CommercialTrunkControls.cs, DmrFollowingTests.cs |
| 1.3 Trunk setup usability | 457d919 | **new** FleetUsability.cs; ReceiverFleet.cs, CommercialFleet.cs, TrunkControls.cs, CommercialTrunkControls.cs, ReceiverManager.cs, VoiceIdControls.cs, DigitalVoiceControls.cs, Update039Smoke.cs |
| 1.4 HOT decoder | 661aedb | RailDecoder.cs (HotFrame, FeedHot), **new** RailUnits.cs, AdditionalReceiveControls.cs, AdditionalReceiveTests.cs |
| 1.5 EOT correction, fields, movements, counters, 10 kHz filter | e8fb2a8 | RailDecoder.cs (TryCorrect, FlushEot, Accept), RailUnits.cs (RailMovement), AdditionalReceiveControls.cs, AdditionalReceiveTests.cs |
| 1.6 TG label repair | 09a40fa | **new** TrunkLabelRepair.cs, CommercialTrunkControls.cs, DmrFollowingTests.cs |
| Version 0.56.0, notes | (release commit) | MRS.csproj, UPDATE-0.56.0.md, this file, ACTIVE-BASE.md |

## Design points to keep

- **`TrunkRadio.EndTransmission`.** When `ExternalVoice` is set (a fleet voice receiver), a P25 TDU or DMR terminator ends only the transmission and keeps `Model.Active`. Release still has two paths: control grants stop refreshing `Seen` (through `RefreshExternal` from TickFleet/TickDmrFleet) and the hang timer expires, or the maximum timer expires. Single-receiver following ends the call on the terminator, as before.
- **`fleetPaused` and its reason.** Always pause with `PauseFleet(reason)` and resume with `ResumeFleet()`, so that the reason text stays correct. Only the smoke test still sets the field directly.
- **Trunk status notice.** Exceptions from trunk buttons go to `trunkNotice`/`dmrTrunkNotice` for 20 s, as a prefix on the status line. Without this, the 250 ms refresh overwrites them.
- **HOT framing.**
  - Bits are kept in received order, and the unit is `Field(5,17)`.
  - A frame is accepted when the best pair of copies agrees on at least 60/64 bits.
  - The 33 check bits are unsolved, which is why the UI says "check unverified".
  - Several clock phases decode each burst. A pending window of one symbol picks the best agreement and reports it once.
- **EOT correction.**
  - The syndrome table covers every 1–3 bit pattern (41727 entries, verified unique; the code distance is 7).
  - Acceptance rule (`RailDecoder.Accept`): 0–1 bits always; 2–3 bits only if two or more clock phases agree or `KnownUnit` is true (EOT or HOT heard in the last 30 min, from `RailUnits.Known`). On pure noise, false 2–3 bit corrections would otherwise appear a few times an hour.
  - The one-symbol window also prefers the candidate with the fewest corrections.
- **`RailUnits` is static** and shared by all receiver windows, so a HOT receiver and an EOT receiver link up. It is capped at 256 units and 200 movement rows.
- **EOT field names** beyond unit, psig, motion and marker light come from public EOT format descriptions; no code was copied. They are shown raw. The battery charge field read 0 on every unit heard, so it is shown raw rather than as a percentage.
- **The label repair runs once per data folder** (marker `trunk-labels-repair-0560.done`). It only removes DMR-profile labels that are byte-identical to the same profile's labels in the old `trunk-following.json`. It writes a backup and logs every removed label.

## Open / next

- **Owner live test.** Run the P25 and DMR fleets across several push-to-talks, check that Start following outside capture shows its message, and run HOT and EOT on two receivers.
- **HOT research.** The meanings of the check bits and the command field are still open. More daytime clips would help.
- **Show unvalidated.** Failed EOT frames are counted but not listed under Show unvalidated, because most of them are noise.
- **Round 2** is unchanged in PLAN-NEXT-ROUND.md.

## Private data

The test fixtures contain only bit patterns and the EOT/HOT unit numbers that are already in RESEARCH-HOT-2026-12-13.md. No I/Q, MP3, GPX, library data or receiver serials were committed or packaged.
