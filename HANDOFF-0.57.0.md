# Handoff: 0.57.0 (Claude, Dec 14 2026)

For Codex and the owner. 0.57.0 = the 0.56.0 field-test fixes + Round 2 (2.1-2.7) of PLAN-NEXT-ROUND.md. User notes: UPDATE-0.57.0.md.

## Commits (on top of 0.56.0)
- `c7d7c5d` Tune HOT/EOT back to 12.5 kHz (10 kHz is not a valid NFM width); `AdditionalReceiveControls.RailFilterHz`.
- `796ead9` 0.56.0 field fixes: `AppVersion.cs` + header `VersionLabel` (was a XAML literal "0.55.9"); `FrequencyDigits` typing/double-click/LostFocus commit + `TryParseMHz`; `ReceiverFleet.MovedTalkgroup` (same protocol+TG, new Hz or slot, newer First) ends the lease before dispatch in TickFleet and CommercialFleet.TickDmrFleet; DMR "Show control evidence rows" toggle; rail run totals; DmrFollowingSmoke now hit-tests and clicks "Stop / return" and checks the Cap+ slot move.
- `c50e8ba` 2.1 `ChannelGrid.cs` (Snap/Migrate/MigrateOnce, marker `channel-grid-migration-0570.done`, JsonNode edits of discovered entries only, `.before-channel-grid-<stamp>.bak` backups, LCN files in root/ReceiverB/Receivers/*), DiscoveryMatching.SaveSiteChannels snaps on save; 2.2 `SubaudibleMemory.cs` (subaudible-history.json, cap 2000, right-click menu, `/status.subaudible`).
- `7aa504f` 2.3-2.7: P25TalkgroupHistory.MergeDmrTypes/ResolveDmrScope (#33); IdsControls (#50); FoxMap view memory `fox-map-view.json` + ShortError (#17); trunk labels + HelpButton (#44, text moved to Help/trunk-following.md); FT8 strip (#59); WEFAX recording (WeatherControls: faxRecord/Kind/Minutes, TryFaxMinutes, FaxRecordingName, TuneWeather now `Task<bool>`); SensorData BurstInspector OffsetHz/SpreadHz/FskKind, SensorPanel meter-rate check, SensorPipeline.MeterHint; `CaptureOffsetRtl.cs` + RtlReceiver.CaptureCenter (RTL tuner input only, |offset| <= 40% of rate); offset row moved out of `HackRfControls` (expander renamed "Capture offset / HackRF gain"; ClaudeUi no longer hides the expander for RTL); R2 reconnect checkbox on the device row.
- Release commit: version 0.57.0, these notes, plan update.

## Checks
Self-test 2522 PASS / 0 FAIL; ui, current-ui, receive-modes, fox-tools, fleet smokes exit 0 in dev builds; release publish runs self-test + 7 smokes (see release report). One dev run failed "Offline help topics are available beside executable" right after an aborted edit script; the next publish of the same tree passed. Not reproduced since; watch for it.

## Open / watch
1. **DMR "Stop / return" did not respond on the live Cap+ test** (no log line, no focus change). The smoke click works. Suspect something overlapping the button at the owner's window size/DPI, or the control being disabled by a refresh at click time. Fallback used: stopping the SDR.
2. **Channel-grid migration runs on the owner's real library at first launch.** Backups are written first; check the log lines. Manual (non-discovered) entries are skipped by design.
3. **RTL capture offset is untested on live hardware.** It starts disabled for RTL (60 kHz filled in) because WFM at 0.24 MS/s has no room for an offset. Plan text suggested enabling by default; owner can decide after a test. Trunk fleet receivers do not pass an offset (unchanged).
4. DMR slot-move release depends on the control reporting a newer grant (First). Watch for churn on systems that re-grant the same TG every few hundred ms.
5. FSK detection threshold (`FskSpreadHz` 2000 Hz, <= 4 envelope transitions) is from a synthetic test only.

## HOT/EOT live result (Dec 14)
See RESEARCH-HOT-2026-12-13.md, "LIVE 0.56.0 TEST". HOT 7100 and 4606 decoded 64/64; EOT 4606 answered (9 frames, 2 corrected); the conf bit read 1 only on an off-schedule EOT frame.
