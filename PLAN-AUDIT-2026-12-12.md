# Plan: full system audit, review, code cleanup and UI optimization (user request, Dec 12, 2026)

Status: planned, not started. No code changes or builds until the user says go. Proposed as its own release (0.56.x), so feature work and cleanup are not mixed.

Size today: 327 C# files and about 25,700 lines in src (many are very dense one-liners), plus 107 test and smoke files.

## 1. Audit (read-only first, findings written down before any change)
- **Correctness:** threading (UI vs worker access, locks, dispatcher use), receiver ownership between features (scanner, trunk following, LCN discovery, camping, remote sweep, fleet leases), cancellation and cleanup on stop/close, file writes (atomic saves, damaged-file handling, backups).
- **Safety and privacy:** remote control surface, transmit paths, what can reach packages, discovery sharing and website sync (IDs, routes, library data, credentials, serials).
- **Resources:** CPU at 2.4 / 9.6 MS/s, memory growth over long runs (queues, histories, caches), disk use (I/Q, logs), handle leaks.
- **Tests:** what the 2,400+ checks cover and miss (UI flows, long runs, real-device paths); tests that touch user data (as the Dec 11 IDs smoke did).
- **Dead or duplicate code:** features superseded (for example LCN Channel research vs LCN discovery), unused settings and old migration paths.

## 2. Code cleanup (behavior-preserving, one area per commit)
- Break the densest one-line methods into readable code where they carry logic.
- Shared helpers for repeated patterns: time display (note 4), MHz parsing and formatting, atomic JSON save/load, CSV read/write (quoted newlines; the Codex Dec 12 finding), the receiver-ownership check.
- A single receiver-ownership / "who controls this receiver" service, used by tune, scan, trunk, discovery, camping, sweep and remote control.
- Remove dead code only after confirming it is unused and the user agrees.

## 3. UI optimization
- **Walkthrough first:** the user and Claude go through each workspace with screenshots (remote control can help), listing what is confusing, crowded or never used.
- **Layout:** consistent tab structure, fewer one-off buttons, settings grouped and foldable, help in tooltips and Help buttons (continuing note 27), clear status lines, readable at TV/fullscreen size.
- **Window position memory**, plus the separate-spectrum-window startup fix.
- **Performance:** spectrum/waterfall render cost, grid refresh rates and large tables (IDs, library, history).

## 4. Process
- Claude and Codex audit independently, then compare findings in `REVIEW-AUDIT-*.md`, so the work is not grading itself.
- Findings are ranked (bug, risk, cleanup, polish). The user picks what goes in, then fixes land in small commits with tests.
- Full self-test, all smokes and a field session before release.
