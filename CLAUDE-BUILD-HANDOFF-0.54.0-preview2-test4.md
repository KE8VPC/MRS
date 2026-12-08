# Claude build handoff - 0.54.0-preview2-test4

December 8, 2026. The user asked Claude to take over active M.R.S. work, fix DMR LCN discovery using two receivers, and build the next portable test. Read ACTIVE-BASE.md first. Private unsigned evaluation: no push, public release, website/API change or signing setup.

## Artifact
- ZIP: `outputs/MRS-0.54.0-preview2-test4-win-x64.zip` (workspace-relative). 99,570,540 bytes; 620 entries (test3's 616 plus the test4 UPDATE note and the three validation notes listed below).
- SHA-256: `96853CB6478892207FECAF8FF65F8934BCC6FC8063CEFA66716F08C8533D8F97`. Checksums: `outputs/MRS-0.54.0-preview2-test4-SHA256SUMS.txt`.
- Built from 2e6f5ad0c73dccadc9e4d5f3a65a47962676da49. Informational version `0.54.0-preview2-test4+2e6f5ad...`. Executable SHA-256 `15F6DD9E69421B65E9BDA515470C4F3ADF8B6848F2011A7439C0E418C92DDCDC`.
- SDK: `work/tooling/dotnet` (10.0.401), with `DOTNET_CLI_HOME` and `NUGET_PACKAGES` set to `work/dotnet-home`. This uses the same clean-then-publish flags as build.ps1, output to `work/mrs-054-preview2-test4-final`.
- Stage: `work/MRS-0.54.0-preview2-test4-portable`, copied from the test3 portable layout. Extraction: `work/MRS-0.54.0-preview2-test4-extracted`.

## Contents since test3
| Commit | Change |
| --- | --- |
| c04ae73 | Two-receiver DMR LCN discovery (camping receiver) |
| 9761a8d | Note 23 follow-up: decoder setup keeps profile defaults (VALIDATION-CLAUDE-2026-11-30.md) |
| 5e29908 | Note 17: repeated same-rate overflow stops reconnecting and recommends a lower rate |
| e1ae763 | Note 19: Fox Hunt 2.4 MS/s advice |
| 0ff93de | Note 26 stable trunk status strip (Codex) |
| 578e86d | Note 27 compact workspaces (Codex) |
| 2e6f5ad | Version/header and UPDATE-0.54.0-preview2-test4.md |

## c04ae73 - why and what
- **Field report.** The user ran 30 minutes of Tier III and Connect Plus discovery with a solid control channel and got no mappings. His sites have 450/460 MHz splits.
- **Cause.** Single-receiver discovery leaves control after each assignment. By the time it is tuned and synced, the call's voice LC header has passed. DmrDecoder searches only data sync (BS/MS data), so voice bursts and embedded LC are never decoded, and a terminator counted only after a header match. Discovery never used a second receiver.
- **Fix.** An optional Camping receiver: any other open MainWindow (Add receiver), chosen in Commercial > LCN discovery.
  - `LcnSurvey.Start(now, camp:true)` keeps the discovery receiver on control/rest. `Observe` records assignments in `campGrants` and no longer probes.
  - The camping window's existing `LcnSurveyRadio` reports full LC from the frequency chosen by `CampTarget`. `ObserveCamp` counts one call of evidence when all of these hold: a header within 8 s of the assignment's first sighting (or a terminator within 180 s of its last); a matching TG (Cap+ status TGs compared by low byte); a compatible radio ID and slot; the assignment's color code; and exactly one fitting LCN.
  - Evidence feeds the existing pass/conflict/library rules. Call tokens are `camp:<first ms>:<id>`, so a header and terminator of the same call count once.
  - Rotation after `CampSeconds` (default 45, saved) unless activity was seen within 3 s. Passed frequencies and control/rest roles are skipped.
  - The camping window gets `surveyCampOwner`. P25 (ReceiverFleet.cs) and DMR (CommercialFleet.cs) voice-pool dispatch skip it. Its StartTrunk, StartDmrTrunk and own discovery refuse to start.
  - Manual tuning, closing, losing reception, a fleet assignment or a radio error on either window stops discovery with progress kept.
  - Single-receiver mode is unchanged (verified by a test). Help/lcn-discovery.md has a new two-receiver section.

## Verification
- Source: 2,356 self-checks pass, including 15 new LcnCampTests. Also `--lcn-survey-smoke`, `--fleet-smoke`, `--dmr-follow-smoke` and `--ui-smoke` pass. The LCN discovery screenshot was inspected: Camping receiver and Camp seconds render on the settings row.
- Package: the extracted exe hash matches the tested publish. Only the expected Help pages differ from test3 (aviation, fox-hunt, lcn-discovery), and every other staged support file matches the new publish by hash.
- No PDB, screenshots, settings, recordings or GPX are in the ZIP; Docs/Samples keep only their synthetic files.
- Extracted copy: 2,356 PASS / 0 FAIL, and `--lcn-survey-smoke` and `--ui-smoke` pass.
- Synthetic data only: no live SDR, GPS or transmitter. Two-SDR LCN acceptance is the main field check.

## For Codex review
- **Review c04ae73 through git.** Especially the matching windows and constants in LcnSurvey.cs, the Cap+ low-byte rule, and the interaction of the camping receiver with fleet leases and manual tuning.
- **Follow-ups not done:**
  - Embedded LC (late entry) decoding in DmrDecoder, which would also make single-receiver probes conclusive.
  - Single-receiver: count a matching terminator on its own, and apply the Cap+ low-byte comparison.
  - A parallel-channel mode for candidates inside one capture.
- Notes 26/27 were included unchanged. Claude spot-checked note 27 only for the Fox status line, which still wraps and shows the rate tip. A full review of 0ff93de and 578e86d is still owed.
