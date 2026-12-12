# M.R.S. 0.55.2 - IDs list, remote sweep / P25 / library add, Cap+ fix

December 11, 2026. Private, unsigned test build. It carries everything in 0.55.1, plus the changes below.

## New since 0.55.1

- **IDs list (Commercial > IDs).** Every talkgroup and radio ID decoded on DMR, Cap+, Con+, Tier III, LTR and P25 is recorded per system, with count, last heard, frequencies and related IDs.
  - Type an alias, tags, notes or confidence straight into the table.
  - Aliases show up in LCN discovery evidence and DMR trunk-following call status, and through remote control.
  - CSV import/export, and **Import DSD+ groups / radios**, so your old DSDPlus.groups aliases come across.
  - The list stays on your PC only. It is never shared, synced or packaged.
- **Capacity Plus rest self-ID fixed.** A repeater now counts as identified only when it keeps reporting the same rest LSN for 15+ seconds (5+ reports) with no voice on it.
  - A report naming a repeater already mapped elsewhere now means "the rest is there", and discovery jumps to it.
  - Older single-report evidence from test5 / 0.55.1 is discarded when the site loads.
- **New remote commands.** See Help > remote-control.
  - `/sweep/start` and `/sweep`: MRS steps the receiver across a band itself and lists active carriers, marked as already saved or NEW. No snapshot files are written.
  - `/p25`: what the P25 decoder sees (NAC, WACN-system, RFSS, site, grants), plus the talkgroup history.
  - `/library/add`: save a new find without closing MRS. Undo removes it.
  - `/ids` and `/ids/label`: read and name talkgroups and radios.

## Field checks for this build

1. Open **Commercial > IDs** after some DMR or P25 listening. Talkgroups and radios should appear. Rename one and check it sticks after a restart.
2. Import `C:\OLD\DSDPlus1p101\DSDPlus.groups`. Choose a system first if you want them filed under, for example, a MARCS system.
3. Ask Claude to run CC 7 discovery again. Repeaters should be identified only after the rest has sat on them for 15+ s.
4. Ask Claude for a sweep (for example 150-174 MHz) and a P25 check.

## Not in this build

- NXDN unit and group IDs. The decoder does not expose them yet.
- Monitor system view, activity map, FCC tab, window position memory, wider filters, PPM auto-calibration.
- Code signing.

Extract into a new folder and keep 0.55.1 for rollback. Synthetic and loopback tests only.
