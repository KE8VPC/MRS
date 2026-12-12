# M.R.S. 0.55.3 - audit fixes, one place for names, cleanup

December 12, 2026. Private, unsigned test build. It carries everything in 0.55.2, plus the changes below.

## Fixed
- **MRS would not open** when the spectrum was set to its own window. The window now waits until the main window is up.
- **Crashes are logged.** An unexpected error writes crash-<time>.log in your MRS data folder (newest 20 kept). You choose to close normally (your work is saved) or keep running.
- **Helper programs close with MRS**, even after a crash. This covers SDR workers, voice, paging, aviation, HD, TV and the rest.
- **Stopping a receiver can't hang.** If the receiver thread doesn't stop within 5 seconds, MRS logs it and moves on.
- **One failing display or decoder no longer stops the receiver.** The other listeners keep running and the failure is reported once.
- **Damaged settings are kept.** If a settings or layout file can't be read, a `.damaged-<time>` copy is saved before defaults are used.
- **Settings are saved safely.** The file is written in full first, then swapped in, so a crash mid-save can't leave a half-written file.
- **Remote control:** bad remote-control.json values no longer crash startup. At most 8 requests run at once, and slow clients time out.
- **IDs list:** over-long entries are blocked in the editor and kept with a warning, not silently dropped. CSV import checks everything first and is all-or-nothing at the 50,000 limit. Backup/Restore was added. Test runs no longer touch your real list.
- **Background sweeps give way** to discovery, following and voice-pool work.

## Changed
- **The IDs list is the one place for names.** Your existing talkgroup labels were copied in once, and no IDs-list name was replaced. Names typed in P25/Commercial > Talkgroups or the P25 activity table are saved to the IDs list, and IDs names show in those tables. Shared names stay suggestions only; incoming names never overwrite yours.
- **"Receiver: …" beside the clock** shows what controls the receiver right now (manual, LCN discovery, trunk following, scanner, sweep, …). Each change of owner is logged.
- **Channel research tab removed.** Use Commercial > LCN discovery (right-click a site or group folder > Discover LCN map).

## Housekeeping
- Session logs older than 90 days are removed automatically.
- TV > **Remove HDTV runtime (frees disk space)** removes the downloaded ATSC runtime. It reinstalls on demand.
- Smoke tests keep map tiles in a temp folder.

## Not in this build
- Readability cleanup and the UI walkthrough (audit part 3) need you at the screen.
- Voice-pool eligibility moving onto the shared receiver-owner rules waits for field testing.
