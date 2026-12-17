# Handoff: 0.60.0 (Claude, Dec 16 2026, night build)

User notes: UPDATE-0.60.0.md. Owner notes and decisions: PLAN-NEXT-ROUND.md, Dec 16 sections (18:15 onward).

## Commits (on top of 0.59.0)
- `1ef1e24` Railroad units table / Call log dark theme (ClaudeTheme.Darken internal; row/cell styles based on the theme).
- `c60e3ea` POCSAG / FLEX presets: bandplans/reference/paging/channels.csv (117 rows, sources per row: 47 CFR 22.531, 90.493, 90.494, RadioReference, HFUnderground), AddPresetBar(PagingTab,"Paging") keeps file order. PagingPresetTests.
- `e179563` APRS view: From 115 / To 100 px with cell tooltips, Label hidden (PacketPanel.HideColumn / AddCellToolTip). PagingSmoke asserts paging keeps Label.
- `6c1eab6` One Squelch slider: ReceiverAutoMargin 0-30 (0 = open -> RfSquelchEnabled false), ReceiverHoldLevel = !AutoSquelch (shows RfSquelchSlider). RfSquelchEnabled / ReceiverAutoSquelch kept hidden for existing code paths. ActivityOptions.SquelchModel=1 after migration (manual threshold -> SquelchText.Migrate on first ready floor). ActivityMeasurable lets the floor run on I/Q replay (scanning still ActivityLive). Top-bar slider rebound to ReceiverAutoMargin and captioned "Squelch". SquelchModelTests.
- `39d9e8d` HackRF MinimumHz 0.1 MHz, RangeNote below 1 MHz (status, log, receiver status, Broadcast AM labels), named range in Tune refusals. CaptureOffsetTests rejection case moved to 300 kHz - 250 kHz. HackRfLowRangeTests.
- `2ac3882` Cellular survey: CellularBandMap (100 kHz median slices, floor = 20th percentile, merge with 2-slice gap bridge, spur count < 25 kHz, history 48 rows, sweep centers at 90% of usable, CSV), CellularBandGraph (OnRender), table + double-click tune, Sweep whole band (SurveyTuneStep via LiveTune, 4 snapshots per step). Old CellularActivity.Measure kept for its test. CellularSurveyTests, CellularSurveySmoke (ui-cellular-survey.png).
- `6d44445` Broadcast > Heard stations: HeardStations (RBDS PI -> K/W call, rating from receiver.ChannelDb - activity.ChannelFloorDb: 30/15 dB), ObserveFm from RefreshBroadcast (5 s throttle, saves on new station or each minute), TvPanel.ProgramsFound (RF from capture.Station), AM via Add current station; dataFolder/broadcast-heard.json; share to api.php ?r=broadcast. HeardStationsTests, HeardStationsSmoke (ui-heard-stations.png).
- Release commit: version 0.60.0, notes, plan status, this handoff.

## Website (ke8vpc.net repo)
- `0ff9fa3` (LOCAL ONLY, not pushed; pushing main deploys live): _lib/broadcast.php, account/broadcast.php (members only, grouped by station, best rating per grid, own rows with Remove), api.php ?r=broadcast, schema 20 (broadcast_stations), nav entry, docs/api.md. php -l clean; local SQLite test of share/validation/merge/delete (18 checks).
- Until it is pushed, MRS Share returns the site's "Unknown request" error. Push only when the owner says.

## Checks
Dev: self-test 2567 PASS / 0 FAIL; ui-smoke and receive-modes smoke pass; the two new UI renders were reviewed.
Release: see the release commit message (clean publish, self-test + 8 smokes, extracted-copy checks).

## Not done / watch
- Live checks needed: squelch migration on the owner's settings (-35 manual -> about 7 dB), cellular sweep retune timing on the HackRF, FM heard-station callsigns from real RDS, TV ProgramsFound on a real capture, AM 530 kHz on the PortaPack HackRF mode (if the firmware refuses < 1 MHz, the tune error is shown).
- ATSC virtual channel numbers are not read (ffprobe gives service names only); the channel field stays empty for TV.
- Still planned: TX (external radio first), offline map areas, DPU (needs a stronger sample), rail pass-duration option.
