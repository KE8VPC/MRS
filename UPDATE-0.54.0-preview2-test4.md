# M.R.S. 0.54.0-preview2-test4 - two-receiver LCN discovery and follow-ups

December 8, 2026. Private, unsigned test build. It is not a public release. It carries everything in test3, plus the changes below.

## New since test3

- **DMR LCN discovery can use a second receiver (Camping receiver)** (c04ae73). Open a second receiver with Add receiver, start it, and choose it under Commercial > LCN discovery > Camping receiver.
  - The discovery receiver stays on control/rest and records assignments.
  - The camping receiver waits on one unresolved candidate frequency and matches call starts and ends there to the assignments it just saw.
  - Wide splits, such as 450 and 460 MHz, are fine.
  - P25/DMR trunk following will not take the camping receiver while discovery runs.
  - Single-receiver discovery is unchanged.
- **Decoder setup keeps profile frequencies** (9761a8d). Choosing ADS-B or UAT in Check / setup starts from 1090 / 978 MHz unless the receiver box is within 5 MHz, or a target was sent from Aviation. A "Use receiver frequency instead" button offers the receiver box.
- **Repeated receive overflow** (5e29908). After a second overflow at the same sample rate, M.R.S. stops reconnecting and recommends the next lower supported rate. It never changes the rate on its own.
- **Fox Hunt rate tip** (e1ae763). Starting a narrowband hunt above 2.4 MS/s shows a tip recommending 2.4 MS/s.
- **Stable call-status line** (0ff93de, note 26). P25/DMR call status no longer makes the window jump.
- **Roomier maps** (578e86d, note 27). The Aviation, Fox Hunt and DMR screens give more space to maps and data. Guidance moved to Help buttons and tooltips, and setup rows fold away.

## Field checks for this build

1. **Two-receiver LCN discovery** on a Tier III or Connect Plus site:
   - Choose the second receiver as the Camping receiver.
   - Watch the status line ("camping receiver ... MHz").
   - Check that the rows move to Tentative and then Passed.
   - Note any "unmatched" or "ambiguous" messages.
2. **Decoder setup:** with the receiver on a non-aviation frequency, open Check / setup and choose ADS-B. Expect a 1090 MHz target with the receiver-frequency button.
3. **Overflow:** if 9.6 MS/s overflows, expect one reopen, then the lower-rate advice.
4. **Fox Hunt:** start a narrowband hunt at 9.6 MS/s and expect the 2.4 MS/s tip.
5. **Trunk following:** the call-status line stays put as calls start and end.
6. **Layout:** the maps have more room, Help buttons open the guidance, and folded settings still work.
7. **Earlier items still open:** long ADS-B runs, Tune between workspaces, custom Aviation targets, mesh Tune and FT8 slots.

## Not in this build

- Decoding the talkgroup embedded in DMR voice bursts (late entry). Single-receiver discovery still mostly ends inconclusive for that reason.
- Fox Hunt GPS auto-reconnect, Resume/Import and duplicate detection (note 19a).
- Sensor inspection and export, saved offline map regions, and DPU decoding.
- Code signing. Windows may show "Unknown publisher".

Extract the whole ZIP into a new folder and run MRS.exe. Keep test3 for rollback and back up your station data, because different executable folders share per-user settings and the library. No live RF, GPS or transmitter was operated during validation.
