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
