# IDs: talkgroups and radios per system

**Commercial > IDs** lists every talkgroup and radio ID that M.R.S. has decoded, grouped by system.

## What is recorded
- Sources: validated DMR, Capacity Plus, Connect Plus and Tier III voice and grants, LTR groups (area-home-group), and P25 grants. This covers the DMR / LTR decoder, LCN discovery and P25. NXDN unit and group IDs are not exposed by the decoder yet.
- Noisy or failed decodes are never recorded.
- **System name:** the saved site scope of the frequency, without the site, because talkgroups and radios are system-wide. For example, *DMR · DMR Tier III · Network 5* or *DMR · Capacity Plus · CC 7 group (unverified)*.
  - A frequency that isn't saved yet uses the decoded type and color code.
  - P25 uses WACN-system, or the NAC until those are known.
- **For each ID:** count, first and last heard, recent frequencies, and *Related* (which talkgroups a radio uses, or who a private call was with).

## Naming them
Type straight into **Alias**, **Tags**, **Confidence** (for example *Known* or *Guess*) and **Notes**. Changes save within a few seconds. Aliases appear in:
- LCN discovery evidence;
- DMR trunk following call status and history, when the profile has no label of its own;
- remote control results.

## Import and export
- **Import CSV / Export CSV** use these columns: system, kind, id, alias, tags, notes, confidence, first_seen, last_seen, count, frequencies, related.
- CSV import is for exchanging names and tags only:
  - The whole file is checked first, and a bad record imports nothing.
  - Blank fields never erase anything.
  - Where the file disagrees with a name you already have, MRS lists the differences and asks: use the file's values, keep yours, or cancel.
  - Notes with line breaks, commas and quotes are supported.
  - Counts and history are never changed by CSV import, so importing the same file twice is harmless.
- **Backup all / Restore backup** save and restore everything, including counts, history and related IDs. Restore replaces the whole list after saving your current one as `ids.before-restore-<time>.json`.
- **Import DSD+ groups / radios** reads `DSDPlus.groups` and `DSDPlus.radios`.
  - Choose a System first to import into it. Otherwise each DSD+ network becomes its own system, named like *P25 · DSD+ net 0*.
  - Existing aliases are never overwritten.

## Privacy
The list is stored in `%LOCALAPPDATA%\MRS\ids.json` on this PC only. It is never included in packages, discovery sharing or website sync. Radio IDs can identify people, so take care when exporting.

## Talkgroup names (0.55.3)
The IDs list is the one place for talkgroup and radio names. Names typed in P25 or Commercial > Talkgroups, or in the P25 activity table, are saved here; names added here appear in those tables. Older talkgroup labels were copied in once without replacing any IDs-list name. Shared names stay suggestions only.
