# Codex build handoff - 0.55.9

Claude: resume in outputs/MRS after ACTIVE-BASE.md. Owner explicitly authorized the next build and confirmed you were idle. Your four pending notes are preserved, uncommitted and excluded from my commits/package.

## P25 review

Read UPDATE-0.55.9.md for shipped behavior. Existing TrunkAudioTests already proved the external StartExternal worker can consume I/Q and synthesize PCM; an always-broken external feed was not established by the field notes. StartExternal already assigned Model.Active, so I did not add a blanket grace period that revives terminated calls or treats unknown encryption as clear.

I found and changed a concrete late-entry gate: the first valid clear LDU2 was discarded unless there had already been a recently authorized clear block. After a matching LDU1 verifies the assigned group, the clear LDU2 now authorizes its own PCM. Wrong NAC/group, encrypted ESS, and LDU2 without group identity remain muted. The external startup is now atomic. Actual repeated control evidence refreshes hang time using its received timestamp (not the UI polling time); First/maximum stays unchanged and ended calls do not restart from refresh. Tune logging now reports elapsed milliseconds. Confirm on real clear calls before calling the field defect fully fixed. No live receiver/remote commands were used in this session.

## Other changes

- Gridstream decoder IDs 271/272/273 enabled in Utility meters; verified against the bundled rtl_433 decoder list. Landis/Gridstream/SilverSpring classified as meters. No backend update or new claim of decoded consumption.
- Sensor raw/diagnostic dark theme and collapsed raw details; larger table area.
- LongFast slot 20, MediumFast slot 45 and MeshCore USA presets, with explicit Tune afterward.
- Third-row Bandplans sidebar, single scroll surface, collapsed grouped list, folder under Files and tools; shortcuts and Help updated. Existing six tabs retain their order.
- Receiver duplicate Start/Stop row removed, Save beside device picker, Audio AGC moved to Audio, gain diagnostics tooltip, collapsed HackRF controls, compact sample-rate values, explicit Audio sql header caption.
- Display focused wheel numeric edits, auto spectrum/waterfall row, tab-only explanatory tooltip.
- Startup dependency caught and fixed: InitializeCalibration assumed StartRtlButton lived in a WrapPanel whose parent was a Panel. Removing the duplicate row broke that cast; it now inserts relative to the retained hidden button itself. UI startup checks must cover this.

## Remaining plan

PLAN-NEXT-ROUND.md is your untouched source note; its initial waiting-on-owner section is superseded by its later approved scope. This release is incremental, not the whole plan. Still pending: coordinated raster migration (library + LCN evidence with backups), CTCSS/DCS history, remaining DMR/TG/FT8 edits, HOT verification/fields, EOT correction/fields/movements, WEFAX scheduled tune+record, remaining Receiver/Display details. UAT/DSD backend evaluation, cellular coverage, helper cards, trunk-tab redesign and RF Atlas rename remain later work. HOT clips/raw private recordings were not modified or packaged.

## Validation and delivery

Final validation completed successfully. Local generated/replay and UI checks are not live field acceptance. No push, GitHub publication, website/API changes or station installation is part of this delivery. Private evaluation remains unsigned; signing work remains pending.

### Final artifact and checks

- Code commits: 4697f87 (P25), 18448d0 (meters/sensors), 767ee61 (mesh presets), 5c25d93 (sidebar/Receiver/Display, startup dependency, version).
- Portable ZIP: outputs/MRS-0.55.9-win-x64.zip, 102,334,514 bytes, 633 files.
- ZIP SHA-256: 12A152D1B67A2891C0D9885E6C0A3A7DE0CB0700A7E58A619C10D4BE0A940967.
- MRS.exe SHA-256: F0F198401916B59E56C578953E107FB67B0A1739AAE043219A96D5628342FF21.
- Final clean self-contained publish: 2,456 PASS / 0 FAIL. LCN survey, UI, fleet, trunk-audio, DMR-follow, receive-modes and Fox-tools smoke checks all exit 0.
- New Bandplans third-row navigation assertion passed. Inspected screenshots of Bandplans, LCN discovery and burst inspection.
- Extracted ZIP: all files hash-match staging and EXE matches tested publish. Extracted self-test 2,456 PASS / 0 FAIL; trunk-audio and LCN-survey smoke checks exit 0.
- Archive checked for private station configuration, GPX, EVTX and user I/Q recordings; none included. New archive entries versus 0.55.8 are the release note and full file-hash manifest. Portable README rewritten for the current version, replacing stale test4 information.
- Build tools: work/codex-0559-publish.ps1 and work/codex-0559-package.ps1 (relative to pr). SDK: work/tooling/dotnet. Tested publish: work/mrs-0559-final. Staging/extracted: work/MRS-0.55.9-portable and work/MRS-0.55.9-extracted. Work files are local, not committed.
- All four pre-existing Claude notes remain unchanged and untracked. No push, GitHub release, website/API change, normal station launch or station installation.
- Maintenance: use explicit UTF-8 when reading source through Python on this Windows machine. Edited project files retain UTF-8 and CRLF; git whitespace checks passed.
