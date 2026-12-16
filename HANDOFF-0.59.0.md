# Handoff: 0.59.0 (Claude, Dec 16 2026)

User notes: UPDATE-0.59.0.md. Owner notes: PLAN-NEXT-ROUND.md, "Owner notes (Dec 16)" sections.

## Commits (on top of 0.58.0)
- `7b06a87` + `c131020` rtl_433 -> upstream 9abb1f4 (2026-12-13) with the stdin binary-mode patch (same 7-line change as before), cross-compiled with x86_64-w64-mingw32-gcc 13, stripped, static. SOURCE-AND-BUILD.txt, SHA256.json, About entry and the corresponding source zip updated. The previous exe and source zip are kept in work/rtl433-406f9a3-previous. Checks: -V, -R help names for every decoder number M.R.S. uses, binary stdin copy test (0x1A/CR/LF) byte-identical.
- `555ba53` RailUnitEntry PassMaxPsig/PassMinPsig/PassStopped/Alert (reset per pass in RailUnits.Touch); RailBoard colored cells (DataTrigger on PsigLevel/MovingLevel), Count column removed, Alert template column, CheckRailAlerts (primed on first tick so history never alerts). Alerts.cs: AlertSettings in dataFolder/alerts.json, SystemSounds, per-key rate limit (AlertDue). IdEntry.Alert + IDs Alert column; CallLog alerts once per line (CallRow.Alerted, amber row).
- `18ed11d` APRS-IS passcode saved with WebsiteCredentials (DPAPI CurrentUser) to dataFolder/aprs-passcode.bin; not in diagnostic workspaces.
- Release commit: version, notes, plan.

## Checks
Self-test 2541 PASS / 0 FAIL (AlertTests new); ui and receive-modes smokes in dev; release publish runs self-test + 7 smokes.
Live website sync (owner's real token, Dec 16): me 200 (write scope, 391 records), changes 200, push dry-run "created" with records unchanged afterwards. Local store: initial scan complete, 604 bindings.

## Not done / watch
- FM/RDS and HDTV: only the automated checks (RdsTests, TvTests, TvBandPlanTests). No live check (receivers busy; remote control off).
- Package guard now also refuses alerts.json, aprs-passcode.bin, rail-units.json and calls-*.csv.
- The Alert checkbox in IDs saves on click (book.Touched); the rail Alert saves through RailUnits.NotesEdited.
