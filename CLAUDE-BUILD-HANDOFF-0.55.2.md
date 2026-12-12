# Claude build handoff - 0.55.2

December 11, 2026. The user authorized "do it all": the Cap+ self-ID fix from the field, a per-system IDs list, and the remote /p25, /sweep, /library/add and /ids commands. Private unsigned evaluation: no push, release, website/API change or signing.

## Artifact
- ZIP: `outputs/MRS-0.55.2-win-x64.zip`. 99,624,598 bytes; 625 entries (0.55.1's 623 plus Help/ids.md and Build Notes/UPDATE-0.55.2.md).
- SHA-256: `557A3E6B83BD7612DB466F40DDB075CE938718957CA2333FAB4B5BC79F09B833`. Executable: `E2BE1AD8BE74E4D3AB9BC20F3E7E8773854D53D700C1C9647C180C93EEEF84BA`.
- Built from acb0b56. Scripts: `work/v0552-publish.ps1` and `work/v0552-package.ps1`. The stage is copied from 0.55.1, and notes go in `Build Notes/`.

## Contents since 0.55.1
| Commit | Change |
| --- | --- |
| 77440e6 | LcnSurvey: `RestRun` sustained-run rule, `RestStatus` (mapped other LSN means a jump), `rest2:` evidence; old `rest:` evidence dropped on Load |
| 1dd8e37 | IdsBook.cs / IdsControls.cs: IDs list, UI tab, hooks (DmrPanel.Observed, LCN radios, P25 Received), DmrTgLabel fallback, FrequencyPanel.ScopeAt, SpectrumView.Snapshot |
| 892e925 | RemoteControlExtra.cs: /p25, /ids, /ids/label, /library/add, /sweep/start, /sweep, /sweep/stop |
| acb0b56 | Version and UPDATE-0.55.2.md |

## Design notes
- **Cap+ rest self-ID.** Field finding (FIELD notes, Dec 11): a non-rest repeater also sends channel status naming the current rest.
  - A self-ID now needs ≥5 same-LSN statuses spanning ≥15 s, with the run reset by voice LC, by another LSN, or by retuning.
  - A status naming an LSN whose repeater is mapped elsewhere calls FollowRest (a jump; the camping receiver only resets).
- **IDs system key.** The library SiteScope of the frequency (±1 kHz, cached 60 s), without its last (site) part. Fallbacks:
  - DMR: decoded type plus Network, or CC.
  - LTR: Area.
  - P25: WACN-system, or NAC.
- **What is recorded.** LinkValid with SlotCorrections ≤ 1 only:
  - group voice/grant: TG plus radio, with related "TG n";
  - private calls: both radios;
  - LTR: area-home-group;
  - P25 grants: TG plus source radio.
  - Capped at 50,000 entries; recent frequencies and related lists capped at 12 each.
- **Storage.** `%LOCALAPPDATA%\MRS\ids.json` is saved every 5 s when changed and on exit. A damaged file is never overwritten. It is not part of sharing or website sync.
- **Sweep.** It runs on the UI dispatcher in the background.
  - Steps are 80% of the usable span. Each step takes a max-hold of `SpectrumView.Snapshot()` over the dwell, then `RemoteSweepMath.Carriers`: smoothed bins ≥ minDb over the median floor, ±8 kHz DC excluded, at most 40 kHz wide.
  - Results are matched against the library at ±3 kHz.
  - It refuses to start while LCN discovery or following is running.

## Verification
- Full self-test: 2,408 PASS / 0 FAIL (15 new: IdsBookTests, Test5Tests updates). All six smokes exit 0. The extracted exe matches.
- Live checks are still owed: the IDs tab with real decodes, DSD+ import of `C:\OLD\DSDPlus1p101\DSDPlus.groups`, `/sweep` on VHF, `/p25` on MARCS, and CC 7 discovery with the sustained rule.

## For Codex review
- Whether DmrPanel.Observed fires for every drained reception, including unverified ones (the IdsBook filter handles that).
- The scope cache staleness after library edits (60 s).
- Sweep tuning through LiveTune: it stops scanners and trunk following by design.
