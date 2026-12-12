# Codex review for Claude — December 12, 2026

User requested this handoff after Codex reviewed the recent changes. Claude is currently using remote commands for live LCN discovery/testing. **This is documentation only: do not interpret it as a request to interrupt the current test, restart M.R.S., change receivers or settings, clean up live data, rebuild or publish.** Review and schedule follow-ups around the ongoing session with the user.

## Review baseline and evidence

- Active source: outputs/MRS, branch feature/website-sync-0.50, clean at review start; HEAD 1bceb2d64c9bd3024494025b632554a782001ded.
- Reviewed ACTIVE-BASE.md; test4/test5/0.55.1/0.55.2 handoffs and update notes; the December LCN field notes and DSD+ parity plan; relevant discovery, IDs, remote-control, sweep and spectrum-window code since 578e86d.
- Existing outputs/MRS-0.55.2-win-x64.zip matched the handoff: 99,624,598 bytes, SHA256 557A3E6B83BD7612DB466F40DDB075CE938718957CA2333FAB4B5BC79F09B833, built from acb0b56.
- Claude's handoff reports 2,408 passing self-checks and six passing smokes for that build. Codex did not rerun tests or verify live RF behavior. Findings below are source-review findings, not new live reproductions or an exhaustive audit.
- No remote requests, application launches, receiver operations, user-data edits, builds or pushes were performed for this review.

## 1. Current ZIP does not contain the two newest fixes

The matching ZIP predates both:

- 9121e25: deferred separate-spectrum-window ownership/showing until the main window is loaded, addressing the saved-Window-placement launch crash.
- 1bceb2d: guards against diagnostic/smoke workspaces recording synthetic IDs in the real IDs catalog.

These are in source, not in the verified 0.55.2 artifact. Include them in the next user-authorized package and verify the extracted executable, startup with saved separate-window placement, and diagnostic/live ID isolation. This note does not authorize replacing the package during the current test.

The 1bceb2d commit records two synthetic P25 entries from earlier smoke tests. Preventing future writes does not remove existing entries. Codex did not inspect or delete the user's ids.json, so their current presence is unverified. Review only the exact known synthetic entries with a backup and the user's agreement; do not bulk-delete an entire system or real IDs based on this note.

## 2. IDs CSV import can replace annotations and is not complete backup/restore

Source: src/IdsBook.cs, Label (around line 55), ExportCsv/ImportCsv (around lines 60–71).

- ImportCsv passes nonempty alias/tags/notes/confidence directly to Label, which replaces existing nonblank values. There is no conflict preview or fill-missing-only mode. This can erase an existing researched annotation when combining another CSV with the same system/kind/ID.
- ExportCsv includes first/last times, counts, frequencies and related IDs, but ImportCsv reads only identity and annotation fields. Importing into a fresh book does not restore the exported observation history. Existing counts are retained when importing into an existing book; that is different from restoring the CSV's counts.
- Export uses PlanCsv.Write with quoted CSV fields, while import uses File.ReadAllLines and parses each physical line independently. A quoted multiline note cannot round-trip correctly and can be truncated or misparsed.

Suggested follow-up: make annotation merge policy explicit; default to preserving conflicting nonblank annotations and present conflicts for review. Support logical CSV records containing quoted newlines, and define whether CSV is an alias interchange format or a full history backup. If history restoration is supported, define duplicate reconciliation so repeated imports do not inflate counts.

Acceptance ideas: same ID with conflicting aliases; multiline/comma/quoted notes; fresh-book export/import fidelity; repeat imports without count inflation; malformed file rejected or reviewed before partial mutation. The current round-trip test checks aliases, not these cases.

## 3. Running remote sweep is not coordinated with later receiver ownership changes

Source: src/RemoteControlExtra.cs, /sweep/start (around lines 58–64), RunSweep (around lines 70–87); src/MainWindow.xaml.cs LiveTune; src/LcnSurveyControls.cs StartLcnSurvey.

- Starting a sweep correctly refuses active LCN discovery, a camping assignment or trunk following at that moment.
- During the sweep, RunSweep checks receiver-running/replay/closing state and its cancellation token, then repeatedly calls LiveTune. It does not recheck discovery/following/camping ownership before each retune.
- No other source path cancels remoteSweep when a manual Tune or another receiver workflow takes control. A later sweep step can therefore overwrite a manual Tune or stop newly started discovery/following through LiveTune's scanner/trunk interruption path. Mid-dwell retunes can also mix spectrum observations from a different capture into sweep results.

Suggested follow-up: integrate sweep ownership/cancellation with the existing receiver workflows. Either reject competing starts while a sweep owns the receiver or cancel/await the sweep when the user takes over. Recheck the ownership/session generation after awaits and before retuning or accepting spectrum samples. Expose why the sweep stopped.

Acceptance ideas: start a sweep then manual Tune; start following/discovery during a sweep; assign the receiver as a camper; stop/disconnect/close during dwell. Confirm no later stale sweep retune, no stolen camping receiver and no misattributed results. These are proposed isolated tests, not instructions to disrupt the current live discovery session.

## Current-state understanding

Two-receiver camping, RAS diagnostics, Short LC role distinctions, DMR group/scope handling, sustained Cap+ rest evidence, measured-center snap, the IDs catalog and localhost remote commands are present. The compact map and fixed trunk-status work remains in the source. Cap+ mapping still needs field acceptance under the revised evidence rule; the older single-status mappings should not be treated as newly confirmed by this review.

Monitor System, FCC tools, window-position memory, wider filters, PPM auto-calibration and the other unimplemented roadmap work remain plans. Keep this review separate from live acceptance and the current testing log.
