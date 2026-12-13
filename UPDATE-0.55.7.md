# M.R.S. 0.55.7 - LCN discovery: carrier matching, suggestions, smarter test order

December 12, 2026. Private, unsigned test build. It carries everything in 0.55.6, plus the changes below.

## New
- **Carrier key-up matching.** While discovery sits on the control channel, M.R.S. watches every candidate frequency inside the capture. On a RAS site, when exactly one candidate keys up within about 1.5 s of a repeated grant, that counts as evidence for the LCN, and that frequency is tested first. Separate calls matched this way count toward passing. Two carriers keying at once, or a carrier that was already up before the grant, give no evidence.
- **Suggest frequency for selected LCN...** Your pick is tested first at that LCN's next assignment. It is used once and never counts as evidence. Remote: `POST /lcn/suggest`.
- **"Watching:" status line** under the LCN table. It lists the candidates in the capture with KEYED marks, the ones out of range, and your suggestions waiting. Remote: `GET /lcn/carriers`.
- **Smarter test order.** Least-tested first (round robin when the counts are equal), recently active carriers first among equals, frequencies already passed for another LCN skipped, and frequencies silent 3 or more times sent to the back.
- **Tier III channel-plan prediction.** Once two channels pass on one linear plan, the predicted frequency for another LCN is tested first. A prediction only steers; it is never evidence.
- On RAS sites, a quiet gap of more than 10 s starts a new call for the same LCN and slot.

## Research tool
- `--dmr-iq-timeline <file> <MHz>` decodes any channel inside a recording, with time offsets.
