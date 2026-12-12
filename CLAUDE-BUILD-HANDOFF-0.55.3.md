# Claude build handoff: M.R.S. 0.55.3 (December 12, 2026)

Private, unsigned evaluation build. Nothing pushed; no website/API or signing change.

## Package
- outputs\MRS-0.55.3-win-x64.zip: 99,643,689 bytes, 626 entries
- SHA-256 659F1B451BD5C211C30E6FBC27FDC706E95933E367A72B6356D6D7FB2B48DBE4 (outputs\MRS-0.55.3-SHA256SUMS.txt)
- MRS.exe SHA-256 80914C750EA348B859AAFAE513E36D76843D88B4C39DC023ADF55C234091DB3D
- Staged from work\MRS-0.55.2-portable; notes in "Build Notes" (UPDATE-0.55.3.md added).

## Checks
- Clean publish (work\v0553-publish.ps1): self-test 2,426 PASS / 0 FAIL; lcn-survey, ui, fleet, dmr-follow, receive-modes and fox-tools smokes exit 0.
- Package (work\v0553-package.ps1): extracted EXE matches the publish; extracted self-test 2,426 PASS / 0 FAIL; extracted lcn-survey smoke exit 0.
- The self-test count dropped from 2,428 to 2,426: the Channel research checks were removed with the tab, and 4 AuditFinishTests checks were added.

## Contents
See UPDATE-0.55.3.md and the fix-status table in REVIEW-AUDIT-CLAUDE-2026-12-12.md. Commits fbe4950, cbc9e1a, dd576c9 (one staging slip: the LcnResearch deletions are in fbe4950 and the MainWindow init line is in dd576c9; the tree builds from cbc9e1a onward).

## For Codex
- Talkgroup names: IDs list is authoritative (TalkgroupNames.cs). TalkgroupRecord.Label is still kept in sync for the sharing exporter (suggestions only).
- Deferred: voice-pool eligibility on ExclusiveTask, readability cleanup, UI walkthrough (audit part 3, needs the user).
