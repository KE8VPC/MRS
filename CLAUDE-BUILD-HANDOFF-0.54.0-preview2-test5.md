# Claude build handoff - 0.54.0-preview2-test5

December 10, 2026. The user authorized test5 after the Dec 8-10 field tests (see FIELD-LCN-DISCOVERY-2026-12-08.md and PLAN-DSD-PARITY-2026-12-08.md). Read ACTIVE-BASE.md first. Private unsigned evaluation: no push, public release, website/API change or signing setup.

## Artifact
- ZIP: `outputs/MRS-0.54.0-preview2-test5-win-x64.zip`. 99,585,258 bytes; 621 entries (test4's 620 plus the test5 UPDATE note).
- SHA-256: `64A5559FEBF1564D09A5417B9D3A6D2FA479A1697A7E9E49E8F5AE0C4C9D8CB4`. Checksums: `outputs/MRS-0.54.0-preview2-test5-SHA256SUMS.txt`.
- Built from 2d71390. Executable SHA-256 `D4FAA63EECD13F09126F2175FBE72902AE610560CD49854C68A7B4CA1F2D7E48`.
- SDK: `work/tooling/dotnet`, with `DOTNET_CLI_HOME=work/dotnet-home` and `NUGET_PACKAGES=work/dotnet-home/.nuget/packages`. Clean, then publish with the build.ps1 flags, to `work/mrs-054-preview2-test5-final`. Scripts: `work/test5-publish.ps1` and `work/test5-package.ps1`.
- Stage: `work/MRS-0.54.0-preview2-test5-portable`, copied from the test4 stage. Changed files: MRS.exe, Help/lcn-discovery.md, Help/discovery-research.md. Every other staged support file matches the new publish by hash. Extraction: `work/MRS-0.54.0-preview2-test5-extracted`.

## Contents since test4
| Commit | Change |
| --- | --- |
| 3230dc0 | Tier III Short LC: C_SYS_Parms (SLCO 2, control) vs P_SYS_Parms (SLCO 3, traffic); radio-style +1 Net/Site in Short LC and ALOHA details |
| df2c605 | LcnSurvey: RAS detection, control holding on C_SYS_Parms, Cap+ rest self-ID evidence, rest-move jumps, camp release when discovery stops itself |
| efcbbc2 | Discover LCN map: group folders with mixed scopes, offered as a merge (DmrScopeMerge.cs) |
| 2f99a71 | DMR filing: `CC n group (unverified)` when the network is unknown; rest signaling filed as Capacity Plus; empty placeholders pruned |
| a2b2599 | Snap mode 4, "signal center" (TuneSnap.SignalCenter / RoundBandAware) |
| 3bbd7ea | Test5Tests (Run, RunFiling, RunCenter) |
| 72a7b0b, 2d71390 | Help, version and UPDATE note |

## Design notes for review
- **RAS** (`LcnSurvey.CheckRas`)
  - Counters reset on every tune request.
  - Flags RAS when ≥20 CSBKs with SlotCorrections ≤ 1 fail CRC, ≥1 valid Tier III Short LC is seen, and there are 0 valid CSBKs.
  - It then stops (no hopping) and stores `SurveyDocument.Access`. Start clears it and re-checks.
  - Nothing attempts the RAS key or relaxes the CRC, per the user's decision.
- **Short LC roles**
  - `Role()` returns "Control — Short LC" for C_SYS_Parms and "Traffic — Short LC" for P_SYS_Parms.
  - The control role counts as control in `Observe`, so library roles from `FromDmr` distinguish them too.
- **Rest self-ID**
  - Comes only from a CRC-valid Cap+ channel status CSBK (Role = Rest) on the tuned frequency.
  - Stored as Evidence with `Group=0` and `Call="rest:<lsn>:<visit ms>"`, one per visit (tune acknowledgement).
  - `Rows()` passes with two rest visits, or one plus a voice match, or the usual Required calls.
  - A sighting contradicting an already-mapped repeater is not counted. Load validation allows Group 0 only for `rest:` calls.
- **Rest moves** (`RestElsewhere`/`FollowRest`)
  - Triggered by Cap+ voice full LC (DataType 1/2) or the Motorola rest Short LC with a rest LSN.
  - If that repeater has a Passed/Tentative frequency in the candidate list, discovery requests it (3 s cooldown). Otherwise the event list reports it, at most once per 30 s per LSN.
- **Merge**
  - `FrequencyLibrary.DmrMergeScope` refuses more than one decoded variant/network/site. The target is the most complete scope, then the most used.
  - `MergeDmrScopes` changes only SiteScope and appends a note, in one undoable `UpdateSurveyEntries` batch.
- **Filing**
  - `FromDmr` uses 3 folders (no "Unresolved site" level) when the DMR site is unknown. The scope string still has 4 parts.
  - `CompatibleIdentity` treats `Unassigned at …` and `CC n group (unverified)` as unknown networks, so older entries are refiled in place. The CC regex check still applies.
  - `PruneEmptyPlaceholders` removes only empty `folder:`/`site:` bound folders named `Unassigned at <MHz>` or `Unresolved site`.
- **Signal center**
  - Uses the averaged `current` bins. Floor is the 20th percentile. The peak must be ≥ floor + 8 dB within ±7.5 kHz.
  - Takes the contiguous bins ≥ max(floor+4, peak−12) and a linear-power centroid, in two passes.
  - Skipped below 30 MHz or with bins coarser than 2.5 kHz.
  - Rounding: 500 Hz below 700 MHz, 250 Hz at or above 700 MHz. Default snap is still mode 3.

## Verification
- Full self-test: 2,387 PASS / 0 FAIL (31 new).
- Exit 0 from `--lcn-survey-smoke`, `--ui-smoke`, `--fleet-smoke`, `--dmr-follow-smoke`, `--receive-modes-smoke` and `--fox-tools-smoke`.
- Package: the extracted exe matches the tested publish. The extracted copy passes the self-test and `--lcn-survey-smoke` (see the package script output).
- Synthetic data only. No live SDR was used. Field acceptance means the RAS message on 451.600, Cap+ CC 7 rest self-ID with the camping receiver, and signal-center clicks.

## For Codex review / follow-ups
- Review df2c605 and 2f99a71 through git, especially rest-move jumps on systems where traffic repeaters also send channel status, and the CompatibleIdentity relaxation.
- Not done: Monitor system view, activity/parallel mode, NXDN Type-D discovery, FCC tab, window placement, filter widths, PPM auto-calibration, DSD+ importer, late-entry LC.
- The user's frequencies.json was not modified for this build. Old "Unassigned at" folders migrate only as entries are heard again.
