# Claude audit, part 1: automated scan of the whole source (December 12, 2026)

Read-only. No code was changed for this audit. Baseline: HEAD c1ce47c, src has 327 C# files. Codex should audit independently (PLAN-AUDIT-2026-12-12.md) before the two lists are compared.

Method: pattern scans across every file (threading, persistence, error handling, receiver ownership, test isolation, transmit gating, long-run growth, readability), then targeted reads of each hit. Part 2 will be per-area reads; part 3 the UI walkthrough with the user.

## High

### H1. No global exception handler: any stray error closes M.R.S. silently
- No `DispatcherUnhandledException`, `AppDomain.UnhandledException` or `TaskScheduler.UnobservedTaskException` handler anywhere.
- 14 `async void` handlers (StartRtl, SetupRtl, FindRtl, TuneSaved, TuneRail, NextFolderChannel, HackRfGainChanged, ShiftCapture, ReplaySeekEnd/Key, HandleReceiverEnd, NavigationEnter/Step) end the process if anything inside throws.
- Field evidence:
  - Dec 11, 21:10: launch crash (saved separate spectrum window), with no message to the user.
  - Dec 9: "mrs just crashed", with no crash event recorded.
- Proposal:
  - Add one handler that writes `%LOCALAPPDATA%\MRS\crash-<time>.log` (exception, version, receiver states).
  - Make a best-effort save of the library, IDs, LCN research and settings.
  - Show a plain message.
  - Keep running where WPF allows (dispatcher exceptions marked handled after logging, with a "continue / close" choice).

### H2. No single owner for a receiver
- 12 features retune directly (`receiver.Retune` / `SetChannel`): MainWindow, P25 and DMR following, both voice pools, LCN discovery and camping, folder scan, scanner, weather, railroad, milestone capture shift and workspaces. Remote sweep goes through LiveTune.
- Each feature checks some of the others with hand-written conditions (`fleetOwner!=null||dmrFleetOwner!=null||trunkRadio.Running||...`). These lists differ by feature, and new features have to remember to add themselves. The sweep finding (Codex #3) is one example.
- Proposal: a small `ReceiverOwner` service (owner name, generation, `TryAcquire` / `Release` / `Preempt(reason)`). Every feature asks it before tuning and gets told when preempted, and the status line shows the current owner. This is the main cleanup item in PLAN-AUDIT.

## Medium

### M1. Settings and state saved without atomic write
A crash or power loss during a write can leave a truncated file. Most core files already use a temporary file plus move (library, LCN research, IDs, P25 catalog, paging rules, fleet). These do not:
- weak-signal preferences (WeakSignalView)
- triggered-recording settings
- site-saving options and one site-saving file (SiteSavingControls)
- P25 talkgroup labels (P25ActivityPanel `labelPath`)
- monitoring views
- railroad plan
- PSK Reporter settings
- remote-control.json

Proposal: one shared `AtomicFile.WriteAllText`, also listed in the cleanup plan.

### M2. 69 empty `catch {}` blocks
- Some are deliberate (UI fallback, best-effort cleanup). Others hide real failures, for example remote-control settings save, IDs scope lookup and file deletes.
- Proposal: classify each one: keep with a comment, log once to the Session log, or surface to the user.

### M3. 41 fire-and-forget tasks (`_ = ...`)
- Examples: LiveTune, RetuneTrunk, RetuneDmrTrunk, TuneWeather, TuneSurveyCamp, fleet voice begin, paging and pipeline completion, map detail, remote Accept.
- Most catch internally; an exception that escapes is unobserved and lost.
- Verify each one catches and reports. This ties into H1's unobserved-task handler.

### M4. Duplicate features
- **LCN Channel research** (LcnResearch / LcnResearchControls) is superseded by LCN discovery, including two-receiver camping. Candidate for removal or merging, with the user's OK.
- **Talkgroup labels in two places:** the P25 talkgroup history (labels, also included in discovery sharing) and the new private IDs list. Decide one source of truth:
  - Suggestion: the IDs list holds names; the P25 history shows them.
  - Sharing of talkgroup names stays opt-in and never includes radio IDs.

### M5. Tests and smokes must never touch real user data
- Fixed for the IDs list (1bceb2d).
- Still to check: AircraftMap's tile cache and TvRuntime use the real LocalApplicationData in smoke runs. RtlNative and ReceiverFleet use it for libraries and profiles by design.
- Proposal: a single "data root" that diagnostic and smoke runs redirect, plus a test that fails if a smoke writes under the real MRS folder.

## Low / readability (cleanup phase)
- **Very long lines.** 470 lines over 500 characters, 91 over 1,000, and 11 over 2,000. The longest are in Js8Bridge, MeshRadio, FoxMap, FoxHuntControls, CommercialFleet and WeakTransmitWindow. These carry real logic and are hard to review or diff. Split only where logic lives, keeping behavior identical.
- **Repeated helpers** (time display, MHz parse/format, CSV, JSON save) are already listed in PLAN-AUDIT.

## Checked and OK in this pass
- **Transmit is gated.** HackRF transmit requires `TransmitAuthorization` (US amateur profile, license class, call sign, attestations, session permit). FT8 transmit requires `WeakTxAuthorization`, re-checked at the slot. JS8 sends go through JS8Call's own control. Remote control has no transmit path.
- **Long-run growth.** Observable collections with no explicit cap are keyed by distinct entities (aircraft, P25 sites, paging rules, weak rules), not appended per event.
- **Blocking waits** are confined to test arguments, AudioEngine.Stop (waits for playback after cancel) and I/Q writer dispose. These are acceptable but worth a timeout.

## Next (part 2, per-area reads)
1. Receiver lifecycle: start, stop, overflow recovery, device loss and close, across A/B and fleets.
2. Persistence: every saved file, its migration and recovery path.
3. Threading: decoder workers into UI collections; the dispatcher use of each pipeline.
4. Remote control and sharing surface, re-read end to end.
5. Then part 3: the UI walkthrough with the user.

# Part 2 (per-area reads), December 12, 2026

## Area 1: Receiver lifecycle (RtlReceiver, HackRfNative, RtlNative, workers)
**How it works (confirmed by reading).**
- Each live receiver runs a child worker process (`MRS.exe --hackrf-worker` / RTL worker) and talks to it over stdin/stdout.
- `Start` launches the worker. The pump reads headers and blocks with timeouts (10 s for the first block, then 5 s). It turns a stall into "Receiver timed out. Check USB…", then kills the worker and raises `Ended`.
- `Retune` / `SetRate` / `SetGain` are serialized by `commandLock`. They refuse if the worker changed underneath (session check), and each write times out after 2 s.
- `Stop` sends STOP (HackRF), cancels, kills the worker (RTL), waits for the pump, and resets all applied state.
- This part is careful and sound.

**Findings**
- **A1-1 (Medium): child processes can outlive a crash.** If the main MRS process dies (see H1), Windows does not end its children.
  - The HackRF RX worker's console reader just ends on EOF (HackRfProtocol: `while (ReadLine() != null)`). It does not request a stop, so the worker keeps streaming until a stdout write fails. An orphaned worker can hold the SDR and make the next start fail with "device busy".
  - The DSD/voice backend (DigitalVoicePipeline), Aviation (AviationPipeline) and HD Radio (HdStreamDecoder) child processes have the same exposure.
  - The TX paths do stop on EOF (`finally stopped=1`). Good.
  - **Fix:** put every child process in a Windows Job Object with kill-on-close, so they all end with MRS whatever the cause. Also treat stdin EOF as STOP in the RX worker. Verify: kill MRS from Task Manager while receiving, then restart and check the SDR opens.
- **A1-2 (Low): `Stop` blocks the UI thread** on `pump.GetAwaiter().GetResult()`. Normally this is short, because the worker is killed first. A hung native read was the reason for the kill, so it is bounded, but a timeout would make it certain.
- **A1-3 (Info): receiver events fire on the pump thread.** Spectrum, Audio, RawIq, DataSamples, Ended and Status all arrive there. Every UI consumer must marshal to the dispatcher. The ones read (LCN discovery, decoders, Ended handlers) do. Area 3 checks the rest.

## Area 2: Persistence (everything in %LOCALAPPDATA%\MRS)
**Inventory (user PC, Dec 12):** 127 files in the root and 8 folders.
- Main files: frequencies.json, ids.json, display.json, spectrum-layout.json, settings.json, talkgroups.json, trunk-following(-p25).json, weak-view.json, weak-tx-station.json, psk-reporter.json, paging-rules.json, p25-discoveries.json (6.2 MB, capped by `P25Catalog.Limit`), 16 monitor-order-N.json, radio-data and weather order files.
- Folders: lcn-discovery/, ReceiverB/ (its own profile), Receivers/, MapTiles/ (8.5 MB), website-sync/, cleanup-backups/, rtl-v1.3.6-x64/ and Decoders/.

**Loading.** Every startup load read so far is wrapped and validated: display, settings, library, LCN research, IDs, talkgroups, P25 catalog, weak TX station. A damaged file produces a message and the original is left untouched, not a crash. Good.

**Findings**
- **A2-1 (Medium):** 8 files are written non-atomically (see M1). That includes the P25 talkgroup labels and remote-control.json.
- **A2-2 (Low): session logs are never pruned.** 52 daily files, 3.9 MB, growing forever. Proposal: keep 90 days, or a size cap, with a setting.
- **A2-3 (Info, disk): Decoders/ATSC is 2.5 GB in 29,708 files** (HDTV runtime, installed Oct 8). Fine if HDTV is used. Offer a Help/Settings "Remove HDTV runtime (reinstalls on demand)" if not.
- **A2-4 (Housekeeping): Claude's library-edit backups.** 11 `*.before-claude-*` files from Dec 9–12 sit in the MRS root. Remove them with the user's OK once the library is confirmed good, or move them to cleanup-backups/.
- **A2-5 (Low):** monitor-order-1..16.json are 16 tiny files for grid column orders. Consolidating them into one file would tidy the folder (cosmetic).

## Area 3: Threading
**How it works.**
- The receiver raises Spectrum, Audio, RawIq, DataSamples, TriggeredIq, Applied, ChannelChanged, Status, Ended and ReplayGap on its pump thread (RtlReceiver lines ~237–362).
- All 50 subscriptions were read. The pattern is consistent and disciplined:
  - UI work goes through `Dispatcher.BeginInvoke`, with a session/epoch check: MainWindow Applied, ChannelChanged, ReplayGap and RecordingStatus; TV and HD StopLive; FileBandPlan; DiscoveryPresets.
  - Decoder resets are thread-safe epoch increments or locked state changes: Dmr, p25, paging, subaudible, Aviation, additional receive, weather tone, voice IDs, digital voice.
  - Sample consumers are bounded queues or channels: LcnSurveyRadio (64), dmrTrunkRadio, the Fox signal window (locked, 4,096 cap), triggered recorders.
- There are no synchronous `Dispatcher.Invoke` calls in product code, so there is no UI deadlock path.

**Findings**
- **A3-1 (Info): no cross-thread UI access found in this pass.** The new 0.55 code follows the same pattern: the IDs list is fed from UI-thread drains, and remote commands are dispatched to the UI thread.
- **A3-2 (Low): exceptions inside receiver event handlers run on the pump thread.** A throwing handler would end the pump with that message (`catch (Exception ex) { message = ex.Message; }`), which shows as a confusing "receiver ended" rather than a crash. Wrapping each subscriber invocation separately would isolate one bad consumer from the receiver. This pairs with H1's logging.

## Area 4: Remote control and sharing surface
**Remote control (re-read end to end).**
- It is off by default and binds 127.0.0.1 only. Every request needs `X-MRS-Token` (fixed-time compare). The custom header also blocks browser cross-site requests, because there is no CORS/OPTIONS handling.
- Every POST is written to the Session log. There is no transmit path and no SDR start or select.
- Commands that change data are all undoable or logged: library add (Undo), scope merge (Undo, `merge=yes` required), ID labels, close.

**Findings**
- **A4-1 (Low): no limit on connections or slow readers.** Async socket reads ignore `ReceiveTimeout`, so a local program could hold connections open indefinitely, and there is no cap on concurrent connections. Local-only, so the risk is low. Fix: a per-request timeout via cancellation, and a small concurrency cap.
- **A4-2 (Low):** remote-control.json is written non-atomically (part of M1), and its save errors are swallowed. A failed save would silently lose the "enabled" setting.

**Sharing (discovery bundles and website sync).**
- Kinds exported by product code: system, site, channel_map and talkgroup (P25 talkgroup history labels).
- The private IDs list (radio IDs, aliases, notes) is not connected to any export. This is intended, and is now asserted in its Help page.
- **A4-3 (Medium, policy check for the user): website uploads may include all talkgroup labels.** `WebsiteBundle(selected, notes)` passes `SharingCatalog` (all talkgroups and channel maps) alongside the selected entries. Talkgroup labels may therefore go up even when only a few frequencies are selected. Confirm the intended behavior with the user against the standing rule that library data stays off the website unless chosen. Then either scope the catalog to the selection or add an explicit "include talkgroup names" checkbox (off by default).
- Import accepts a "radio" record kind from bundles and the website (radio labels). Imported radio labels should land in the private IDs list, not the shared catalog, once the two are reconciled (M4).

# Overall priority list after parts 1–2 (for the user to choose)
1. **H1 crash safety net.** Log, save and message on any unexpected error. Also A3-2 (isolate receiver event handlers) and M3 (fire-and-forget tasks).
2. **A1-1 child process cleanup.** A Job Object ends all workers and decoders with MRS, and the RX worker stops on stdin EOF.
3. **H2 receiver ownership service.** The biggest cleanup item. It also closes the class of bugs the sweep fix addressed one case of.
4. **M1 / A2-1 / A4-2:** one atomic file-write helper for the remaining 8 files.
5. **A4-3:** decide what website sync may include (talkgroup names), then make it explicit.
6. **M4:** merge talkgroup names into the IDs list; retire the Channel research tab (user OK).
7. **Housekeeping:** session log retention (A2-2), an optional HDTV runtime removal (A2-3), backups cleanup (A2-4), M2 empty-catch triage, M5 test-isolation guard.
8. **Readability cleanup** of the longest lines, behavior unchanged, alongside the UI walkthrough (part 3).

# Claude's check of the Codex audit (REVIEW-AUDIT-CODEX-2026-12-12.md), December 12, 2026
Each Codex finding was re-traced in source at 387d04d. No code was changed.

| Codex | Verified? | Notes |
| --- | --- | --- |
| C1 IDs edit can exceed limits; loader silently drops the whole row | **Confirmed** | The editable grid binds straight to IdEntry with no length limits; `Save` does not validate; `Load` skips rows that fail `Valid` without setting `Error`. Claude's own 0.55.2 code. Fix: validate edits at the same limits, and quarantine with a warning instead of a silent drop. |
| C2 damaged settings replaced by defaults | **Confirmed** | settings.json is re-saved on close after a failed load (MainWindow ~200–214). spectrum-layout.json falls back to defaults and is saved on Closing. remote-control.json fallback is saved immediately with a new token. DisplayPanel's `writable=false` guard is the model to reuse. This corrects Claude's Area 2 statement that every damaged file is left untouched: that is true for display, library, IDs, LCN research and talkgroups, not for these three. |
| C3 JSON `"Token": null` crashes startup | **Confirmed** | `Current.Token.Length` is read outside the try (RemoteControl.cs ~30), and MainWindow calls it during construction. A startup crash, so it ranks with H1/C1. |
| C4 CSV import stops at the 50,000 cap but reports all rows | **Confirmed** | `break` on the first new ID at the cap skips later existing-ID updates too, and the result reports `rows.Count`. Boundary case. |
| C5 preview snapshot left in %TEMP% on a malformed CSV | **Confirmed** | `Backup(temp)` runs before `preview.ImportCsv`, and the delete is not in a `finally`. |
| C6 IDs UI not exercised by smokes | **Confirmed** | A side effect of the 1bceb2d guard. It needs an injected test store, not removal of the guard. |
| A4-3 narrowing (website talkgroups) | **Codex is right; Claude overstated** | `ExportDiscoveries` filters the catalog to the selected channels' scopes when a selection is given (DiscoveryReview ~39). Only same-system talkgroups for the selected sites go up, and "Entire library" sends all. A4-3 is downgraded to a policy/UX question: should same-system talkgroup names ride along by default? |

**Disagreements: none of substance.** Codex's cautions on H1 are accepted: no blanket "mark handled and continue", no forced saves of fallback stores, and continue only where a known recovery path exists. So are its cautions on M4 (Channel research removal is a product choice, not dead code) and the scoped negative result for threading.

**Combined first batch (proposed):** C3, C1, C2 (data and startup safety), then H1 diagnostics with safe shutdown, A1-1 worker containment, C5 and C4, then C6 with the test data root. The ownership service (H2) follows as its own step.

# Fix status (December 12, 2026; source only, not yet packaged)
| Item | Commit(s) | Status |
| --- | --- | --- |
| C2 damaged settings/spectrum layout kept | 7dadddc | Done; `.damaged-<time>` copy and a logged note |
| C3 remote-control.json validation | 9f0cb3d | Done; null token/bad port safe, unreadable file kept, remote stays off, atomic save |
| C1 IDs edit limits, no silent drop; C5 preview temp cleanup | 01e5b31 | Done; editor limits, over-long rows load with a warning, unusable rows quarantined |
| H1 crash diagnostics | (this batch) | Done. `CrashGuard`: crash-<time>.log (newest 20). UI-thread errors: the user chooses a normal close (usual saves) or keep running; a startup failure explains itself and exits. Background-thread crash: log plus IDs save (refused if the IDs list did not load cleanly). Unobserved task errors are logged, not fatal. Dialogs only on normal launches. |
| A1-1 helper containment | (this batch) | Done. `OwnedProcesses`: kill-on-close Job Object, attached at every owned start site (SDR workers, voice, aviation, paging, radio data, sensor, mesh, HD, TV decoder and runtime, FT8 encoder, digital TX worker). User-facing launches (links, folders, TV player) are excluded. The HackRF RX worker also stops on stdin EOF. |
| C4 CSV capacity preflight | (this batch) | Done; import is all-or-nothing at the 50,000 limit, with the reason given |
| C6 IDs UI under test | (this batch) | Done; each window has its own IDs store; diagnostic/smoke windows use an isolated list in their data folder (temp for argument launches); `--lcn-survey-smoke` now labels, displays, edits and reloads through the real IDs tab and checks the isolation |
| A3-2 receiver subscriber isolation | (this batch) | Done; `RtlReceiver.RaiseEach` runs each subscriber separately; a failure is reported once (Status plus crash log) and the receiver and other subscribers keep running |
| H2 phase 1, one receiver-task definition | (this batch) | Done. `ReceiverTasks.cs` has `ExclusiveTask()` (discovery, camping, P25/DMR following, voice-pool call or control, digital transmit) and `BackgroundTask()` (remote sweep, scanner, folder scan). These are now used by sweep, discovery start, the camping check, weather tuning and digital TX, and `/status` shows `controlledBy`. Behavior changes, all stricter: weather tuning now also refuses while this receiver camps for another window or a sweep runs (previously missed); digital TX now also refuses while discovery, camping, scanner, folder scan or sweep is active; discovery start now also refuses during digital TX. P25/DMR following start and manual tune keep their existing rules (manual tune still preempts). |
| H2 phase 2 (part) | (finish batch) | Done: "Receiver: <owner>" beside the clock and a log line on every change of owner ("Receiver control: A → B"). Not done (deferred, needs field testing): moving following-start and voice-pool eligibility onto ExclusiveTask; start paths keep their existing refuse/stop rules. |
| M1 atomic saves | (finish batch) | Done; `AtomicFile.WriteAllText` for weak-signal prefs, triggered recording, site options, pending site channels, P25 activity labels, monitor column order, PSK Reporter |
| A1-2 stop timeout | (finish batch) | Done; `RtlReceiver.Stop` waits at most 5 s for the pump and logs a timeout to the crash log instead of hanging |
| A4-1 remote limits | (finish batch) | Done; at most 8 requests at once, 15 s to send headers, each request served off the accept loop |
| A2-2 session logs | (finish batch) | Done; session-yyyyMMdd.log older than 90 days removed in the background on normal launches |
| A2-3 HDTV runtime | (finish batch) | Done; TV > "Remove HDTV runtime (frees disk space)", refused while TV is active, confirmed first |
| A2-4 backups | (finish batch) | Done on the user's PC; 11 library backups moved to cleanup-backups\claude-library-edits-2026-12 |
| M4 talkgroup names | (finish batch) | Done. The IDs list is the one place for names: existing labels copied in once (never overwriting an IDs name), Talkgroups tabs and P25 activity show IDs names, and edits there are written to the IDs list. Sharing still exports talkgroup labels as suggestions. Channel research tab and its code removed (user decision). |
| M5 test isolation | (finish batch) | Done for map tiles (temp cache in smoke runs). TvRuntime is only read by smokes; `--setup-tv` installs on purpose. RtlNative/ReceiverFleet use real data by design. |
| M2/M3 triage | (finish batch) | Reviewed 78 empty catches outside tests: 27 process cleanup (Kill/Wait after exit), 10 best-effort file cleanup (temp/old files), 1 read probe, about 40 UI/format fallbacks. None hides a lost user save, so none was changed. Fire-and-forget tasks: the unguarded ones are stdin STOP readers, the DMR decode loop (has its own catch) and the remote-control serve (has its own catches); everything else is caught by `CrashGuard`'s unobserved-task handler. |
| Deferred (needs the user) | | Readability cleanup of the longest lines and the UI walkthrough (audit part 3). |
