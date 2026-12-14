# Name decision: RF Atlas

Decided December 13, 2026 by the station owner (KE8VPC). Documentation only: no code, file, folder or package names have changed yet. The rename itself is scheduled for a later build round, after the current fix work, and waits for an explicit build instruction.

## New name

**RF Atlas**, replacing M.R.S. (Mike's Radio Software).

Acronym: **A**cquire · **T**rack · **L**isten · **A**nalyze · **S**end

- Acquire: finding and pulling in signals through scanning, activity/folder scans, discovery and I/Q or triggered recording.
- Track: trunk following, DMR LCN discovery and site maps, Fox Hunt, and future satellite tracking.
- Listen: the receiver, audio and multiple receiver workspaces.
- Analyze: decoders and signal identification (reference library, band plans, tones, IDs, trunk identification).
- Send: guarded amateur transmit (FT8/FT4/WSPR, APRS) and future TX modes.

One-line description: a Windows SDR workbench for finding, identifying, decoding and mapping radio signals, with guarded amateur transmit.

## Why

- "MRS" reads as the title "Mrs." and is hard to search for; "Mike's Radio Software" no longer describes the program.
- "Atlas" fits the frequency/reference library and the system maps that discovery builds. It also nods to the Mercury-Atlas rocket (John Glenn, Ohio) as a quiet space tie alongside the lunar theme.

## Rejected options

- Radio Signal Atlas (shortens to RSA, the encryption standard and company).
- RF Command (RFC = Request for Comments; RFCOM is close to Bluetooth RFCOMM).
- Listening Post (implies receive-only; TX exists).
- Ground Station (an existing open-source SDR satellite project is called Ground Station). Atlas Ground Station (ATLAS Space Operations sells ground-station software).
- ATLAS letter variants that dropped Track or left transmit out.

## Conflict check (Dec 13, 2026)

Web searches for "RF Atlas" and "RFAtlas"/"rf-atlas" with SDR, ham, scanner, spectrum, GitHub and app terms found no radio software using the name. This was a web search, not a trademark search.

## Rename scope for the later build round (not started)

Executable and window titles, About/Help text, the `%LOCALAPPDATA%\MRS` data folder (needs a one-time migration that keeps the library, LCN discovery progress, settings and remote-control token), the `.mrsiq` I/Q format (keep reading old files), remote-control docs, build/package scripts and zip names, tests, and the KE8VPC website/frequency API sync (coordinate both sides). Avoid `.rfa` as a file extension (used by Autodesk Revit family files).
