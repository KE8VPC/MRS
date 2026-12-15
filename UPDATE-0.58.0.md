# M.R.S. 0.58.0: Railroad rework, auto tracking, radio/talkgroup tracking and call log

Portable evaluation release built by Claude from the active outputs/MRS source tree. It covers the owner's Dec 15 notes and the rail sharing button for ke8vpc.net.

## Railroad tab
- **Units heard** replaces the Movements list: one row per HOT or EOT unit, with Unit #, Type (HOT, EOT or HOT+EOT), Count (frames heard), Passes (a new pass starts after 10 minutes without that unit), Days seen, First and Last seen (local) and Last UTC. psig and Moving fill in when EOT is monitored.
  - The list is **kept between sessions** (`%LOCALAPPDATA%\MRS\rail-units.json`). Replays are not added.
  - **Notes are yours.** Click the Notes cell of a unit and type (manifest information, cars, which spur...). The note stays with the unit on every pass.
  - **Frequent fliers:** click a column header to sort. Sorting by Passes or Days shows units that keep coming back; the range box limits the list to the last 24 hours, 7 days or 30 days.
- **Auto HOT -> EOT** (one receiver): tick it after Decode HOT / EOT. MRS waits on HOT 452.9375; when a HOT decodes it switches to EOT 457.9375, stays while EOT is heard, and returns to HOT after the set minutes (default 10) with no EOT. The optional **DPU step** listens on a DPU channel (default 452.925, 30 s) between HOT and EOT. It is listen-only until a DPU decoder exists. Pressing Tune HOT / Tune EOT, retuning elsewhere or stopping live reception turns auto off; the status line says why.
- **Share selected to ke8vpc.net** (under the units list): select units and press it. Only the unit ID, HOT/EOT and the last-observed time are sent; the website adds your grid square. Uses your Website sync connection (write token). The website page goes live separately.
- Removed the "Decoder status and help" box. Protocol and Validation columns are wider. HOT lines are shorter ("HOT -> EOT 53194 · copies agree 64/64 · check unverified · no EOT reply yet"); header/command bits show only when unusual. The failed sync count moved from the status line to its tooltip.

## Radio IDs and talkgroups (Commercial > IDs)
- **Last TG** column on radio rows: the talkgroup the radio was last heard on, with its alias and time, e.g. "LACP (5505) 16:42".
- **Related** now lists each talkgroup with alias and last-heard time, newest first.
- **Select a talkgroup row** to see every radio heard on it, newest first, with how many times.
- **Naming a radio** starts from the alias of the talkgroup it uses most (e.g. "LACP "), so "Unit 10" becomes "LACP Unit 10" and is not confused with another agency's unit 10. Escape keeps it blank.
- History before 0.58.0 has no times; times build up from now on.

## Call log (Commercial > Call log, new last sub-tab)
- Unitrunker-style scrolling list, one line per call: time, last, talkgroup (alias), radio ID (alias), MHz, slot, encrypted, count, protocol, system. Newest on top. Repeated grants and voice frames of one call update the same line.
- Sources: validated P25 grants and DMR / Capacity Plus voice. Filter box, Pause view, Clear view, Open log folder.
- Each new call is added to `call-log\calls-<date>.csv` in the data folder. It stays on this PC (radio IDs can identify people).

## Evaluate
1. Railroad: Decode HOT / EOT on HOT, wait for a train, check the units list, type a note, restart MRS and check the note is still there. Sort by Passes.
2. Auto: tick Auto HOT -> EOT with EOT minutes 10. After a HOT, MRS should be on EOT; after 10 min with no EOT it should return to HOT.
3. IDs: follow P25 Site 22; select TG 5505 and check the radios panel; name a radio.
4. Call log: watch calls appear while following P25 and Cap+ CC 6; open the CSV.

## Still queued
- DPU decoder (waiting for a stronger sample). HackRF one-capture HOT+EOT decoding (no switching).
- DMR "Stop / return" click issue from the Dec 14 live test.
- Other decoders sharing to ke8vpc.net (plan idea).

## Boundaries
Receive only. No private library, I/Q, unit history, IDs, call log, credentials or receiver serial numbers are included in the package. Unsigned evaluation package; not published to GitHub. Automated tests do not establish live RF performance.
