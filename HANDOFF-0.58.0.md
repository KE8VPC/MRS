# Handoff: 0.58.0 (Claude, Dec 15 2026)

For Codex and the owner. User notes: UPDATE-0.58.0.md. Owner notes behind it: PLAN-NEXT-ROUND.md, "Owner notes (Dec 15 ...)" sections.

## Commits (on top of 0.57.0)
- `ea23f0b` Rail sharing: RailShare.cs posts kind + unit + last_seen to ke8vpc.net api.php ?r=rail with the Website sync token. Website side is in KE8VPC/ke8vpc.net commit d600ff1 (members-only account/rail.php, schema 19). **Website commit is NOT pushed yet** (pushing main deploys live; owner wants to go live together).
- `af2eeaf` Railroad rework. RailUnitBook.cs (RailUnitEntry, RailUnitsStore, RailAutoCycle, RailUnitTests), RailBoard.cs (UI, auto-tune), RailUnits.cs (Touch/Attach/SaveUnits; `record` flag so replays are not saved), RailDecoder HOT summary, PacketPanel.HideStatusHelp/SetColumnWidth, AdditionalReceiveControls (TuneRailCore split from TuneRail; HOT/EOT ticks; status line).
- `0c66203` IDs tracking + call log. IdsBook: IdEntry.RelatedLog (related -> last/count, cap 24), Describe (LastTg / RelatedView with aliases), RadiosOn, SuggestAlias. IdsControls: Last TG column, TG -> radios panel, alias prefill (cancel reverts). CallLog.cs: CallEvents.FromP25/FromDmr, CallLogBook (8 s merge window, 2000 rows, daily CSV), Call log sub-tab added last via Dispatcher at Loaded priority. SiteSavingControls P25 hook logs calls.

## Checks
Self-test 2538 PASS / 0 FAIL (new: RailUnitTests, CallLogTests, IdsTrackingTests, RailShareTests); ui, receive-modes, dmr-follow, website-sync smokes exit 0 in dev; release publish runs self-test + 7 smokes.

## Notes / watch
1. rail-units.json is attached only for normal launches (not diagnostic or command-line runs). RailUnits is static and shared by all receiver windows of one process.
2. Auto-tune is one receiver only and stops on manual tune, retune elsewhere (checked 3 s after its own tune), replay or decoding off. DPU step is listen-only; RailProfile still returns null for DPU frequencies.
3. The units table refresh skips while a Notes cell is being edited; notes save on edit end and every 10 s.
4. Call log de-duplication: same system + TG, same radio (or either radio blank) within 8 s of the line's last update. P25 grants without a source radio join the newest line of that TG.
5. Not checked visually on a live screen yet: Railroad units expander height on the laptop screen; Call log tab position (should be last).
6. Open from before: DMR "Stop / return" did not respond to clicks live (Dec 14); DPU decoder waits for a sample; HackRF single-capture HOT+EOT decoding not built.
