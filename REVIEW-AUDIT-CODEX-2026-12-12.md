# Codex independent source review and comparison — December 12, 2026

## Scope and evidence

Reviewed baseline: 86968d4, with product source at c1ce47c plus the preceding sweep fix 37a5846. Working tree was clean. Read PLAN-AUDIT-2026-12-12.md and Claude's parts 1–2 in REVIEW-AUDIT-CLAUDE-2026-12-12.md, then independently traced the cited paths and adjacent failure paths. This is independent re-evaluation of code, not a blind review: Claude's findings were available first.

Concentrated on IDs editing/import/persistence, startup settings, receiver stop/worker lifetime, event and dispatcher boundaries, sweep ownership/cancellation, remote parsing, selected discovery/website exports, and test isolation. Cross-source searches checked exception hooks, child containment and relevant call sites. This is a static audit pass, not a claim to have read every source line or completed every part of the system audit.

No code changes, builds, test/application launches, remote requests, RF/GPS/transmit operations, website calls, user-data inspection/cleanup or pushes. Documentation only. In particular, existing self-tests were not run against the live station. Findings marked confirmed are confirmed from source control flow, not newly reproduced against user files. Resource benchmarks, crash/USB fault injection, sustained runs, a dependency/security scan and the user-led UI walkthrough remain outstanding.

## Earlier Codex findings: cleanup cross-check

| Earlier issue | Current source assessment |
| --- | --- |
| CSV overwrites existing annotations, breaks quoted newlines, is not full backup/restore | c1ce47c addresses the core issue: parse/validate before applying; preserve conflicts by default with a UI decision; multiline records; CSV explicitly annotation-only; separate full JSON backup/restore. Seven new model tests are reported by Claude, not rerun here. Residual edge cases are C1, C4 and C5 below. |
| Sweep steals a receiver from another workflow | 37a5846 adds takeover cancellation, repeated busy checks and mid-dwell frequency checks. Substantially addressed in source. Concurrency/UI acceptance remains open: test takeover while the asynchronous retune is in flight as well as during dwell. `sweepTuning` suppresses cancellation while the sweep's LiveTune is awaited, so explicit ownership/generation remains preferable to a shared boolean. No new live failure is claimed. |
| Two fixes missing from 0.55.2 ZIP | Still a provenance issue: 9121e25 separate-window startup and 1bceb2d diagnostic-ID isolation came after the acb0b56 package baseline; CSV/sweep cleanup also came later. This audit does not rebuild anything or change the package. |

## New independent findings

### C1 — High: direct IDs table edits can produce a saved row that disappears on restart

- Evidence: `src/IdsControls.cs:28–30` binds editable Alias/Tags/Confidence/Notes directly to mutable IdEntry properties using TwoWay/PropertyChanged. There is no editor length limit or validation rule. `src/IdsBook.cs:11–16` setters are unrestricted. `Save` around line 38 serializes rows without Valid validation.
- On the next Load, `src/IdsBook.cs:32–35` silently excludes rows failing Valid: alias >200, tags >300, notes >2000, confidence >40. Exclusion does not set Error. A later save can persist the reduced catalog; a later observation can instead recreate that ID without its prior annotations/history.
- Trigger example: paste a 201-character alias or 2001-character note into an otherwise valid live row, finish editing, allow autosave, restart. The whole row, not just the excess text, is omitted by the loader.
- Proposed fix: share model/editor validation, reject or clearly constrain edits before mutation, and refuse/quarantine invalid persisted rows with a visible warning rather than silently dropping them. Avoid automatic truncation of researched notes without a user-visible decision.
- Acceptance: edit/save/reload just below/at/above each boundary; preserve the ID, counts/history and prior valid annotations on rejection. Verify against temporary storage, not the live catalog.

### C2 — Medium: damaged settings are not uniformly preserved after a failed load

- `src/MainWindow.xaml.cs:84–110` catches a settings.json restore failure, but close still writes current/default Preferences to that same target around lines 210–212. No failed-load write guard or preservation backup is evident.
- `src/SpectrumPlacement.cs:107–116` catches a bad spectrum-layout.json and falls back to defaults; its Closing handler invokes SaveSpectrumLayout, overwriting the original via the normal temporary-file/move path around line 460.
- `src/RemoteControl.cs:27–33` falls back after a deserialize exception and immediately Save()s the fallback settings over remote-control.json, including a replacement token.
- This qualifies Claude Area 2's claim that every damaged startup file remains untouched. DisplayPanel is a positive counterexample: it sets `writable=false` on load failure and Save respects that guard. IDs also has a damaged-file guard.
- Proposed fix: preserve/quarantine the damaged original, report the failure and require an explicit reset or recovered target before normal saves. Atomic writes prevent torn replacement, not replacement of recoverable data with fallback defaults.
- Acceptance: malformed readable JSON in isolated main/settings, spectrum and remote files; startup, ordinary UI use, close/reopen; byte-check originals and verify an explained recovery path.

### C3 — Medium: a JSON-valid null remote token can still crash normal initialization

- `src/RemoteControl.cs:29` accepts deserialized Settings; line 30 dereferences `Current.Token.Length` outside the try/catch. Nonnullable C# declarations do not validate explicit JSON null here.
- Example configuration shape: `{"Enabled":false,"Port":8765,"Token":null}`. It reaches the dereference even with remote control disabled. MainWindow initializes remote control during construction.
- Proposed fix: validate null/range/schema before using values and preserve the original configuration when rejecting it (C2). A global exception hook alone does not repair this startup path.
- Acceptance: missing/null/short/valid token and bad ports, without binding the production listener or modifying the real configuration. This source-derived trigger has not been run on the station.

### C4 — Medium, boundary case: CSV import can stop part-way at the ID limit but report all rows

- `src/IdsBook.cs:78` breaks the entire apply loop when a new key is encountered at MaxEntries. Later rows, including updates to existing IDs, are skipped. The return around line 84 reports `rows.Count`, not how many records were processed.
- Schema validation is all-file, but capacity is not preflighted. A nearly full catalog can therefore be partly modified while the UI says it imported the whole CSV.
- Proposed fix: preflight unique new IDs against capacity before mutation, or explicitly return/review applied/skipped counts without dropping later existing-ID updates. Test an almost-full catalog and files with new IDs before existing-ID updates.

### C5 — Low: rejected CSV preview can leave a complete private catalog in the temp directory

- `src/IdsControls.cs:63` writes a complete book.Backup(temp), then calls preview.ImportCsv before reaching the delete. A malformed CSV throws before cleanup, leaving `mrs-ids-preview-*.json` behind.
- This is local data retention outside the chosen private catalog location, not evidence of upload or remote disclosure.
- Proposed fix: put deletion in a finally covering backup/preview/dialog flow, or preview in memory. Acceptance: malformed file, cancelled dialog and successful import leave no preview snapshot.

### C6 — Medium test gap: the new IDs UI is excluded from normal smoke workspaces

- `src/IdsControls.cs:18` returns before constructing the entire IDs tab for diagnostic/argument-driven launches. This prevents the prior real-data writes, but also means the existing smoke suite cannot exercise real IDs editing/import/restore controls. Model tests do not cover C1's editor bypass.
- Proposed fix: inject a diagnostic IDs store/data root so tests can construct and exercise the real UI while proving all reads/writes stay isolated. Do not remove the guard and accidentally re-enable live-data access just to make smoke tests pass.

## Comparison with Claude's findings

| Claude finding | Codex assessment |
| --- | --- |
| H1 unexpected-exception diagnostics | Agree that no global diagnostic hooks were found. Distinguish dispatcher/async-void failures from unobserved task failures; an async method or fire-and-forget call is not automatically a crash bug. Do not blanket-mark arbitrary exceptions handled, automatically continue RF/TX work, or force-save every fallback store after an unknown failure. Prefer context-specific containment, preserved data and an explained safe shutdown/restart; continue only where a known recovery path is established. |
| H2 distributed receiver ownership | Agree: the many pairwise guards remain a structural correctness risk. Sweep cleanup is useful but not a substitute for a coordinated ownership/session-generation model. Test asynchronous takeover, not just steady-state busy flags. |
| M1/A2-1/A4-2 non-atomic writes | Agree, consolidate these overlapping findings. A shared writer should define backup, failure handling and damaged-load behavior as well as temp/move. C2 is separate from atomicity. |
| M2 empty catches, M3 unobserved work | Agree with triage, not a blanket replacement. Preserve intentional fallback/cleanup; add bounded reporting where failures matter. Counts alone do not establish severity or missing recovery. |
| M4 duplicate research/label features | Cleanup/product decision, not automatically dead code. The legacy research workflow may still be useful; removal needs user choice and migration. Keep private ID annotations separate from public sharing policy when consolidating names. |
| M5 diagnostics data root | Agree; C6 makes this a concrete coverage problem. AircraftMap and TvRuntime use real local-appdata defaults; whether a given test writes there depends on the executed path. Prove isolation rather than assuming every path writes or never writes. |
| A1-1 possible orphan workers | Agree containment is incomplete: no Job Object hook found and HackRF Commands does not set Stopped on stdin EOF. Treat persistent orphan/device-busy behavior as a fault-injection risk, not a newly reproduced failure; broken stdout may terminate some workers normally. Contain owned workers/decoders without indiscriminately terminating unrelated shell/launched tools. |
| A1-2 UI blocking on Stop | Agree with bounded cleanup. `pump.GetAwaiter().GetResult()` is not itself a deadline; receiver pump cleanup also awaits process exit. No synchronous Dispatcher.Invoke does not prove absence of all deadlocks or unbounded waits. |
| A2 all damaged loads preserve originals | Too broad; C1/C2/C3 show exceptions. DisplayPanel's write guard is a good existing model to reuse. |
| A3 no cross-thread UI violation found | No additional direct UI violation established in the reviewed callbacks. This is a scoped negative result, not a proof of thread safety. Subscriber exceptions can end capture; isolate/report carefully without concealing data gaps or falsely continuing a failed decoder. |
| A4-1 remote slow connections | Agree: asynchronous request reads lack explicit cancellation/deadline and concurrency is uncapped. Localhost binding and token checks limit exposure; it is a resource/robustness fix, not evidence of LAN access. |
| A4-3 all talkgroup labels uploaded with selected frequencies | Narrow the claim. `WebsiteSyncWindow.WebsiteBundle` calls ExportDiscoveries with the selection. `DiscoveryReview.cs` filters catalog records to selected channel scopes; existing tests cover unrelated-system exclusion. Website preparation additionally filters by update type and has a preview/upload workflow. Scope-linked same-system talkgroups can still be included when that record type is chosen. Decide that policy/UX explicitly, but do not describe a confirmed indiscriminate all-system leak. The new private IdsBook is not directly passed into this exporter. |
| Session logs, installed runtime size, manual backups, dense methods | Worth planned maintenance/readability work, after correctness and data preservation. Do not delete backups or runtimes during an audit. Resource/performance figures in Claude's report were not independently remeasured. |

## Suggested order for the user's decision

1. C1 IDs edit/save/reload integrity, C2 failed-load preservation and C3 startup token validation; targeted isolated regressions.
2. Crash diagnostics and reliable per-component shutdown/owned-worker containment, without blanket unsafe recovery or forced saves.
3. C6 diagnostic data-root/UI injection, then asynchronous ownership/cancellation acceptance and ownership-service design.
4. Shared persistence utilities plus C4/C5 import edge cases; bounded remote requests.
5. Resolve same-system talkgroup sharing consent and label sources explicitly.
6. User-led UI walkthrough, measured CPU/memory/disk/handle tests, and approved readability/housekeeping work.

No fixes are authorized or implemented by this report. Compare this list with Claude's, choose the next batch with the user, and retain source/model/synthetic/live acceptance distinctions. The full audit is not complete until the outstanding walkthrough and runtime/failure tests have been addressed or explicitly deferred.
