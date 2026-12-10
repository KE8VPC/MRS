# M.R.S. 0.54.0-preview2-test5 - discovery fixes from the Dec 8-10 field tests

December 10, 2026. Private, unsigned test build. It is not a public release. It carries everything in test4, plus the changes below.

## New since test4

- **RAS-protected sites are recognized** (df2c605). On a Tier III site, if strong control CSBKs all fail CRC while the Short LC decodes, LCN discovery stops with "RAS-protected site ... LCN discovery is unavailable here" instead of hopping between candidates. M.R.S. does not try to defeat RAS. Pressing Start again re-checks the site.
- **Control vs traffic Short LC** (3230dc0). Tier III Short LC now says *C_SYS_Parms (control channel)* or *P_SYS_Parms (traffic channel)*. A control Short LC keeps discovery on the control channel.
- **Radio-style Tier III numbers** (3230dc0). Next to the raw values, the details show "radio-style Net 4 / Site 12", which is how DSD+ and radio programming number them. Saved scopes keep the raw values.
- **Capacity Plus rest self-ID maps repeaters** (df2c605). Rest LSN N heard on a frequency counts as evidence that it is repeater ⌈N/2⌉. Two separate visits, or one visit plus a matched call, mark it Passed. When the rest moves to an LSN that is already mapped, discovery jumps straight there. An unmapped LSN is reported ("Rest moved to LSN 7 ... not yet mapped").
- **Discover LCN map works on group folders** (efcbbc2). If a folder's entries were saved under different site scopes, M.R.S. offers to merge them into one. Undo restores the old scopes. Different decoded networks, sites or system types are refused.
- **Library filing by color code** (2f99a71). New DMR sightings without a decoded network go into folders such as *DMR / Capacity Plus / CC 7 group (unverified)*, instead of one "Unassigned at ... / Unresolved site" folder per frequency.
  - Older entries are refiled in place as they are heard again, without duplicates. Placeholder folders that end up empty are removed.
  - Motorola rest signaling is filed under Capacity Plus.
  - Your own folder names and groupings are kept.
- **Snap: signal center** (a2b2599). This is a new choice in the snap list next to the spectrum. Clicking near a signal above 30 MHz tunes to the measured center of the carrier, rounded to 0.0005 MHz, or 0.00025 MHz at 700/800 MHz. If no carrier is clear, it rounds the click. Saved entries are never changed. Keep the HackRF at 0 ppm and the RTL at its usual +2.

## Field checks for this build

1. **RAS:** start discovery on 451.600 (Net 5 / Site 1). Expect the RAS message within a few seconds and no hopping. Check that Diagnostics shows C_SYS_Parms and the radio-style numbers.
2. **Cap+ CC 7:** run discovery on the CC 7 Radio Hospital folder with the camping receiver. Expect rest self-ID rows for repeaters 1-3, then Passed after a second visit. Watch for "Rest moved to LSN 7/8", which would reveal repeater 4.
3. **Group folder:** use Discover LCN map on a CC group folder and accept the merge prompt.
4. **Filing:** let a new Cap+/DMR signal save. It should land in a "CC n group (unverified)" folder.
5. **Signal center:** choose "Snap: signal center", click a little to the side of a DMR or NFM carrier, and compare the tuned value with the saved entry.

## Not in this build

- Activity map / parallel mode, the Monitor system view, NXDN Type-D discovery, FCC lookup tab, window position memory, wider filters (FT8), PPM auto-calibration and the DSD+ importer. These are planned in PLAN-DSD-PARITY-2026-12-08.md.
- Late-entry (embedded LC) decoding.
- Code signing. Windows may show "Unknown publisher".

Extract the whole ZIP into a new folder and run MRS.exe. Keep test4 for rollback and back up your station data (frequencies.json and lcn-discovery), because executable folders share per-user settings and the library. No live RF, GPS or transmitter was operated during validation.
