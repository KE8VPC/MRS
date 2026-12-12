# M.R.S. 0.55.1 - remote control

December 11, 2026. Private, unsigned test build. It is not a public release. This build starts the 0.55 series, and version names are now short: 0.55.1, 0.55.2 and so on. It carries everything in 0.54.0-preview2-test5, plus the change below.

## New since test5

- **Remote control from this PC.** Open **Session log** and check **Allow remote control from this PC**. Claude, or your own scripts, can then:
  - see every receiver's status, frequency, decoders and LCN discovery state;
  - tune a receiver;
  - turn DMR/LTR decode, CW station ID and digital voice on or off;
  - start and stop LCN discovery on a folder, with or without a camping receiver;
  - record I/Q to the `iq` folder next to MRS.exe, with an optional automatic stop;
  - read the session log, diagnostics and discovery rows, and search saved frequencies.

  How it's protected:
  - It is off until you check the box.
  - It listens on 127.0.0.1 only, so the network cannot reach it.
  - Each request needs the token in `%LOCALAPPDATA%\MRS\remote-control.json`.
  - There are no transmit commands, and starting the SDR stays manual.
  - Every command is written to the Session log.
  - Details are in Help > remote-control.
- The Record I/Q button shares its start checks with remote recording, and it now refuses to start a second recording while one is already running.

## Field checks for this build

1. Start MRS and your receivers yourself, then check the box on the Session log tab. The status line should read "Listening on 127.0.0.1:8765".
2. Tell Claude it's on. Claude will read the status, tune, and run a short discovery while you watch the Session log entries.
3. Uncheck the box. Claude's requests should then fail.

## Not in this build

- Starting or selecting SDR hardware remotely, which stays manual for safety.
- The items still planned in PLAN-DSD-PARITY-2026-12-08.md.
- Code signing. Windows may show "Unknown publisher".

Extract into a new folder and keep test5 for rollback. Synthetic and loopback tests only. No live RF was operated during validation.
