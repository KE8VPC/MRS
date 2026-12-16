# M.R.S. 0.59.0: alert sounds, rail brake/stop markers, rtl_433 update, APRS passcode

Portable evaluation release built by Claude from the active outputs/MRS source tree. It covers the owner's Dec 16 notes.

## Alert sounds (new)
- **IDs:** tick **Alert** on a talkgroup or radio row. When a call on that talkgroup, or from that radio, appears in the Call log, MRS plays the alert sound, logs "Alert: ..." and highlights the call line in amber. One alert per call line.
- **Railroad:** tick **Alert** on a unit in Units heard to be alerted when that unit starts a new pass (comes back). **Alert on every new train** does this for every unit. Units already in the history do not alert when MRS starts. The rail status line shows the alert for a minute.
- **Sound:** pick Chime, Exclamation, Beep, Critical stop or Off (log only) in **Call log > Alert sound**; **Test** plays it. Uses the Windows sounds.

## Railroad units table
- **Count column removed.** The number of frames heard is in the row's tooltip.
- **psig:** shows the latest reading, plus the low for this pass when the pressure dropped, e.g. `86 (low 71)`.
  - **Amber:** the brakes were applied this pass (rear pressure fell 5 psi or more).
  - **Red:** the pressure fell below 50 psi this pass. This is a possible emergency application or air loss, but a deliberate emergency stop also shows red.
  - Thresholds come from 49 CFR 232. Readings are only accurate to +/-3 psi, and MRS hears only some frames, so these are hints, not alarms.
- **Moving:** amber with a dot (e.g. `yes ●`) if the EOT reported "not moving" at any point during the pass. A parked train also shows amber.
- Both reset when a new pass starts. Units saved before 0.59.0 fill in on their next pass.

## Other changes
- **APRS-IS / aprs.fi:** the passcode is now remembered for your Windows user, encrypted the same way as the website token. It is never written to the settings file. Reporting still starts off each launch.
- **rtl_433 updated:** the sensors and meters decoder moves to the upstream build of Dec 13, 2026 (was Oct 20).
  - It adds 15 decoders, including the Baylan UM1 water meter.
  - The meter decoder numbers MRS uses are unchanged.
  - The M.R.S. fix that reads I/Q from stdin in binary mode is kept and was tested.

## Checked, not changed
- **Website sync, live with your account:** the token check, pull and an upload preview (dry run) all worked against ke8vpc.net, and nothing was saved. The local store shows 604 linked records from earlier uploads, so two-way sync is working.
- **FM/RDS and HDTV:** the automated RDS, TV and band plan checks pass. No live check this time, because both receivers were busy and remote control was off. See Evaluate.

## Evaluate
1. Tick Alert on TG 5505 (or a radio) in IDs while following P25. You should hear the chime, see an amber line in Call log and an "Alert:" line in the log.
2. Railroad: tick Alert on a unit, or "Alert on every new train", and wait for the next train. Check that psig and Moving turn amber when it brakes or stops.
3. APRS: enable APRS-IS once with your passcode, restart MRS and check that the passcode box is filled in.
4. FM/RDS: tune a local FM station (WFM) and check that the PS name and RadioText appear. HDTV: open the TV channel list on a capture of a local RF channel.

## Boundaries
Receive only. No private library, I/Q, unit history, IDs, call log, alert settings, passcodes, credentials or receiver serial numbers are included in the package. Unsigned evaluation package. Automated tests do not establish live RF performance.
